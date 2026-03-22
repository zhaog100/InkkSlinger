using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class SurfacePresenterBase : FrameworkElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SurfacePresenterBase>();

    public static readonly DependencyProperty StretchProperty =
        DependencyProperty.Register(
            nameof(Stretch),
            typeof(Stretch),
            typeof(SurfacePresenterBase),
            new FrameworkPropertyMetadata(
                Stretch.Uniform,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StretchDirectionProperty =
        DependencyProperty.Register(
            nameof(StretchDirection),
            typeof(StretchDirection),
            typeof(SurfacePresenterBase),
            new FrameworkPropertyMetadata(
                StretchDirection.Both,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    private LayoutRect _renderRect;
    private ImageSource? _cachedResolvedSurface;
    private ImageSource? _cachedSurfaceRequest;

    public Stretch Stretch
    {
        get => GetValue<Stretch>(StretchProperty);
        set => SetValue(StretchProperty, value);
    }

    public StretchDirection StretchDirection
    {
        get => GetValue<StretchDirection>(StretchDirectionProperty);
        set => SetValue(StretchDirectionProperty, value);
    }

    protected abstract ImageSource? RequestedSurface { get; }

    protected void InvalidateResolvedSurfaceCache()
    {
        Log.Debug("[SurfacePresenterBase] InvalidateResolvedSurfaceCache called");
        _cachedSurfaceRequest = null;
        _cachedResolvedSurface = null;
        Log.Debug("[SurfacePresenterBase] InvalidateResolvedSurfaceCache cache invalidated: _cachedSurfaceRequest=null, _cachedResolvedSurface=null");
    }

    protected ImageSource? ResolveRequestedSurface()
    {
        Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface entry");
        var requested = RequestedSurface;
        Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface requested={Requested}", requested);

        if (requested == null)
        {
            Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface early exit: requested is null");
            return null;
        }

        if (requested.HasPixelSize)
        {
            Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface early exit: requested.HasPixelSize=true, returning requested directly");
            return requested;
        }

        if (ReferenceEquals(_cachedSurfaceRequest, requested) && _cachedResolvedSurface != null)
        {
            Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface cache hit: _cachedSurfaceRequest equals requested and _cachedResolvedSurface is not null, returning cached");
            return _cachedResolvedSurface;
        }

        Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface resolving surface");
        var resolved = requested.Resolve();
        Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface resolved={Resolved}", resolved);

        if (resolved != null && resolved.HasPixelSize)
        {
            Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface caching resolved surface");
            _cachedSurfaceRequest = requested;
            _cachedResolvedSurface = resolved;
            Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface cache updated: _cachedSurfaceRequest={CachedSurfaceRequest}, _cachedResolvedSurface={CachedResolvedSurface}",
                _cachedSurfaceRequest, _cachedResolvedSurface);
            return resolved;
        }

        Log.Debug("[SurfacePresenterBase] ResolveRequestedSurface early exit: resolved is null or has no pixel size");
        return null;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[SurfacePresenterBase] MeasureOverride entry: availableSize={AvailableSize}", availableSize);
        if (!TryGetNaturalSize(out var naturalSize))
        {
            Log.Debug("[SurfacePresenterBase] MeasureOverride early exit: TryGetNaturalSize returned false, returning Vector2.Zero");
            return Vector2.Zero;
        }

        Log.Debug("[SurfacePresenterBase] MeasureOverride naturalSize={NaturalSize}", naturalSize);
        var scale = ComputeScaleFactor(availableSize, naturalSize, Stretch, StretchDirection);
        Log.Debug("[SurfacePresenterBase] MeasureOverride computed scale={Scale}", scale);

        var result = new Vector2(
            naturalSize.X * scale.X,
            naturalSize.Y * scale.Y);
        Log.Debug("[SurfacePresenterBase] MeasureOverride exit: returning {Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[SurfacePresenterBase] ArrangeOverride entry: finalSize={FinalSize}", finalSize);
        _renderRect = new LayoutRect(LayoutSlot.X, LayoutSlot.Y, 0f, 0f);
        Log.Debug("[SurfacePresenterBase] ArrangeOverride _renderRect initialized to {RenderRect}", _renderRect);

        if (!TryGetNaturalSize(out var naturalSize))
        {
            Log.Debug("[SurfacePresenterBase] ArrangeOverride early exit: TryGetNaturalSize returned false, returning finalSize={FinalSize}", finalSize);
            return finalSize;
        }

        Log.Debug("[SurfacePresenterBase] ArrangeOverride naturalSize={NaturalSize}", naturalSize);
        var scale = ComputeScaleFactor(finalSize, naturalSize, Stretch, StretchDirection);
        var renderWidth = naturalSize.X * scale.X;
        var renderHeight = naturalSize.Y * scale.Y;
        var offsetX = (finalSize.X - renderWidth) / 2f;
        var offsetY = (finalSize.Y - renderHeight) / 2f;

        Log.Debug("[SurfacePresenterBase] ArrangeOverride scale={Scale}, renderWidth={RenderWidth}, renderHeight={RenderHeight}, offsetX={OffsetX}, offsetY={OffsetY}",
            scale, renderWidth, renderHeight, offsetX, offsetY);

        _renderRect = new LayoutRect(
            LayoutSlot.X + offsetX,
            LayoutSlot.Y + offsetY,
            renderWidth,
            renderHeight);

        Log.Debug("[SurfacePresenterBase] ArrangeOverride _renderRect updated to {RenderRect}", _renderRect);
        Log.Information("[SurfacePresenterBase] ArrangeOverride completed: returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[SurfacePresenterBase] TryGetClipRect entry");
        clipRect = LayoutSlot;
        Log.Debug("[SurfacePresenterBase] TryGetClipRect exit: clipRect={ClipRect}, returning true", clipRect);
        return true;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[SurfacePresenterBase] OnRender entry");
        base.OnRender(spriteBatch);
        Log.Debug("[SurfacePresenterBase] OnRender base.OnRender completed");

        if (!TryGetRenderableTexture(out var texture))
        {
            Log.Debug("[SurfacePresenterBase] OnRender early exit: TryGetRenderableTexture returned false");
            return;
        }

        Log.Debug("[SurfacePresenterBase] OnRender rendering texture: texture={Texture}, _renderRect={RenderRect}, Opacity={Opacity}",
            texture, _renderRect, Opacity);
        UiDrawing.DrawTexture(spriteBatch, texture, _renderRect, opacity: Opacity);
        Log.Information("[SurfacePresenterBase] OnRender completed");
    }

    private bool TryGetNaturalSize(out Vector2 naturalSize)
    {
        Log.Debug("[SurfacePresenterBase] TryGetNaturalSize entry");
        naturalSize = Vector2.Zero;
        var resolvedSurface = ResolveRequestedSurface();
        Log.Debug("[SurfacePresenterBase] TryGetNaturalSize resolvedSurface={ResolvedSurface}", resolvedSurface);

        if (resolvedSurface == null || !resolvedSurface.HasPixelSize)
        {
            Log.Debug("[SurfacePresenterBase] TryGetNaturalSize early exit: resolvedSurface is null or has no pixel size, returning false");
            return false;
        }

        naturalSize = new Vector2(resolvedSurface.PixelWidth, resolvedSurface.PixelHeight);
        Log.Debug("[SurfacePresenterBase] TryGetNaturalSize exit: naturalSize={NaturalSize}, returning true", naturalSize);
        return true;
    }

    private bool TryGetRenderableTexture(out Texture2D texture)
    {
        Log.Debug("[SurfacePresenterBase] TryGetRenderableTexture entry");
        texture = null!;
        var resolvedSurface = ResolveRequestedSurface();
        Log.Debug("[SurfacePresenterBase] TryGetRenderableTexture resolvedSurface={ResolvedSurface}", resolvedSurface);

        if (resolvedSurface?.Texture == null)
        {
            Log.Debug("[SurfacePresenterBase] TryGetRenderableTexture early exit: resolvedSurface is null or Texture is null, returning false");
            return false;
        }

        texture = resolvedSurface.Texture;
        Log.Debug("[SurfacePresenterBase] TryGetRenderableTexture exit: texture={Texture}, returning true", texture);
        return true;
    }

    private static Vector2 ComputeScaleFactor(
        Vector2 availableSize,
        Vector2 contentSize,
        Stretch stretch,
        StretchDirection stretchDirection)
    {
        Log.Debug("[SurfacePresenterBase] ComputeScaleFactor entry: availableSize={AvailableSize}, contentSize={ContentSize}, stretch={Stretch}, stretchDirection={StretchDirection}",
            availableSize, contentSize, stretch, stretchDirection);

        var scaleX = 1f;
        var scaleY = 1f;

        var hasFiniteWidth = !float.IsPositiveInfinity(availableSize.X);
        var hasFiniteHeight = !float.IsPositiveInfinity(availableSize.Y);
        var canComputeX = contentSize.X > 0f;
        var canComputeY = contentSize.Y > 0f;

        Log.Debug("[SurfacePresenterBase] ComputeScaleFactor hasFiniteWidth={HasFiniteWidth}, hasFiniteHeight={HasFiniteHeight}, canComputeX={CanComputeX}, canComputeY={CanComputeY}",
            hasFiniteWidth, hasFiniteHeight, canComputeX, canComputeY);

        if (stretch != Stretch.None && (hasFiniteWidth || hasFiniteHeight))
        {
            Log.Debug("[SurfacePresenterBase] ComputeScaleFactor branch: stretch != Stretch.None && (hasFiniteWidth || hasFiniteHeight)");

            if (canComputeX && hasFiniteWidth)
            {
                scaleX = availableSize.X / contentSize.X;
                Log.Debug("[SurfacePresenterBase] ComputeScaleFactor scaleX computed: scaleX={ScaleX}", scaleX);
            }

            if (canComputeY && hasFiniteHeight)
            {
                scaleY = availableSize.Y / contentSize.Y;
                Log.Debug("[SurfacePresenterBase] ComputeScaleFactor scaleY computed: scaleY={ScaleY}", scaleY);
            }

            if (!hasFiniteWidth)
            {
                scaleX = scaleY;
                Log.Debug("[SurfacePresenterBase] ComputeScaleFactor branch: !hasFiniteWidth, scaleX set to scaleY: scaleX={ScaleX}, scaleY={ScaleY}", scaleX, scaleY);
            }
            else if (!hasFiniteHeight)
            {
                scaleY = scaleX;
                Log.Debug("[SurfacePresenterBase] ComputeScaleFactor branch: !hasFiniteHeight, scaleY set to scaleX: scaleX={ScaleX}, scaleY={ScaleY}", scaleX, scaleY);
            }

            if (stretch == Stretch.Uniform)
            {
                var uniform = MathF.Min(scaleX, scaleY);
                scaleX = uniform;
                scaleY = uniform;
                Log.Debug("[SurfacePresenterBase] ComputeScaleFactor branch: stretch == Stretch.Uniform, uniform={Uniform}", uniform);
            }
            else if (stretch == Stretch.UniformToFill)
            {
                var uniformToFill = MathF.Max(scaleX, scaleY);
                scaleX = uniformToFill;
                scaleY = uniformToFill;
                Log.Debug("[SurfacePresenterBase] ComputeScaleFactor branch: stretch == Stretch.UniformToFill, uniformToFill={UniformToFill}", uniformToFill);
            }
        }

        if (stretchDirection == StretchDirection.UpOnly)
        {
            Log.Debug("[SurfacePresenterBase] ComputeScaleFactor branch: stretchDirection == StretchDirection.UpOnly");
            scaleX = MathF.Max(1f, scaleX);
            scaleY = MathF.Max(1f, scaleY);
            Log.Debug("[SurfacePresenterBase] ComputeScaleFactor after UpOnly clamping: scaleX={ScaleX}, scaleY={ScaleY}", scaleX, scaleY);
        }
        else if (stretchDirection == StretchDirection.DownOnly)
        {
            Log.Debug("[SurfacePresenterBase] ComputeScaleFactor branch: stretchDirection == StretchDirection.DownOnly");
            scaleX = MathF.Min(1f, scaleX);
            scaleY = MathF.Min(1f, scaleY);
            Log.Debug("[SurfacePresenterBase] ComputeScaleFactor after DownOnly clamping: scaleX={ScaleX}, scaleY={ScaleY}", scaleX, scaleY);
        }

        if (float.IsNaN(scaleX) || float.IsInfinity(scaleX))
        {
            Log.Warning("[SurfacePresenterBase] ComputeScaleFactor scaleX is NaN or Infinity, clamping to 1f: scaleX={ScaleX}", scaleX);
            scaleX = 1f;
        }

        if (float.IsNaN(scaleY) || float.IsInfinity(scaleY))
        {
            Log.Warning("[SurfacePresenterBase] ComputeScaleFactor scaleY is NaN or Infinity, clamping to 1f: scaleY={ScaleY}", scaleY);
            scaleY = 1f;
        }

        var result = new Vector2(scaleX, scaleY);
        Log.Debug("[SurfacePresenterBase] ComputeScaleFactor exit: returning {Result}", result);
        return result;
    }
}
