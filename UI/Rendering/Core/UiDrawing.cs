using System;
using System.Buffers;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class UiDrawing
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(UiDrawing));

    private static readonly Dictionary<GraphicsDevice, Texture2D> SolidTextures = new();
    private static readonly Dictionary<GraphicsDevice, Stack<Rectangle>> ClipStacks = new();
    private static readonly Dictionary<GraphicsDevice, Stack<Matrix>> TransformStacks = new();
    private static readonly Dictionary<GraphicsDevice, SpriteBatchState> ActiveBatchStates = new();
    private static readonly Dictionary<GraphicsDevice, Vector2[]> PolygonVertexBuffers = new();
    private static readonly Dictionary<GraphicsDevice, float[]> PolygonIntersectionBuffers = new();
    private static readonly Dictionary<CircleCacheKey, Vector2[]> CirclePointTemplates = new();
    private static int _frameClipPushCount;
    private static int _frameSpriteBatchRestartCount;

    internal readonly record struct DrawingStateSnapshot(
        Rectangle[] ClipStack,
        Matrix[] TransformStack);

    internal readonly record struct SuspendedSpriteBatchState(
        SpriteSortMode SortMode,
        BlendState BlendState,
        SamplerState SamplerState,
        DepthStencilState DepthStencilState,
        RasterizerState RasterizerState,
        Rectangle ScissorRectangle,
        RenderTargetBinding[] RenderTargets,
        DrawingStateSnapshot DrawingState);

    private readonly record struct SpriteBatchState(
        SpriteSortMode SortMode,
        BlendState BlendState,
        SamplerState SamplerState,
        DepthStencilState DepthStencilState,
        RasterizerState RasterizerState);

    public static void SetActiveBatchState(
        GraphicsDevice graphicsDevice,
        SpriteSortMode sortMode,
        BlendState blendState,
        SamplerState samplerState,
        DepthStencilState depthStencilState,
        RasterizerState rasterizerState)
    {
        Log.Debug("[UiDrawing] SetActiveBatchState called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        ActiveBatchStates[graphicsDevice] = new SpriteBatchState(
            sortMode, blendState, samplerState, depthStencilState, rasterizerState);
        Log.Debug("[UiDrawing] SetActiveBatchState completed for GraphicsDevice={GraphicsDeviceHash}, SortMode={SortMode}", graphicsDevice.GetHashCode(), sortMode);
    }

    public static void ClearActiveBatchState(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] ClearActiveBatchState called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var removed = ActiveBatchStates.Remove(graphicsDevice);
        Log.Debug("[UiDrawing] ClearActiveBatchState completed for GraphicsDevice={GraphicsDeviceHash}, Removed={Removed}", graphicsDevice.GetHashCode(), removed);
    }

    internal static void ResetFrameTelemetry()
    {
        Log.Debug("[UiDrawing] ResetFrameTelemetry called");
        _frameClipPushCount = 0;
        _frameSpriteBatchRestartCount = 0;
        Log.Debug("[UiDrawing] ResetFrameTelemetry completed, ClipPushCount=0, SpriteBatchRestartCount=0");
    }

    internal static (int ClipPushCount, int SpriteBatchRestartCount) ConsumeFrameTelemetry()
    {
        Log.Debug("[UiDrawing] ConsumeFrameTelemetry called");
        var snapshot = (_frameClipPushCount, _frameSpriteBatchRestartCount);
        Log.Debug("[UiDrawing] ConsumeFrameTelemetry returning ClipPushCount={ClipPushCount}, SpriteBatchRestartCount={SpriteBatchRestartCount}", snapshot._frameClipPushCount, snapshot._frameSpriteBatchRestartCount);
        ResetFrameTelemetry();
        return snapshot;
    }

    private static void FlushAndRestartBatch(SpriteBatch spriteBatch)
    {
        Log.Debug("[UiDrawing] FlushAndRestartBatch called for SpriteBatch");
        var graphicsDevice = spriteBatch.GraphicsDevice;
        if (!ActiveBatchStates.TryGetValue(graphicsDevice, out var state))
        {
            Log.Debug("[UiDrawing] FlushAndRestartBatch early exit - no active batch state for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
            return;
        }

        _frameSpriteBatchRestartCount++;
        Log.Debug("[UiDrawing] FlushAndRestartBatch incrementing restart count to {RestartCount}", _frameSpriteBatchRestartCount);
        spriteBatch.End();
        spriteBatch.Begin(
            state.SortMode,
            state.BlendState,
            state.SamplerState,
            state.DepthStencilState,
            state.RasterizerState);
        Log.Debug("[UiDrawing] FlushAndRestartBatch completed for GraphicsDevice={GraphicsDeviceHash}, SortMode={SortMode}", graphicsDevice.GetHashCode(), state.SortMode);
    }

    internal static SuspendedSpriteBatchState SuspendActiveBatch(SpriteBatch spriteBatch)
    {
        Log.Information("[UiDrawing] SuspendActiveBatch called for SpriteBatch");
        var graphicsDevice = spriteBatch.GraphicsDevice;
        if (!ActiveBatchStates.TryGetValue(graphicsDevice, out var state))
        {
            Log.Error("[UiDrawing] SuspendActiveBatch failed - no active batch state for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
            throw new InvalidOperationException("Cannot suspend a SpriteBatch without tracked active state.");
        }

        Log.Debug("[UiDrawing] SuspendActiveBatch capturing state for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var suspendedState = new SuspendedSpriteBatchState(
            state.SortMode,
            state.BlendState,
            state.SamplerState,
            state.DepthStencilState,
            state.RasterizerState,
            graphicsDevice.ScissorRectangle,
            graphicsDevice.GetRenderTargets(),
            CaptureDrawingState(graphicsDevice));

        spriteBatch.End();
        ClearActiveBatchState(graphicsDevice);
        Log.Information("[UiDrawing] SuspendActiveBatch completed for GraphicsDevice={GraphicsDeviceHash}, RenderTargetCount={RenderTargetCount}", graphicsDevice.GetHashCode(), suspendedState.RenderTargets.Length);
        return suspendedState;
    }

    internal static void ResumeSuspendedBatch(SpriteBatch spriteBatch, SuspendedSpriteBatchState suspendedState)
    {
        Log.Information("[UiDrawing] ResumeSuspendedBatch called for SpriteBatch, RenderTargetCount={RenderTargetCount}", suspendedState.RenderTargets.Length);
        var graphicsDevice = spriteBatch.GraphicsDevice;
        if (suspendedState.RenderTargets.Length == 0)
        {
            Log.Debug("[UiDrawing] ResumeSuspendedBatch setting null render target");
            graphicsDevice.SetRenderTarget(null);
        }
        else
        {
            Log.Debug("[UiDrawing] ResumeSuspendedBatch setting {RenderTargetCount} render targets", suspendedState.RenderTargets.Length);
            graphicsDevice.SetRenderTargets(suspendedState.RenderTargets);
        }

        graphicsDevice.ScissorRectangle = suspendedState.ScissorRectangle;
        RestoreDrawingState(graphicsDevice, suspendedState.DrawingState);
        spriteBatch.Begin(
            suspendedState.SortMode,
            suspendedState.BlendState,
            suspendedState.SamplerState,
            suspendedState.DepthStencilState,
            suspendedState.RasterizerState);
        SetActiveBatchState(
            graphicsDevice,
            suspendedState.SortMode,
            suspendedState.BlendState,
            suspendedState.SamplerState,
            suspendedState.DepthStencilState,
            suspendedState.RasterizerState);
        Log.Information("[UiDrawing] ResumeSuspendedBatch completed for GraphicsDevice={GraphicsDeviceHash}, SortMode={SortMode}", graphicsDevice.GetHashCode(), suspendedState.SortMode);
    }

    public static void ResetState(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] ResetState called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var clipStack = GetClipStack(graphicsDevice);
        clipStack.Clear();
        Log.Debug("[UiDrawing] ResetState clearing clip stack, Count={Count}", clipStack.Count);
        graphicsDevice.ScissorRectangle = GetViewportRectangle(graphicsDevice);

        var transformStack = GetTransformStack(graphicsDevice);
        transformStack.Clear();
        Log.Debug("[UiDrawing] ResetState clearing transform stack, Count={Count}", transformStack.Count);
        Log.Debug("[UiDrawing] ResetState completed for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
    }

    internal static void ReleaseDeviceResources(GraphicsDevice? graphicsDevice)
    {
        Log.Debug("[UiDrawing] ReleaseDeviceResources called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice?.GetHashCode() ?? 0);
        if (graphicsDevice == null)
        {
            Log.Debug("[UiDrawing] ReleaseDeviceResources early exit - null graphicsDevice");
            return;
        }

        Log.Debug("[UiDrawing] ReleaseDeviceResources releasing resources for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        ReleaseDeviceResourcesCore(graphicsDevice, disposeSolidTexture: true);
        Log.Debug("[UiDrawing] ReleaseDeviceResources completed for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
    }

    internal static void ReleaseDeviceResourcesForTests(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] ReleaseDeviceResourcesForTests called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        ReleaseDeviceResourcesCore(graphicsDevice, disposeSolidTexture: false);
        Log.Debug("[UiDrawing] ReleaseDeviceResourcesForTests completed for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
    }

    internal static DrawingStateSnapshot CaptureDrawingStateForTests(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] CaptureDrawingStateForTests called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var result = CaptureDrawingState(graphicsDevice);
        Log.Debug("[UiDrawing] CaptureDrawingStateForTests returning snapshot with ClipStack.Length={ClipStackLength}, TransformStack.Length={TransformStackLength}",
            result.ClipStack.Length, result.TransformStack.Length);
        return result;
    }

    internal static void RestoreDrawingStateForTests(GraphicsDevice graphicsDevice, DrawingStateSnapshot snapshot)
    {
        Log.Debug("[UiDrawing] RestoreDrawingStateForTests called for GraphicsDevice={GraphicsDeviceHash}, ClipStack.Length={ClipStackLength}, TransformStack.Length={TransformStackLength}",
            graphicsDevice.GetHashCode(), snapshot.ClipStack.Length, snapshot.TransformStack.Length);
        RestoreDrawingState(graphicsDevice, snapshot);
        Log.Debug("[UiDrawing] RestoreDrawingStateForTests completed for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
    }

    internal static void ClearDrawingStateForTests(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] ClearDrawingStateForTests called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        GetClipStack(graphicsDevice).Clear();
        GetTransformStack(graphicsDevice).Clear();
        Log.Debug("[UiDrawing] ClearDrawingStateForTests completed for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
    }

    internal static void ConfigureDrawingStateForTests(
        GraphicsDevice graphicsDevice,
        IReadOnlyList<Rectangle> clips,
        IReadOnlyList<Matrix> transforms,
        bool includePolygonBuffer = false)
    {
        Log.Debug("[UiDrawing] ConfigureDrawingStateForTests called for GraphicsDevice={GraphicsDeviceHash}, ClipCount={ClipCount}, TransformCount={TransformCount}, IncludePolygonBuffer={IncludePolygonBuffer}",
            graphicsDevice.GetHashCode(), clips.Count, transforms.Count, includePolygonBuffer);
        var clipStack = GetClipStack(graphicsDevice);
        clipStack.Clear();
        for (var i = 0; i < clips.Count; i++)
        {
            clipStack.Push(clips[i]);
        }

        Log.Debug("[UiDrawing] ConfigureDrawingStateForTests pushed {ClipCount} clips", clips.Count);
        var transformStack = GetTransformStack(graphicsDevice);
        transformStack.Clear();
        for (var i = 0; i < transforms.Count; i++)
        {
            transformStack.Push(transforms[i]);
        }

        Log.Debug("[UiDrawing] ConfigureDrawingStateForTests pushed {TransformCount} transforms", transforms.Count);
        if (includePolygonBuffer)
        {
            Log.Debug("[UiDrawing] ConfigureDrawingStateForTests allocating polygon buffer");
            if (PolygonIntersectionBuffers.TryGetValue(graphicsDevice, out var existing))
            {
                ArrayPool<float>.Shared.Return(existing, clearArray: false);
            }

            PolygonIntersectionBuffers[graphicsDevice] = ArrayPool<float>.Shared.Rent(16);
            Log.Debug("[UiDrawing] ConfigureDrawingStateForTests polygon buffer allocated with size 16");
        }
        Log.Debug("[UiDrawing] ConfigureDrawingStateForTests completed for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
    }

    internal static (int ClipCount, int TransformCount, bool HasPolygonBuffer) GetDrawingStateInfoForTests(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] GetDrawingStateInfoForTests called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var result = (
            GetClipStack(graphicsDevice).Count,
            GetTransformStack(graphicsDevice).Count,
            PolygonIntersectionBuffers.ContainsKey(graphicsDevice));
        Log.Debug("[UiDrawing] GetDrawingStateInfoForTests returning ClipCount={ClipCount}, TransformCount={TransformCount}, HasPolygonBuffer={HasPolygonBuffer}",
            result.Item1, result.Item2, result.Item3);
        return result;
    }

    internal static Rectangle GetCurrentClipForTests(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] GetCurrentClipForTests called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var stack = GetClipStack(graphicsDevice);
        var result = stack.Count > 0 ? stack.Peek() : Rectangle.Empty;
        Log.Debug("[UiDrawing] GetCurrentClipForTests returning Count={StackCount}, IsEmpty={IsEmpty}", stack.Count, result.IsEmpty);
        return result;
    }

    internal static Rectangle PushLocalStateForTests(
        GraphicsDevice graphicsDevice,
        bool hasTransform,
        Matrix localTransform,
        bool hasClip,
        LayoutRect clipRect)
    {
        Log.Debug("[UiDrawing] PushLocalStateForTests called for GraphicsDevice={GraphicsDeviceHash}, HasTransform={HasTransform}, HasClip={HasClip}",
            graphicsDevice.GetHashCode(), hasTransform, hasClip);
        PushLocalStateCore(graphicsDevice, null, hasTransform, localTransform, hasClip, clipRect);
        var result = GetCurrentClipForTests(graphicsDevice);
        Log.Debug("[UiDrawing] PushLocalStateForTests returning Clip={Clip}", result);
        return result;
    }

    internal static Rectangle PopLocalStateForTests(
        GraphicsDevice graphicsDevice,
        bool hasTransform,
        bool hasClip)
    {
        Log.Debug("[UiDrawing] PopLocalStateForTests called for GraphicsDevice={GraphicsDeviceHash}, HasTransform={HasTransform}, HasClip={HasClip}",
            graphicsDevice.GetHashCode(), hasTransform, hasClip);
        PopLocalStateCore(graphicsDevice, null, hasTransform, hasClip);
        var result = GetCurrentClipForTests(graphicsDevice);
        Log.Debug("[UiDrawing] PopLocalStateForTests returning Clip={Clip}", result);
        return result;
    }

    internal static void PushLocalState(
        SpriteBatch spriteBatch,
        bool hasTransform,
        Matrix localTransform,
        bool hasClip,
        LayoutRect clipRect)
    {
        Log.Debug("[UiDrawing] PushLocalState called for SpriteBatch, HasTransform={HasTransform}, HasClip={HasClip}", hasTransform, hasClip);
        PushLocalStateCore(spriteBatch.GraphicsDevice, spriteBatch, hasTransform, localTransform, hasClip, clipRect);
        Log.Debug("[UiDrawing] PushLocalState completed");
    }

    internal static void PopLocalState(
        SpriteBatch spriteBatch,
        bool hasTransform,
        bool hasClip)
    {
        Log.Debug("[UiDrawing] PopLocalState called for SpriteBatch, HasTransform={HasTransform}, HasClip={HasClip}", hasTransform, hasClip);
        PopLocalStateCore(spriteBatch.GraphicsDevice, spriteBatch, hasTransform, hasClip);
        Log.Debug("[UiDrawing] PopLocalState completed");
    }

    public static void PushTransform(SpriteBatch spriteBatch, Matrix transform)
    {
        Log.Debug("[UiDrawing] PushTransform called for SpriteBatch");
        PushTransformCore(spriteBatch.GraphicsDevice, transform);
        Log.Debug("[UiDrawing] PushTransform completed");
    }

    private static void PushLocalStateCore(
        GraphicsDevice graphicsDevice,
        SpriteBatch? spriteBatch,
        bool hasTransform,
        Matrix localTransform,
        bool hasClip,
        LayoutRect clipRect)
    {
        Log.Debug("[UiDrawing] PushLocalStateCore called, HasTransform={HasTransform}, HasClip={HasClip}", hasTransform, hasClip);
        if (hasTransform)
        {
            Log.Debug("[UiDrawing] PushLocalStateCore pushing transform");
            PushTransformCore(graphicsDevice, localTransform);
        }

        if (hasClip)
        {
            Log.Debug("[UiDrawing] PushLocalStateCore pushing clip");
            _ = PushClipCore(graphicsDevice, spriteBatch, clipRect, transformRect: true);
        }
        Log.Debug("[UiDrawing] PushLocalStateCore completed");
    }

    private static void PopLocalStateCore(
        GraphicsDevice graphicsDevice,
        SpriteBatch? spriteBatch,
        bool hasTransform,
        bool hasClip)
    {
        Log.Debug("[UiDrawing] PopLocalStateCore called, HasTransform={HasTransform}, HasClip={HasClip}", hasTransform, hasClip);
        if (hasClip)
        {
            Log.Debug("[UiDrawing] PopLocalStateCore popping clip");
            _ = PopClipCore(graphicsDevice, spriteBatch);
        }

        if (hasTransform)
        {
            Log.Debug("[UiDrawing] PopLocalStateCore popping transform");
            PopTransformCore(graphicsDevice);
        }
        Log.Debug("[UiDrawing] PopLocalStateCore completed");
    }

    private static void PushTransformCore(GraphicsDevice graphicsDevice, Matrix transform)
    {
        Log.Debug("[UiDrawing] PushTransformCore called");
        var stack = GetTransformStack(graphicsDevice);
        var combined = stack.Count == 0
            ? transform
            : transform * stack.Peek();
        stack.Push(combined);
        Log.Debug("[UiDrawing] PushTransformCore completed, StackCount={StackCount}", stack.Count);
    }

    public static void PopTransform(SpriteBatch spriteBatch)
    {
        Log.Debug("[UiDrawing] PopTransform called for SpriteBatch");
        PopTransformCore(spriteBatch.GraphicsDevice);
        Log.Debug("[UiDrawing] PopTransform completed");
    }

    private static void PopTransformCore(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] PopTransformCore called");
        var stack = GetTransformStack(graphicsDevice);
        if (stack.Count > 0)
        {
            stack.Pop();
            Log.Debug("[UiDrawing] PopTransformCore popped, RemainingCount={RemainingCount}", stack.Count);
        }
        else
        {
            Log.Warning("[UiDrawing] PopTransformCore called with empty stack");
        }
        Log.Debug("[UiDrawing] PopTransformCore completed");
    }

    public static Vector2 TransformPoint(SpriteBatch spriteBatch, Vector2 point)
    {
        Log.Debug("[UiDrawing] TransformPoint called for SpriteBatch, Point={Point}", point);
        var transform = GetCurrentTransform(spriteBatch.GraphicsDevice);
        var result = Vector2.Transform(point, transform);
        Log.Debug("[UiDrawing] TransformPoint returning {Result}", result);
        return result;
    }

    internal static LayoutRect TransformRectBounds(SpriteBatch spriteBatch, LayoutRect rect)
    {
        Log.Debug("[UiDrawing] TransformRectBounds called for SpriteBatch, Rect={Rect}", rect);
        var result = TransformRect(spriteBatch.GraphicsDevice, rect);
        Log.Debug("[UiDrawing] TransformRectBounds returning {Result}", result);
        return result;
    }

    public static float GetScaleX(SpriteBatch spriteBatch)
    {
        Log.Debug("[UiDrawing] GetScaleX called for SpriteBatch");
        var result = GetCurrentTransform(spriteBatch.GraphicsDevice).M11;
        Log.Debug("[UiDrawing] GetScaleX returning {Result}", result);
        return result;
    }

    public static float GetScaleY(SpriteBatch spriteBatch)
    {
        Log.Debug("[UiDrawing] GetScaleY called for SpriteBatch");
        var result = GetCurrentTransform(spriteBatch.GraphicsDevice).M22;
        Log.Debug("[UiDrawing] GetScaleY returning {Result}", result);
        return result;
    }

    public static void DrawFilledRect(SpriteBatch spriteBatch, LayoutRect rect, Color color, float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawFilledRect called for SpriteBatch, Rect={Rect}, Color={Color}, Opacity={Opacity}", rect, color, opacity);
        var transformed = TransformRect(spriteBatch.GraphicsDevice, rect);
        var width = (int)System.MathF.Round(transformed.Width);
        var height = (int)System.MathF.Round(transformed.Height);
        if (width <= 0 || height <= 0 || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawFilledRect early exit - width={Width}, height={Height}, Alpha={Alpha}", width, height, color.A);
            return;
        }

        var x = (int)System.MathF.Round(transformed.X);
        var y = (int)System.MathF.Round(transformed.Y);
        var texture = GetSolidTexture(spriteBatch.GraphicsDevice);
        spriteBatch.Draw(texture, new Rectangle(x, y, width, height), color * opacity);
        Log.Debug("[UiDrawing] DrawFilledRect completed");
    }

    public static void DrawTexture(
        SpriteBatch spriteBatch,
        Texture2D texture,
        LayoutRect destinationRect,
        Rectangle? sourceRect = null,
        Color? color = null,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawTexture called for SpriteBatch, DestinationRect={DestinationRect}, HasSourceRect={HasSourceRect}, HasColor={HasColor}, Opacity={Opacity}",
            destinationRect, sourceRect.HasValue, color.HasValue, opacity);
        var transformed = TransformRect(spriteBatch.GraphicsDevice, destinationRect);
        var width = (int)System.MathF.Round(transformed.Width);
        var height = (int)System.MathF.Round(transformed.Height);
        if (width <= 0 || height <= 0)
        {
            Log.Debug("[UiDrawing] DrawTexture early exit - width={Width}, height={Height}", width, height);
            return;
        }

        var x = (int)System.MathF.Round(transformed.X);
        var y = (int)System.MathF.Round(transformed.Y);
        var tint = (color ?? Color.White) * opacity;
        spriteBatch.Draw(texture, new Rectangle(x, y, width, height), sourceRect, tint);
        Log.Debug("[UiDrawing] DrawTexture completed");
    }

    internal static void DrawFilledRectPixels(SpriteBatch spriteBatch, Rectangle rect, Color color, float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawFilledRectPixels called for SpriteBatch, Rect={Rect}, Color={Color}, Opacity={Opacity}", rect, color, opacity);
        if (rect.Width <= 0 || rect.Height <= 0 || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawFilledRectPixels early exit - Width={Width}, Height={Height}, Alpha={Alpha}", rect.Width, rect.Height, color.A);
            return;
        }

        var texture = GetSolidTexture(spriteBatch.GraphicsDevice);
        spriteBatch.Draw(texture, rect, color * opacity);
        Log.Debug("[UiDrawing] DrawFilledRectPixels completed");
    }

    internal static void DrawTexturePixels(
        SpriteBatch spriteBatch,
        Texture2D texture,
        Rectangle destinationRect,
        Rectangle? sourceRect = null,
        Color? color = null,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawTexturePixels called for SpriteBatch, DestinationRect={DestinationRect}, HasSourceRect={HasSourceRect}, HasColor={HasColor}, Opacity={Opacity}",
            destinationRect, sourceRect.HasValue, color.HasValue, opacity);
        if (destinationRect.Width <= 0 || destinationRect.Height <= 0)
        {
            Log.Debug("[UiDrawing] DrawTexturePixels early exit - Width={Width}, Height={Height}", destinationRect.Width, destinationRect.Height);
            return;
        }

        var tint = (color ?? Color.White) * opacity;
        spriteBatch.Draw(texture, destinationRect, sourceRect, tint);
        Log.Debug("[UiDrawing] DrawTexturePixels completed");
    }

    public static void DrawRectStroke(
        SpriteBatch spriteBatch,
        LayoutRect rect,
        float thickness,
        Color color,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawRectStroke called for SpriteBatch, Rect={Rect}, Thickness={Thickness}, Color={Color}, Opacity={Opacity}",
            rect, thickness, color, opacity);
        if (thickness <= 0f || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawRectStroke early exit - thickness={Thickness}, Alpha={Alpha}", thickness, color.A);
            return;
        }

        DrawFilledRect(spriteBatch, new LayoutRect(rect.X, rect.Y, rect.Width, thickness), color, opacity);
        DrawFilledRect(
            spriteBatch,
            new LayoutRect(rect.X, rect.Y + rect.Height - thickness, rect.Width, thickness),
            color,
            opacity);
        DrawFilledRect(spriteBatch, new LayoutRect(rect.X, rect.Y, thickness, rect.Height), color, opacity);
        DrawFilledRect(
            spriteBatch,
            new LayoutRect(rect.X + rect.Width - thickness, rect.Y, thickness, rect.Height),
            color,
            opacity);
        Log.Debug("[UiDrawing] DrawRectStroke completed");
    }

    public static void DrawFilledCircle(
        SpriteBatch spriteBatch,
        Vector2 center,
        float radius,
        Color color,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawFilledCircle called for SpriteBatch, Center={Center}, Radius={Radius}, Color={Color}, Opacity={Opacity}",
            center, radius, color, opacity);
        if (radius <= 0f || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawFilledCircle early exit - radius={Radius}, Alpha={Alpha}", radius, color.A);
            return;
        }

        var points = GetCirclePoints(radius);
        Log.Debug("[UiDrawing] DrawFilledCircle obtained {PointCount} circle points", points.Count);
        PushTransform(spriteBatch, Matrix.CreateTranslation(center.X, center.Y, 0f));
        try
        {
            DrawFilledPolygon(spriteBatch, points, color, opacity);
        }
        finally
        {
            PopTransform(spriteBatch);
        }
        Log.Debug("[UiDrawing] DrawFilledCircle completed");
    }

    public static void DrawCircleStroke(
        SpriteBatch spriteBatch,
        Vector2 center,
        float radius,
        float thickness,
        Color color,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawCircleStroke called for SpriteBatch, Center={Center}, Radius={Radius}, Thickness={Thickness}, Color={Color}, Opacity={Opacity}",
            center, radius, thickness, color, opacity);
        if (thickness <= 0f || radius <= 0f || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawCircleStroke early exit - thickness={Thickness}, radius={Radius}, Alpha={Alpha}", thickness, radius, color.A);
            return;
        }

        var points = GetCirclePoints(radius);
        Log.Debug("[UiDrawing] DrawCircleStroke obtained {PointCount} circle points", points.Count);
        PushTransform(spriteBatch, Matrix.CreateTranslation(center.X, center.Y, 0f));
        try
        {
            DrawPolyline(spriteBatch, points, closed: true, thickness, color, opacity);
        }
        finally
        {
            PopTransform(spriteBatch);
        }
        Log.Debug("[UiDrawing] DrawCircleStroke completed");
    }

    public static void DrawLine(
        SpriteBatch spriteBatch,
        Vector2 start,
        Vector2 end,
        float thickness,
        Color color,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawLine called for SpriteBatch, Start={Start}, End={End}, Thickness={Thickness}, Color={Color}, Opacity={Opacity}",
            start, end, thickness, color, opacity);
        if (thickness <= 0f || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawLine early exit - thickness={Thickness}, Alpha={Alpha}", thickness, color.A);
            return;
        }

        var transformedStart = TransformPoint(spriteBatch, start);
        var transformedEnd = TransformPoint(spriteBatch, end);
        var direction = transformedEnd - transformedStart;
        var length = direction.Length();
        if (length <= 0.0001f)
        {
            Log.Debug("[UiDrawing] DrawLine early exit - length={Length}", length);
            return;
        }

        var angle = System.MathF.Atan2(direction.Y, direction.X);
        var texture = GetSolidTexture(spriteBatch.GraphicsDevice);
        spriteBatch.Draw(
            texture,
            transformedStart,
            null,
            color * opacity,
            angle,
            new Vector2(0f, 0.5f),
            new Vector2(length, thickness),
            SpriteEffects.None,
            0f);
        Log.Debug("[UiDrawing] DrawLine completed, Length={Length}, Angle={Angle}", length, angle);
    }

    public static void DrawPolyline(
        SpriteBatch spriteBatch,
        IReadOnlyList<Vector2> points,
        bool closed,
        float thickness,
        Color color,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawPolyline called for SpriteBatch, PointCount={PointCount}, Closed={Closed}, Thickness={Thickness}, Color={Color}, Opacity={Opacity}",
            points.Count, closed, thickness, color, opacity);
        if (points.Count < 2 || thickness <= 0f || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawPolyline early exit - PointCount={PointCount}, Thickness={Thickness}, Alpha={Alpha}", points.Count, thickness, color.A);
            return;
        }

        for (var i = 1; i < points.Count; i++)
        {
            DrawLine(spriteBatch, points[i - 1], points[i], thickness, color, opacity);
        }

        if (closed)
        {
            DrawLine(spriteBatch, points[^1], points[0], thickness, color, opacity);
            Log.Debug("[UiDrawing] DrawPolyline drew closing segment");
        }
        Log.Debug("[UiDrawing] DrawPolyline completed, SegmentCount={SegmentCount}", closed ? points.Count : points.Count - 1);
    }

    public static void DrawFilledPolygon(
        SpriteBatch spriteBatch,
        IReadOnlyList<Vector2> points,
        Color color,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawFilledPolygon called for SpriteBatch, PointCount={PointCount}, Color={Color}, Opacity={Opacity}",
            points.Count, color, opacity);
        if (points.Count < 3 || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawFilledPolygon early exit - PointCount={PointCount}, Alpha={Alpha}", points.Count, color.A);
            return;
        }

        var pointCount = points.Count;
        var transformed = GetPolygonVertexBuffer(spriteBatch.GraphicsDevice, pointCount);
        var minY = float.PositiveInfinity;
        var maxY = float.NegativeInfinity;
        for (var i = 0; i < pointCount; i++)
        {
            var point = TransformPoint(spriteBatch, points[i]);
            transformed[i] = point;
            minY = System.MathF.Min(minY, point.Y);
            maxY = System.MathF.Max(maxY, point.Y);
        }

        Log.Debug("[UiDrawing] DrawFilledPolygon transformed points, MinY={MinY}, MaxY={MaxY}", minY, maxY);
        FillPolygon(spriteBatch, transformed, pointCount, minY, maxY, color, opacity);
        Log.Debug("[UiDrawing] DrawFilledPolygon completed");
    }

    public static void DrawFilledPolygon(
        SpriteBatch spriteBatch,
        ReadOnlySpan<Vector2> points,
        Color color,
        float opacity = 1f)
    {
        Log.Debug("[UiDrawing] DrawFilledPolygon (span overload) called for SpriteBatch, PointCount={PointCount}, Color={Color}, Opacity={Opacity}",
            points.Length, color, opacity);
        if (points.Length < 3 || color.A == 0)
        {
            Log.Debug("[UiDrawing] DrawFilledPolygon (span) early exit - PointCount={PointCount}, Alpha={Alpha}", points.Length, color.A);
            return;
        }

        var pointCount = points.Length;
        var transformed = GetPolygonVertexBuffer(spriteBatch.GraphicsDevice, pointCount);
        var minY = float.PositiveInfinity;
        var maxY = float.NegativeInfinity;
        for (var i = 0; i < pointCount; i++)
        {
            var point = TransformPoint(spriteBatch, points[i]);
            transformed[i] = point;
            minY = System.MathF.Min(minY, point.Y);
            maxY = System.MathF.Max(maxY, point.Y);
        }

        Log.Debug("[UiDrawing] DrawFilledPolygon (span) transformed points, MinY={MinY}, MaxY={MaxY}", minY, maxY);
        FillPolygon(spriteBatch, transformed, pointCount, minY, maxY, color, opacity);
        Log.Debug("[UiDrawing] DrawFilledPolygon (span) completed");
    }

    private static void FillPolygon(
        SpriteBatch spriteBatch,
        Vector2[] transformed,
        int pointCount,
        float minY,
        float maxY,
        Color color,
        float opacity)
    {
        Log.Debug("[UiDrawing] FillPolygon called for SpriteBatch, PointCount={PointCount}, MinY={MinY}, MaxY={MaxY}, Color={Color}, Opacity={Opacity}",
            pointCount, minY, maxY, color, opacity);

        var scanMin = (int)System.MathF.Floor(minY);
        var scanMax = (int)System.MathF.Ceiling(maxY);
        Log.Debug("[UiDrawing] FillPolygon scan range: ScanMin={ScanMin}, ScanMax={ScanMax}", scanMin, scanMax);
        var intersectionBuffer = GetPolygonIntersectionBuffer(spriteBatch.GraphicsDevice, pointCount);
        var totalIntersectionCount = 0;
        var lineCount = 0;
        for (var y = scanMin; y <= scanMax; y++)
        {
            var intersectionCount = 0;
            for (var i = 0; i < pointCount; i++)
            {
                var a = transformed[i];
                var b = transformed[(i + 1) % pointCount];
                if (System.MathF.Abs(a.Y - b.Y) < 0.0001f)
                {
                    continue;
                }

                var minEdgeY = System.MathF.Min(a.Y, b.Y);
                var maxEdgeY = System.MathF.Max(a.Y, b.Y);
                if (y < minEdgeY || y >= maxEdgeY)
                {
                    continue;
                }

                var t = (y - a.Y) / (b.Y - a.Y);
                if (intersectionCount == intersectionBuffer.Length)
                {
                    intersectionBuffer = GrowPolygonIntersectionBuffer(spriteBatch.GraphicsDevice, intersectionBuffer.Length * 2);
                    Log.Debug("[UiDrawing] FillPolygon grew intersection buffer to {NewSize}", intersectionBuffer.Length);
                }

                intersectionBuffer[intersectionCount++] = a.X + (t * (b.X - a.X));
            }

            if (intersectionCount < 2)
            {
                continue;
            }

            totalIntersectionCount += intersectionCount;
            Array.Sort(intersectionBuffer, 0, intersectionCount);
            for (var i = 0; i + 1 < intersectionCount; i += 2)
            {
                var start = intersectionBuffer[i];
                var end = intersectionBuffer[i + 1];
                if (end <= start)
                {
                    continue;
                }

                var width = end - start;
                var texture = GetSolidTexture(spriteBatch.GraphicsDevice);
                spriteBatch.Draw(
                    texture,
                    new Rectangle(
                        (int)System.MathF.Round(start),
                        y,
                        System.Math.Max(1, (int)System.MathF.Round(width)),
                        1),
                    color * opacity);
                lineCount++;
            }
        }
        Log.Debug("[UiDrawing] FillPolygon completed, TotalIntersections={TotalIntersections}, LinesDrawn={LineCount}", totalIntersectionCount, lineCount);
    }

    private static Texture2D GetSolidTexture(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] GetSolidTexture called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        if (SolidTextures.TryGetValue(graphicsDevice, out var texture))
        {
            Log.Debug("[UiDrawing] GetSolidTexture cache hit for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
            return texture;
        }

        Log.Debug("[UiDrawing] GetSolidTexture cache miss, creating new texture for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        texture = new Texture2D(graphicsDevice, 1, 1);
        texture.SetData(new[] { Color.White });
        SolidTextures[graphicsDevice] = texture;
        Log.Debug("[UiDrawing] GetSolidTexture created and cached new texture for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        return texture;
    }

    public static void PushClip(SpriteBatch spriteBatch, LayoutRect rect)
    {
        Log.Debug("[UiDrawing] PushClip called for SpriteBatch, Rect={Rect}", rect);
        _ = PushClipCore(spriteBatch.GraphicsDevice, spriteBatch, rect, transformRect: true);
        Log.Debug("[UiDrawing] PushClip completed");
    }

    internal static void PushAbsoluteClip(SpriteBatch spriteBatch, LayoutRect rect)
    {
        Log.Debug("[UiDrawing] PushAbsoluteClip called for SpriteBatch, Rect={Rect}", rect);
        _ = PushClipCore(spriteBatch.GraphicsDevice, spriteBatch, rect, transformRect: false);
        Log.Debug("[UiDrawing] PushAbsoluteClip completed");
    }

    private static Rectangle PushClipCore(
        GraphicsDevice graphicsDevice,
        SpriteBatch? spriteBatch,
        LayoutRect rect,
        bool transformRect)
    {
        Log.Debug("[UiDrawing] PushClipCore called for GraphicsDevice={GraphicsDeviceHash}, TransformRect={TransformRect}", graphicsDevice.GetHashCode(), transformRect);
        var stack = GetClipStack(graphicsDevice);
        var clip = transformRect
            ? ToRectangle(TransformRect(graphicsDevice, rect))
            : ToRectangle(rect);
        if (stack.Count > 0)
        {
            clip = Rectangle.Intersect(stack.Peek(), clip);
            Log.Debug("[UiDrawing] PushClipCore intersected with existing clip, Result={Clip}", clip);
        }
        else
        {
            clip = Rectangle.Intersect(GetViewportRectangle(graphicsDevice), clip);
            Log.Debug("[UiDrawing] PushClipCore intersected with viewport, Result={Clip}", clip);
        }

        if (clip.Width < 0 || clip.Height < 0)
        {
            clip = Rectangle.Empty;
            Log.Debug("[UiDrawing] PushClipCore resulting clip is empty");
        }

        stack.Push(clip);
        _frameClipPushCount++;
        Log.Debug("[UiDrawing] PushClipCore pushed clip, StackCount={StackCount}, FrameClipPushCount={FrameClipPushCount}", stack.Count, _frameClipPushCount);
        if (spriteBatch != null && graphicsDevice.ScissorRectangle != clip)
        {
            Log.Debug("[UiDrawing] PushClipCore flushing batch due to scissor change");
            FlushAndRestartBatch(spriteBatch);
            graphicsDevice.ScissorRectangle = clip;
        }

        Log.Debug("[UiDrawing] PushClipCore returning {Clip}", clip);
        return clip;
    }

    public static void PopClip(SpriteBatch spriteBatch)
    {
        Log.Debug("[UiDrawing] PopClip called for SpriteBatch");
        _ = PopClipCore(spriteBatch.GraphicsDevice, spriteBatch);
        Log.Debug("[UiDrawing] PopClip completed");
    }

    private static Rectangle PopClipCore(GraphicsDevice graphicsDevice, SpriteBatch? spriteBatch)
    {
        Log.Debug("[UiDrawing] PopClipCore called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var stack = GetClipStack(graphicsDevice);
        if (stack.Count > 0)
        {
            stack.Pop();
            Log.Debug("[UiDrawing] PopClipCore popped, RemainingCount={RemainingCount}", stack.Count);
        }
        else
        {
            Log.Warning("[UiDrawing] PopClipCore called with empty stack");
        }

        var nextClip = stack.Count > 0
            ? stack.Peek()
            : GetViewportRectangle(graphicsDevice);
        Log.Debug("[UiDrawing] PopClipCore next clip is {NextClip}, StackCount={StackCount}", nextClip, stack.Count);
        if (spriteBatch != null && graphicsDevice.ScissorRectangle != nextClip)
        {
            Log.Debug("[UiDrawing] PopClipCore flushing batch due to scissor change");
            FlushAndRestartBatch(spriteBatch);
            graphicsDevice.ScissorRectangle = nextClip;
        }

        Log.Debug("[UiDrawing] PopClipCore returning {NextClip}", nextClip);
        return nextClip;
    }

    private static Stack<Rectangle> GetClipStack(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] GetClipStack called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        if (ClipStacks.TryGetValue(graphicsDevice, out var stack))
        {
            Log.Debug("[UiDrawing] GetClipStack cache hit, Count={Count}", stack.Count);
            return stack;
        }

        stack = new Stack<Rectangle>();
        ClipStacks[graphicsDevice] = stack;
        Log.Debug("[UiDrawing] GetClipStack created new stack for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        return stack;
    }

    private static Stack<Matrix> GetTransformStack(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] GetTransformStack called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        if (TransformStacks.TryGetValue(graphicsDevice, out var stack))
        {
            Log.Debug("[UiDrawing] GetTransformStack cache hit, Count={Count}", stack.Count);
            return stack;
        }

        stack = new Stack<Matrix>();
        TransformStacks[graphicsDevice] = stack;
        Log.Debug("[UiDrawing] GetTransformStack created new stack for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        return stack;
    }

    private static Matrix GetCurrentTransform(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] GetCurrentTransform called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var stack = GetTransformStack(graphicsDevice);
        var result = stack.Count == 0 ? Matrix.Identity : stack.Peek();
        Log.Debug("[UiDrawing] GetCurrentTransform returning identity={IsIdentity}, StackCount={StackCount}", result == Matrix.Identity, stack.Count);
        return result;
    }

    private static DrawingStateSnapshot CaptureDrawingState(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] CaptureDrawingState called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var result = new DrawingStateSnapshot(
            SnapshotStack(GetClipStack(graphicsDevice)),
            SnapshotStack(GetTransformStack(graphicsDevice)));
        Log.Debug("[UiDrawing] CaptureDrawingState returning ClipStack.Length={ClipStackLength}, TransformStack.Length={TransformStackLength}",
            result.ClipStack.Length, result.TransformStack.Length);
        return result;
    }

    private static void RestoreDrawingState(GraphicsDevice graphicsDevice, DrawingStateSnapshot snapshot)
    {
        Log.Debug("[UiDrawing] RestoreDrawingState called for GraphicsDevice={GraphicsDeviceHash}, ClipStack.Length={ClipStackLength}, TransformStack.Length={TransformStackLength}",
            graphicsDevice.GetHashCode(), snapshot.ClipStack.Length, snapshot.TransformStack.Length);
        RestoreStack(GetClipStack(graphicsDevice), snapshot.ClipStack);
        RestoreStack(GetTransformStack(graphicsDevice), snapshot.TransformStack);
        Log.Debug("[UiDrawing] RestoreDrawingState completed");
    }

    private static T[] SnapshotStack<T>(Stack<T> stack)
    {
        Log.Debug("[UiDrawing] SnapshotStack called, Count={Count}", stack.Count);
        if (stack.Count == 0)
        {
            Log.Debug("[UiDrawing] SnapshotStack returning empty array");
            return Array.Empty<T>();
        }

        var snapshot = stack.ToArray();
        Array.Reverse(snapshot);
        Log.Debug("[UiDrawing] SnapshotStack returning array of length {Length}", snapshot.Length);
        return snapshot;
    }

    private static void RestoreStack<T>(Stack<T> stack, IReadOnlyList<T> snapshot)
    {
        Log.Debug("[UiDrawing] RestoreStack called, SnapshotCount={SnapshotCount}", snapshot.Count);
        stack.Clear();
        for (var i = 0; i < snapshot.Count; i++)
        {
            stack.Push(snapshot[i]);
        }
        Log.Debug("[UiDrawing] RestoreStack completed, RestoredCount={RestoredCount}", snapshot.Count);
    }

    private static void ReleaseDeviceResourcesCore(GraphicsDevice graphicsDevice, bool disposeSolidTexture)
    {
        Log.Debug("[UiDrawing] ReleaseDeviceResourcesCore called for GraphicsDevice={GraphicsDeviceHash}, DisposeSolidTexture={DisposeSolidTexture}",
            graphicsDevice.GetHashCode(), disposeSolidTexture);
        if (SolidTextures.Remove(graphicsDevice, out var texture) && disposeSolidTexture)
        {
            Log.Debug("[UiDrawing] ReleaseDeviceResourcesCore disposing solid texture");
            texture.Dispose();
        }

        if (PolygonVertexBuffers.Remove(graphicsDevice, out var vertexBuffer))
        {
            Log.Debug("[UiDrawing] ReleaseDeviceResourcesCore returning vertex buffer of length {Length}", vertexBuffer.Length);
            ArrayPool<Vector2>.Shared.Return(vertexBuffer, clearArray: false);
        }

        if (PolygonIntersectionBuffers.Remove(graphicsDevice, out var buffer))
        {
            Log.Debug("[UiDrawing] ReleaseDeviceResourcesCore returning intersection buffer of length {Length}", buffer.Length);
            ArrayPool<float>.Shared.Return(buffer, clearArray: false);
        }

        ClipStacks.Remove(graphicsDevice);
        TransformStacks.Remove(graphicsDevice);
        ActiveBatchStates.Remove(graphicsDevice);
        Log.Debug("[UiDrawing] ReleaseDeviceResourcesCore completed, Removed all device resources");
    }

    private static float[] GetPolygonIntersectionBuffer(GraphicsDevice graphicsDevice, int requiredSize)
    {
        Log.Debug("[UiDrawing] GetPolygonIntersectionBuffer called for GraphicsDevice={GraphicsDeviceHash}, RequiredSize={RequiredSize}",
            graphicsDevice.GetHashCode(), requiredSize);
        if (PolygonIntersectionBuffers.TryGetValue(graphicsDevice, out var buffer) && buffer.Length >= requiredSize)
        {
            Log.Debug("[UiDrawing] GetPolygonIntersectionBuffer cache hit, BufferLength={BufferLength}", buffer.Length);
            return buffer;
        }

        var result = GrowPolygonIntersectionBuffer(graphicsDevice, Math.Max(requiredSize, 16));
        Log.Debug("[UiDrawing] GetPolygonIntersectionBuffer grew buffer to {NewLength}", result.Length);
        return result;
    }

    private static Vector2[] GetPolygonVertexBuffer(GraphicsDevice graphicsDevice, int requiredSize)
    {
        Log.Debug("[UiDrawing] GetPolygonVertexBuffer called for GraphicsDevice={GraphicsDeviceHash}, RequiredSize={RequiredSize}",
            graphicsDevice.GetHashCode(), requiredSize);
        if (PolygonVertexBuffers.TryGetValue(graphicsDevice, out var buffer) && buffer.Length >= requiredSize)
        {
            Log.Debug("[UiDrawing] GetPolygonVertexBuffer cache hit, BufferLength={BufferLength}", buffer.Length);
            return buffer;
        }

        var result = GrowPolygonVertexBuffer(graphicsDevice, Math.Max(requiredSize, 16));
        Log.Debug("[UiDrawing] GetPolygonVertexBuffer grew buffer to {NewLength}", result.Length);
        return result;
    }

    private static Vector2[] GrowPolygonVertexBuffer(GraphicsDevice graphicsDevice, int requiredSize)
    {
        Log.Debug("[UiDrawing] GrowPolygonVertexBuffer called for GraphicsDevice={GraphicsDeviceHash}, RequiredSize={RequiredSize}",
            graphicsDevice.GetHashCode(), requiredSize);
        var newBuffer = ArrayPool<Vector2>.Shared.Rent(requiredSize);
        if (PolygonVertexBuffers.TryGetValue(graphicsDevice, out var existing))
        {
            Log.Debug("[UiDrawing] GrowPolygonVertexBuffer returning existing buffer of length {ExistingLength}", existing.Length);
            ArrayPool<Vector2>.Shared.Return(existing, clearArray: false);
        }

        PolygonVertexBuffers[graphicsDevice] = newBuffer;
        Log.Debug("[UiDrawing] GrowPolygonVertexBuffer assigned new buffer of length {NewLength}", newBuffer.Length);
        return newBuffer;
    }

    private static float[] GrowPolygonIntersectionBuffer(GraphicsDevice graphicsDevice, int requiredSize)
    {
        Log.Debug("[UiDrawing] GrowPolygonIntersectionBuffer called for GraphicsDevice={GraphicsDeviceHash}, RequiredSize={RequiredSize}",
            graphicsDevice.GetHashCode(), requiredSize);
        var newBuffer = ArrayPool<float>.Shared.Rent(requiredSize);
        if (PolygonIntersectionBuffers.TryGetValue(graphicsDevice, out var existing))
        {
            Log.Debug("[UiDrawing] GrowPolygonIntersectionBuffer returning existing buffer of length {ExistingLength}", existing.Length);
            ArrayPool<float>.Shared.Return(existing, clearArray: false);
        }

        PolygonIntersectionBuffers[graphicsDevice] = newBuffer;
        Log.Debug("[UiDrawing] GrowPolygonIntersectionBuffer assigned new buffer of length {NewLength}", newBuffer.Length);
        return newBuffer;
    }

    private static IReadOnlyList<Vector2> GetCirclePoints(float radius)
    {
        Log.Debug("[UiDrawing] GetCirclePoints called, Radius={Radius}", radius);
        var segmentCount = Math.Clamp((int)MathF.Ceiling(radius * 1.5f), 12, 48);
        var radiusBucket = Math.Clamp((int)MathF.Round(radius * 100f), 1, 8192);
        var key = new CircleCacheKey(radiusBucket, segmentCount);
        Log.Debug("[UiDrawing] GetCirclePoints computed SegmentCount={SegmentCount}, RadiusBucket={RadiusBucket}", segmentCount, radiusBucket);
        if (CirclePointTemplates.TryGetValue(key, out var cached))
        {
            Log.Debug("[UiDrawing] GetCirclePoints cache hit");
            return cached;
        }

        var bucketedRadius = radiusBucket / 100f;
        var points = new Vector2[segmentCount];
        for (var i = 0; i < segmentCount; i++)
        {
            var angle = (MathF.PI * 2f * i) / segmentCount;
            points[i] = new Vector2(
                MathF.Cos(angle) * bucketedRadius,
                MathF.Sin(angle) * bucketedRadius);
        }

        CirclePointTemplates[key] = points;
        Log.Debug("[UiDrawing] GetCirclePoints cache miss, cached {PointCount} points", points.Length);
        return points;
    }

    private readonly record struct CircleCacheKey(int RadiusBucket, int SegmentCount);

    private static LayoutRect TransformRect(GraphicsDevice graphicsDevice, LayoutRect rect)
    {
        Log.Debug("[UiDrawing] TransformRect called for GraphicsDevice={GraphicsDeviceHash}, Rect={Rect}", graphicsDevice.GetHashCode(), rect);
        var transform = GetCurrentTransform(graphicsDevice);
        if (transform == Matrix.Identity)
        {
            Log.Debug("[UiDrawing] TransformRect returning original rect (identity transform)");
            return rect;
        }

        var topLeft = Vector2.Transform(new Vector2(rect.X, rect.Y), transform);
        var topRight = Vector2.Transform(new Vector2(rect.X + rect.Width, rect.Y), transform);
        var bottomLeft = Vector2.Transform(new Vector2(rect.X, rect.Y + rect.Height), transform);
        var bottomRight = Vector2.Transform(new Vector2(rect.X + rect.Width, rect.Y + rect.Height), transform);

        var minX = System.MathF.Min(System.MathF.Min(topLeft.X, topRight.X), System.MathF.Min(bottomLeft.X, bottomRight.X));
        var maxX = System.MathF.Max(System.MathF.Max(topLeft.X, topRight.X), System.MathF.Max(bottomLeft.X, bottomRight.X));
        var minY = System.MathF.Min(System.MathF.Min(topLeft.Y, topRight.Y), System.MathF.Min(bottomLeft.Y, bottomRight.Y));
        var maxY = System.MathF.Max(System.MathF.Max(topLeft.Y, topRight.Y), System.MathF.Max(bottomLeft.Y, bottomRight.Y));

        var result = new LayoutRect(minX, minY, maxX - minX, maxY - minY);
        Log.Debug("[UiDrawing] TransformRect returning {Result}", result);
        return result;
    }

    private static Rectangle ToRectangle(LayoutRect rect)
    {
        Log.Debug("[UiDrawing] ToRectangle called, Rect={Rect}", rect);
        var x = (int)System.MathF.Round(rect.X);
        var y = (int)System.MathF.Round(rect.Y);
        var width = System.Math.Max(0, (int)System.MathF.Round(rect.Width));
        var height = System.Math.Max(0, (int)System.MathF.Round(rect.Height));
        var result = new Rectangle(x, y, width, height);
        Log.Debug("[UiDrawing] ToRectangle returning {Result}", result);
        return result;
    }

    private static Rectangle GetViewportRectangle(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiDrawing] GetViewportRectangle called for GraphicsDevice={GraphicsDeviceHash}", graphicsDevice.GetHashCode());
        var viewport = graphicsDevice.Viewport;
        var result = new Rectangle(viewport.X, viewport.Y, viewport.Width, viewport.Height);
        Log.Debug("[UiDrawing] GetViewportRectangle returning {Result}", result);
        return result;
    }
}
