using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class Effect : Freezable
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Effect>();

    public new Effect Clone()
    {
        Log.Debug("[Effects] Effect.Clone entry");
        var result = (Effect)base.Clone();
        Log.Debug("[Effects] Effect.Clone returning result={ResultType}", result.GetType().Name);
        return result;
    }

    public new Effect CloneCurrentValue()
    {
        Log.Debug("[Effects] Effect.CloneCurrentValue entry");
        var result = (Effect)base.CloneCurrentValue();
        Log.Debug("[Effects] Effect.CloneCurrentValue returning result={ResultType}", result.GetType().Name);
        return result;
    }

    internal abstract void Render(UIElement element, SpriteBatch spriteBatch, float elementOpacity);

    internal abstract LayoutRect GetRenderBounds(UIElement element);
}

public sealed class DropShadowEffect : Effect
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Effect>();
    private static readonly Dictionary<ShadowTextureCacheKey, Texture2D> ShadowTextures = new();

    private Color _color = Color.Black;
    private float _shadowDepth;
    private float _blurRadius;
    private float _opacity;

    public Color Color
    {
        get => _color;
        set
        {
            WritePreamble();
            Log.Debug("[Effects] DropShadowEffect.Color setter entered with value={Value}", value);
            if (_color == value)
            {
                Log.Debug("[Effects] DropShadowEffect.Color early return - value unchanged");
                return;
            }

            _color = value;
            WritePostscript();
            Log.Debug("[Effects] DropShadowEffect.Color set to {Color}", _color);
        }
    }

    public float ShadowDepth
    {
        get => _shadowDepth;
        set
        {
            WritePreamble();
            Log.Debug("[Effects] DropShadowEffect.ShadowDepth setter entered with value={Value}", value);
            if (MathF.Abs(_shadowDepth - value) <= 0.0001f)
            {
                Log.Debug("[Effects] DropShadowEffect.ShadowDepth early return - value unchanged (diff={Diff})", MathF.Abs(_shadowDepth - value));
                return;
            }

            _shadowDepth = value;
            WritePostscript();
            Log.Debug("[Effects] DropShadowEffect.ShadowDepth set to {ShadowDepth}", _shadowDepth);
        }
    }

    public float BlurRadius
    {
        get => _blurRadius;
        set
        {
            WritePreamble();
            Log.Debug("[Effects] DropShadowEffect.BlurRadius setter entered with value={Value}", value);
            var clamped = value < 0f ? 0f : value;
            if (clamped < 0f)
            {
                Log.Warning("[Effects] DropShadowEffect.BlurRadius clamped from {OriginalValue} to {ClampedValue}", value, clamped);
            }
            if (MathF.Abs(_blurRadius - clamped) <= 0.0001f)
            {
                Log.Debug("[Effects] DropShadowEffect.BlurRadius early return - value unchanged");
                return;
            }

            _blurRadius = clamped;
            WritePostscript();
            Log.Debug("[Effects] DropShadowEffect.BlurRadius set to {BlurRadius}", _blurRadius);
        }
    }

    public float Opacity
    {
        get => _opacity;
        set
        {
            WritePreamble();
            Log.Debug("[Effects] DropShadowEffect.Opacity setter entered with value={Value}", value);
            var clamped = Math.Clamp(value, 0f, 1f);
            if (clamped != value)
            {
                Log.Warning("[Effects] DropShadowEffect.Opacity clamped from {OriginalValue} to {ClampedValue}", value, clamped);
            }
            if (MathF.Abs(_opacity - clamped) <= 0.0001f)
            {
                Log.Debug("[Effects] DropShadowEffect.Opacity early return - value unchanged");
                return;
            }

            _opacity = clamped;
            WritePostscript();
            Log.Debug("[Effects] DropShadowEffect.Opacity set to {Opacity}", _opacity);
        }
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[Effects] DropShadowEffect.CreateInstanceCore entry");
        var result = new DropShadowEffect();
        Log.Information("[Effects] DropShadowEffect.CreateInstanceCore returning new DropShadowEffect instance");
        return result;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[Effects] DropShadowEffect.CloneCore entry with source={SourceType}", source.GetType().Name);
        var typedSource = (DropShadowEffect)source;
        _color = typedSource._color;
        _shadowDepth = typedSource._shadowDepth;
        _blurRadius = typedSource._blurRadius;
        _opacity = typedSource._opacity;
        Log.Debug("[Effects] DropShadowEffect.CloneCore completed - color={Color}, shadowDepth={ShadowDepth}, blurRadius={BlurRadius}, opacity={Opacity}",
            _color, _shadowDepth, _blurRadius, _opacity);
    }

    internal override void Render(UIElement element, SpriteBatch spriteBatch, float elementOpacity)
    {
        Log.Debug("[Effects] DropShadowEffect.Render entry - element={ElementType}, elementOpacity={ElementOpacity}", element.GetType().Name, elementOpacity);
        var slot = element.LayoutSlot;
        if (slot.Width <= 0f || slot.Height <= 0f)
        {
            Log.Debug("[Effects] DropShadowEffect.Render early return - slot has zero dimensions (width={Width}, height={Height})", slot.Width, slot.Height);
            return;
        }

        var effectiveOpacity = Opacity * elementOpacity;
        if (effectiveOpacity <= 0f || Color.A == 0)
        {
            Log.Debug("[Effects] DropShadowEffect.Render early return - effectiveOpacity={EffectiveOpacity}, colorA={ColorA}", effectiveOpacity, Color.A);
            return;
        }

        var shadowRect = new LayoutRect(slot.X, slot.Y + ShadowDepth, slot.Width, slot.Height);
        var blur = BlurRadius;
        if (blur <= 0.001f)
        {
            Log.Debug("[Effects] DropShadowEffect.Render drawing solid shadow - blur={Blur}", blur);
            UiDrawing.DrawFilledRect(spriteBatch, shadowRect, Color, effectiveOpacity);
            return;
        }

        var blurSize = Math.Clamp((int)MathF.Ceiling(MathF.Min(blur, 32f)), 1, 32);
        Log.Debug("[Effects] DropShadowEffect.Render drawing blurred shadow - blur={Blur}, blurSize={BlurSize}", blur, blurSize);
        var transformedShadowRect = UiDrawing.TransformRectBounds(spriteBatch, shadowRect);
        var transformedExpandedRect = UiDrawing.TransformRectBounds(
            spriteBatch,
            new LayoutRect(
                shadowRect.X - blurSize,
                shadowRect.Y - blurSize,
                shadowRect.Width + (blurSize * 2f),
                shadowRect.Height + (blurSize * 2f)));
        var rasterLayout = RasterizeShadowLayout(transformedShadowRect, transformedExpandedRect);
        DrawBlurSlices(spriteBatch, blurSize, rasterLayout, Color, effectiveOpacity);
        UiDrawing.DrawFilledRectPixels(spriteBatch, rasterLayout.Center, Color, effectiveOpacity);
    }

    internal override LayoutRect GetRenderBounds(UIElement element)
    {
        Log.Debug("[Effects] DropShadowEffect.GetRenderBounds entry - element={ElementType}", element.GetType().Name);
        var slot = element.LayoutSlot;
        if (slot.Width <= 0f || slot.Height <= 0f)
        {
            Log.Debug("[Effects] DropShadowEffect.GetRenderBounds returning slot (zero dimensions) - width={Width}, height={Height}", slot.Width, slot.Height);
            return slot;
        }

        var effectiveOpacity = Opacity * element.Opacity;
        if (effectiveOpacity <= 0f || Color.A == 0)
        {
            Log.Debug("[Effects] DropShadowEffect.GetRenderBounds returning slot (transparent) - effectiveOpacity={EffectiveOpacity}, colorA={ColorA}", effectiveOpacity, Color.A);
            return slot;
        }

        var shadowRect = new LayoutRect(slot.X, slot.Y + ShadowDepth, slot.Width, slot.Height);
        var blur = BlurRadius;
        if (blur <= 0.001f)
        {
            var result = Union(slot, shadowRect);
            Log.Debug("[Effects] DropShadowEffect.GetRenderBounds returning union (solid shadow) - blur={Blur}", blur);
            return result;
        }

        var expandedShadow = new LayoutRect(
            shadowRect.X - blur,
            shadowRect.Y - blur,
            shadowRect.Width + (blur * 2f),
            shadowRect.Height + (blur * 2f));
        var result2 = Union(slot, expandedShadow);
        Log.Debug("[Effects] DropShadowEffect.GetRenderBounds returning union (blurred shadow) - blur={Blur}", blur);
        return result2;
    }

    private static void DrawBlurSlices(
        SpriteBatch spriteBatch,
        int blurSize,
        ShadowRasterLayout rasterLayout,
        Color color,
        float opacity)
    {
        Log.Debug("[Effects] DrawBlurSlices entry - blurSize={BlurSize}, opacity={Opacity}", blurSize, opacity);
        var graphicsDevice = spriteBatch.GraphicsDevice;
        UiDrawing.DrawTexturePixels(spriteBatch, GetShadowTexture(graphicsDevice, blurSize, ShadowTextureKind.TopEdge), rasterLayout.Top, color: color, opacity: opacity);
        UiDrawing.DrawTexturePixels(spriteBatch, GetShadowTexture(graphicsDevice, blurSize, ShadowTextureKind.BottomEdge), rasterLayout.Bottom, color: color, opacity: opacity);
        UiDrawing.DrawTexturePixels(spriteBatch, GetShadowTexture(graphicsDevice, blurSize, ShadowTextureKind.LeftEdge), rasterLayout.Left, color: color, opacity: opacity);
        UiDrawing.DrawTexturePixels(spriteBatch, GetShadowTexture(graphicsDevice, blurSize, ShadowTextureKind.RightEdge), rasterLayout.Right, color: color, opacity: opacity);
        UiDrawing.DrawTexturePixels(spriteBatch, GetShadowTexture(graphicsDevice, blurSize, ShadowTextureKind.TopLeftCorner), rasterLayout.TopLeft, color: color, opacity: opacity);
        UiDrawing.DrawTexturePixels(spriteBatch, GetShadowTexture(graphicsDevice, blurSize, ShadowTextureKind.TopRightCorner), rasterLayout.TopRight, color: color, opacity: opacity);
        UiDrawing.DrawTexturePixels(spriteBatch, GetShadowTexture(graphicsDevice, blurSize, ShadowTextureKind.BottomLeftCorner), rasterLayout.BottomLeft, color: color, opacity: opacity);
        UiDrawing.DrawTexturePixels(spriteBatch, GetShadowTexture(graphicsDevice, blurSize, ShadowTextureKind.BottomRightCorner), rasterLayout.BottomRight, color: color, opacity: opacity);
        Log.Debug("[Effects] DrawBlurSlices completed - drew 8 shadow slices");
    }

    private static ShadowRasterLayout RasterizeShadowLayout(LayoutRect transformedShadowRect, LayoutRect transformedExpandedRect)
    {
        Log.Debug("[Effects] RasterizeShadowLayout entry - shadowRect={ShadowRect}, expandedRect={ExpandedRect}",
            transformedShadowRect, transformedExpandedRect);
        var outerLeft = (int)MathF.Floor(transformedExpandedRect.X);
        var outerTop = (int)MathF.Floor(transformedExpandedRect.Y);
        var outerRight = (int)MathF.Ceiling(transformedExpandedRect.X + transformedExpandedRect.Width);
        var outerBottom = (int)MathF.Ceiling(transformedExpandedRect.Y + transformedExpandedRect.Height);

        var innerLeft = Math.Clamp((int)MathF.Round(transformedShadowRect.X), outerLeft, outerRight);
        var innerTop = Math.Clamp((int)MathF.Round(transformedShadowRect.Y), outerTop, outerBottom);
        var innerRight = Math.Clamp((int)MathF.Round(transformedShadowRect.X + transformedShadowRect.Width), innerLeft, outerRight);
        var innerBottom = Math.Clamp((int)MathF.Round(transformedShadowRect.Y + transformedShadowRect.Height), innerTop, outerBottom);

        var result = new ShadowRasterLayout(
            new Rectangle(innerLeft, innerTop, Math.Max(0, innerRight - innerLeft), Math.Max(0, innerBottom - innerTop)),
            new Rectangle(innerLeft, outerTop, Math.Max(0, innerRight - innerLeft), Math.Max(0, innerTop - outerTop)),
            new Rectangle(innerLeft, innerBottom, Math.Max(0, innerRight - innerLeft), Math.Max(0, outerBottom - innerBottom)),
            new Rectangle(outerLeft, innerTop, Math.Max(0, innerLeft - outerLeft), Math.Max(0, innerBottom - innerTop)),
            new Rectangle(innerRight, innerTop, Math.Max(0, outerRight - innerRight), Math.Max(0, innerBottom - innerTop)),
            new Rectangle(outerLeft, outerTop, Math.Max(0, innerLeft - outerLeft), Math.Max(0, innerTop - outerTop)),
            new Rectangle(innerRight, outerTop, Math.Max(0, outerRight - innerRight), Math.Max(0, innerTop - outerTop)),
            new Rectangle(outerLeft, innerBottom, Math.Max(0, innerLeft - outerLeft), Math.Max(0, outerBottom - innerBottom)),
            new Rectangle(innerRight, innerBottom, Math.Max(0, outerRight - innerRight), Math.Max(0, outerBottom - innerBottom)));
        Log.Debug("[Effects] RasterizeShadowLayout returning layout with center={Center}", result.Center);
        return result;
    }

    private static Texture2D GetShadowTexture(GraphicsDevice graphicsDevice, int blurSize, ShadowTextureKind kind)
    {
        Log.Debug("[Effects] GetShadowTexture entry - blurSize={BlurSize}, kind={Kind}", blurSize, kind);
        var key = new ShadowTextureCacheKey(graphicsDevice, blurSize, kind);
        if (ShadowTextures.TryGetValue(key, out var cached))
        {
            Log.Debug("[Effects] GetShadowTexture cache hit for key={Key}", key);
            return cached;
        }
        Log.Debug("[Effects] GetShadowTexture cache miss - creating new texture");

        Texture2D texture;
        switch (kind)
        {
            case ShadowTextureKind.TopEdge:
                texture = CreateVerticalGradientTexture(graphicsDevice, blurSize, nearOpaqueAtEnd: true);
                Log.Debug("[Effects] GetShadowTexture created TopEdge texture");
                break;
            case ShadowTextureKind.BottomEdge:
                texture = CreateVerticalGradientTexture(graphicsDevice, blurSize, nearOpaqueAtEnd: false);
                Log.Debug("[Effects] GetShadowTexture created BottomEdge texture");
                break;
            case ShadowTextureKind.LeftEdge:
                texture = CreateHorizontalGradientTexture(graphicsDevice, blurSize, nearOpaqueAtEnd: true);
                Log.Debug("[Effects] GetShadowTexture created LeftEdge texture");
                break;
            case ShadowTextureKind.RightEdge:
                texture = CreateHorizontalGradientTexture(graphicsDevice, blurSize, nearOpaqueAtEnd: false);
                Log.Debug("[Effects] GetShadowTexture created RightEdge texture");
                break;
            case ShadowTextureKind.TopLeftCorner:
                texture = CreateCornerGradientTexture(graphicsDevice, blurSize, nearRectXAtEnd: true, nearRectYAtEnd: true);
                Log.Debug("[Effects] GetShadowTexture created TopLeftCorner texture");
                break;
            case ShadowTextureKind.TopRightCorner:
                texture = CreateCornerGradientTexture(graphicsDevice, blurSize, nearRectXAtEnd: false, nearRectYAtEnd: true);
                Log.Debug("[Effects] GetShadowTexture created TopRightCorner texture");
                break;
            case ShadowTextureKind.BottomLeftCorner:
                texture = CreateCornerGradientTexture(graphicsDevice, blurSize, nearRectXAtEnd: true, nearRectYAtEnd: false);
                Log.Debug("[Effects] GetShadowTexture created BottomLeftCorner texture");
                break;
            case ShadowTextureKind.BottomRightCorner:
                texture = CreateCornerGradientTexture(graphicsDevice, blurSize, nearRectXAtEnd: false, nearRectYAtEnd: false);
                Log.Debug("[Effects] GetShadowTexture created BottomRightCorner texture");
                break;
            default:
                Log.Error("[Effects] GetShadowTexture unsupported kind={Kind}", kind);
                throw new ArgumentOutOfRangeException(nameof(kind), kind, null);
        }
        ShadowTextures[key] = texture;
        Log.Information("[Effects] GetShadowTexture cached new texture for key={Key}, cache size={CacheSize}", key, ShadowTextures.Count);
        return texture;
    }

    private static Texture2D CreateVerticalGradientTexture(GraphicsDevice graphicsDevice, int blurSize, bool nearOpaqueAtEnd)
    {
        Log.Debug("[Effects] CreateVerticalGradientTexture entry - blurSize={BlurSize}, nearOpaqueAtEnd={NearOpaqueAtEnd}", blurSize, nearOpaqueAtEnd);
        var texture = new Texture2D(graphicsDevice, 1, blurSize);
        var pixels = new Color[blurSize];
        for (var y = 0; y < blurSize; y++)
        {
            var alpha = ComputeEdgeShadowAlpha(y, blurSize, nearOpaqueAtEnd);
            pixels[y] = Color.White * alpha;
        }

        texture.SetData(pixels);
        Log.Debug("[Effects] CreateVerticalGradientTexture completed - created {Width}x{Height} texture", 1, blurSize);
        return texture;
    }

    private static Texture2D CreateHorizontalGradientTexture(GraphicsDevice graphicsDevice, int blurSize, bool nearOpaqueAtEnd)
    {
        Log.Debug("[Effects] CreateHorizontalGradientTexture entry - blurSize={BlurSize}, nearOpaqueAtEnd={NearOpaqueAtEnd}", blurSize, nearOpaqueAtEnd);
        var texture = new Texture2D(graphicsDevice, blurSize, 1);
        var pixels = new Color[blurSize];
        for (var x = 0; x < blurSize; x++)
        {
            var alpha = ComputeEdgeShadowAlpha(x, blurSize, nearOpaqueAtEnd);
            pixels[x] = Color.White * alpha;
        }

        texture.SetData(pixels);
        Log.Debug("[Effects] CreateHorizontalGradientTexture completed - created {Width}x{Height} texture", blurSize, 1);
        return texture;
    }

    private static Texture2D CreateCornerGradientTexture(
        GraphicsDevice graphicsDevice,
        int blurSize,
        bool nearRectXAtEnd,
        bool nearRectYAtEnd)
    {
        Log.Debug("[Effects] CreateCornerGradientTexture entry - blurSize={BlurSize}, nearRectXAtEnd={NearRectXAtEnd}, nearRectYAtEnd={NearRectYAtEnd}",
            blurSize, nearRectXAtEnd, nearRectYAtEnd);
        var texture = new Texture2D(graphicsDevice, blurSize, blurSize);
        var pixels = new Color[blurSize * blurSize];
        for (var y = 0; y < blurSize; y++)
        {
            for (var x = 0; x < blurSize; x++)
            {
                var alpha = ComputeCornerShadowAlpha(x, y, blurSize, nearRectXAtEnd, nearRectYAtEnd);
                pixels[(y * blurSize) + x] = Color.White * alpha;
            }
        }

        texture.SetData(pixels);
        Log.Debug("[Effects] CreateCornerGradientTexture completed - created {Width}x{Height} texture", blurSize, blurSize);
        return texture;
    }

    private static float ComputeEdgeShadowAlpha(int index, int blurSize, bool nearOpaqueAtEnd)
    {
        if (blurSize <= 1)
        {
            return 1f;
        }

        var maxIndex = blurSize - 1;
        var alpha = nearOpaqueAtEnd
            ? index / (float)maxIndex
            : (maxIndex - index) / (float)maxIndex;
        return Math.Clamp(alpha, 0f, 1f);
    }

    private static float ComputeCornerShadowAlpha(
        int x,
        int y,
        int blurSize,
        bool nearRectXAtEnd,
        bool nearRectYAtEnd)
    {
        var alphaX = ComputeEdgeShadowAlpha(x, blurSize, nearRectXAtEnd);
        var alphaY = ComputeEdgeShadowAlpha(y, blurSize, nearRectYAtEnd);
        return MathF.Min(alphaX, alphaY);
    }

    private readonly record struct ShadowTextureCacheKey(GraphicsDevice GraphicsDevice, int BlurSize, ShadowTextureKind Kind);

    private readonly record struct ShadowRasterLayout(
        Rectangle Center,
        Rectangle Top,
        Rectangle Bottom,
        Rectangle Left,
        Rectangle Right,
        Rectangle TopLeft,
        Rectangle TopRight,
        Rectangle BottomLeft,
        Rectangle BottomRight);

    private static LayoutRect Union(LayoutRect left, LayoutRect right)
    {
        var x = MathF.Min(left.X, right.X);
        var y = MathF.Min(left.Y, right.Y);
        var rightEdge = MathF.Max(left.X + left.Width, right.X + right.Width);
        var bottomEdge = MathF.Max(left.Y + left.Height, right.Y + right.Height);
        return new LayoutRect(x, y, MathF.Max(0f, rightEdge - x), MathF.Max(0f, bottomEdge - y));
    }

    private enum ShadowTextureKind
    {
        TopEdge,
        BottomEdge,
        LeftEdge,
        RightEdge,
        TopLeftCorner,
        TopRightCorner,
        BottomLeftCorner,
        BottomRightCorner
    }
}
