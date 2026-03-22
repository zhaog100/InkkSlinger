using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class TextBlock : FrameworkElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TextBlock>();

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(TextBlock),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(TextBlock),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TextWrappingProperty =
        DependencyProperty.Register(
            nameof(TextWrapping),
            typeof(TextWrapping),
            typeof(TextBlock),
            new FrameworkPropertyMetadata(
                TextWrapping.NoWrap,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    private bool _hasLayoutCache;
    private bool _hasIntrinsicNoWrapMeasureCache;
    private int _layoutCacheTextVersion = -1;
    private int _intrinsicNoWrapMeasureTextVersion = -1;
    private float _layoutCacheWidth = float.NaN;
    private UiTypography? _layoutCacheTypography;
    private UiTypography? _intrinsicNoWrapMeasureTypography;
    private TextWrapping _layoutCacheWrapping = TextWrapping.NoWrap;
    private TextLayout.TextLayoutResult _layoutCacheResult = TextLayout.TextLayoutResult.Empty;
    private Vector2 _intrinsicNoWrapMeasureSize = Vector2.Zero;
    private int _textVersion;
    private int _layoutCacheHitCount;
    private int _layoutCacheMissCount;
    private int _renderSampleCount;
    private long _renderTotalTicks;
    private long _renderMaxTicks;
    private long _renderLastTicks;
    private float _layoutCacheFontSize = float.NaN;
    private float _intrinsicNoWrapMeasureFontSize = float.NaN;

    public string Text
    {
        get => GetValue<string>(TextProperty) ?? string.Empty;
        set
        {
            Log.Debug("[TextBlock] Text property setter called with value length={ValueLength}", value?.Length ?? 0);
            SetValue(TextProperty, value);
        }
    }

    public Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set
        {
            Log.Debug("[TextBlock] Foreground property setter called with value={Value}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public TextWrapping TextWrapping
    {
        get => GetValue<TextWrapping>(TextWrappingProperty);
        set
        {
            Log.Debug("[TextBlock] TextWrapping property setter called with value={Value}", value);
            SetValue(TextWrappingProperty, value);
        }
    }

    public TextBlockPerformanceSnapshot GetPerformanceSnapshot()
    {
        Log.Debug("[TextBlock] GetPerformanceSnapshot called");
        var snapshot = new TextBlockPerformanceSnapshot(
            _layoutCacheHitCount,
            _layoutCacheMissCount,
            _renderSampleCount,
            TicksToMilliseconds(_renderLastTicks),
            AverageTicksToMilliseconds(_renderTotalTicks, _renderSampleCount),
            TicksToMilliseconds(_renderMaxTicks));
        Log.Information("[TextBlock] GetPerformanceSnapshot returned LayoutCacheHits={LayoutCacheHitCount}, LayoutCacheMisses={LayoutCacheMissCount}, RenderSamples={RenderSampleCount}",
            snapshot.LayoutCacheHitCount, snapshot.LayoutCacheMissCount, snapshot.RenderSampleCount);
        return snapshot;
    }

    public void ResetPerformanceSnapshot()
    {
        Log.Information("[TextBlock] ResetPerformanceSnapshot called - resetting all performance counters");
        _layoutCacheHitCount = 0;
        _layoutCacheMissCount = 0;
        _renderSampleCount = 0;
        _renderTotalTicks = 0L;
        _renderMaxTicks = 0L;
        _renderLastTicks = 0L;
    }

    internal void PrimeLayoutCacheForTests(float width)
    {
        Log.Debug("[TextBlock] PrimeLayoutCacheForTests called with width={Width}", width);
        var result = ResolveLayout(width);
        Log.Debug("[TextBlock] PrimeLayoutCacheForTests completed with result size={Size}", result.Size);
    }

    internal bool HasAvailableIndependentDesiredSizeForUniformGrid()
    {
        var result = TextWrapping == TextWrapping.NoWrap;
        Log.Debug("[TextBlock] HasAvailableIndependentDesiredSizeForUniformGrid returning {Result} (TextWrapping={TextWrapping})",
            result, TextWrapping);
        return result;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[TextBlock] MeasureOverride entered with availableSize={AvailableSize}", availableSize);

        if (string.IsNullOrEmpty(Text))
        {
            Log.Debug("[TextBlock] MeasureOverride early return - Text is null or empty");
            return Vector2.Zero;
        }

        var effectiveAvailableWidth = ResolveMeasureTextLayoutWidth(availableSize.X);
        Log.Debug("[TextBlock] MeasureOverride effectiveAvailableWidth={EffectiveAvailableWidth}", effectiveAvailableWidth);

        if (CanUseIntrinsicMeasure(effectiveAvailableWidth))
        {
            Log.Debug("[TextBlock] MeasureOverride using intrinsic measure for width={EffectiveAvailableWidth}", effectiveAvailableWidth);
            var result = ResolveIntrinsicNoWrapTextSize();
            Log.Information("[TextBlock] MeasureOverride completed with intrinsic size={Size}", result);
            return result;
        }

        var availableWidth = TextWrapping == TextWrapping.NoWrap
            ? float.PositiveInfinity
            : effectiveAvailableWidth;

        Log.Debug("[TextBlock] MeasureOverride using full layout with availableWidth={AvailableWidth}, TextWrapping={TextWrapping}", availableWidth, TextWrapping);
        var layoutResult = ResolveLayout(availableWidth);
        Log.Information("[TextBlock] MeasureOverride completed with layout size={Size}", layoutResult.Size);
        return layoutResult.Size;
    }

    protected override bool CanReuseMeasureForAvailableSizeChange(Vector2 previousAvailableSize, Vector2 nextAvailableSize)
    {
        Log.Debug("[TextBlock] CanReuseMeasureForAvailableSizeChange entered with previous={PreviousAvailableSize}, next={NextAvailableSize}",
            previousAvailableSize, nextAvailableSize);

        if (string.IsNullOrEmpty(Text))
        {
            Log.Debug("[TextBlock] CanReuseMeasureForAvailableSizeChange returning true - Text is null or empty");
            return true;
        }

        if (TextWrapping == TextWrapping.NoWrap)
        {
            Log.Debug("[TextBlock] CanReuseMeasureForAvailableSizeChange returning true - TextWrapping=NoWrap");
            return true;
        }

        if (Text.IndexOfAny(['\r', '\n']) >= 0)
        {
            Log.Debug("[TextBlock] CanReuseMeasureForAvailableSizeChange returning false - Text contains line breaks");
            return false;
        }

        var intrinsicSize = ResolveIntrinsicNoWrapTextSize();
        var result = previousAvailableSize.X >= intrinsicSize.X && nextAvailableSize.X >= intrinsicSize.X;
        Log.Debug("[TextBlock] CanReuseMeasureForAvailableSizeChange returning {Result} (intrinsicSize={IntrinsicSize}, previousOk={PreviousOk}, nextOk={NextOk})",
            result, intrinsicSize, previousAvailableSize.X >= intrinsicSize.X, nextAvailableSize.X >= intrinsicSize.X);
        return result;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[TextBlock] OnRender entered");

        base.OnRender(spriteBatch);

        if (string.IsNullOrEmpty(Text))
        {
            Log.Debug("[TextBlock] OnRender early return - Text is null or empty");
            return;
        }

        var renderStart = Stopwatch.GetTimestamp();
        var renderWidth = TextWrapping == TextWrapping.NoWrap
            ? float.PositiveInfinity
            : RenderSize.X;
        Log.Debug("[TextBlock] OnRender renderWidth={RenderWidth}, TextWrapping={TextWrapping}", renderWidth, TextWrapping);

        var layout = ResolveLayout(renderWidth);
        var lineSpacing = UiTextRenderer.GetLineHeight(this, FontSize);
        var currentClip = spriteBatch.GraphicsDevice.ScissorRectangle;
        Log.Debug("[TextBlock] OnRender layout has {LineCount} lines, lineSpacing={LineSpacing}, clip={Clip}",
            layout.Lines.Count, lineSpacing, currentClip);

        var renderedLineCount = 0;
        var skippedLineCount = 0;
        for (var i = 0; i < layout.Lines.Count; i++)
        {
            var line = layout.Lines[i];
            if (line.Length == 0)
            {
                Log.Debug("[TextBlock] OnRender skipping empty line at index {Index}", i);
                skippedLineCount++;
                continue;
            }

            var position = new Vector2(LayoutSlot.X, LayoutSlot.Y + (i * lineSpacing));
            var lineWidth = i < layout.LineWidths.Count
                ? layout.LineWidths[i]
                : UiTextRenderer.MeasureWidth(this, line, FontSize);
            var transformedBounds = UiDrawing.TransformRectBounds(
                spriteBatch,
                new LayoutRect(position.X, position.Y, lineWidth, lineSpacing));

            if (transformedBounds.Y + transformedBounds.Height < currentClip.Y)
            {
                Log.Debug("[TextBlock] OnRender skipping line {Index} - above clip region", i);
                skippedLineCount++;
                continue;
            }

            if (transformedBounds.Y > currentClip.Bottom)
            {
                Log.Debug("[TextBlock] OnRender breaking at line {Index} - below clip region", i);
                skippedLineCount++;
                break;
            }

            UiTextRenderer.DrawString(spriteBatch, this, line, position, Foreground * Opacity, FontSize);
            renderedLineCount++;
        }

        var renderTicks = Stopwatch.GetTimestamp() - renderStart;
        _renderSampleCount++;
        _renderTotalTicks += renderTicks;
        _renderMaxTicks = System.Math.Max(_renderMaxTicks, renderTicks);
        _renderLastTicks = renderTicks;

        Log.Information("[TextBlock] OnRender completed - rendered {RenderedLineCount} lines, skipped {SkippedLineCount}, renderTicks={RenderTicks}ms",
            renderedLineCount, skippedLineCount, TicksToMilliseconds(renderTicks));
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[TextBlock] OnDependencyPropertyChanged entered for property={Property}", args.Property?.Name ?? "unknown");

        base.OnDependencyPropertyChanged(args);

        if (ReferenceEquals(args.Property, TextProperty))
        {
            _textVersion++;
            Log.Information("[TextBlock] TextProperty changed - incrementing textVersion to {TextVersion}, invalidating caches", _textVersion);
            InvalidateLayoutCache();
            InvalidateIntrinsicNoWrapMeasureCache();
            return;
        }

        if (ReferenceEquals(args.Property, TextWrappingProperty) ||
            ReferenceEquals(args.Property, FontSizeProperty) ||
            ReferenceEquals(args.Property, FontFamilyProperty) ||
            ReferenceEquals(args.Property, FontWeightProperty) ||
            ReferenceEquals(args.Property, FontStyleProperty))
        {
            Log.Information("[TextBlock] Layout-affecting property changed: {Property}, invalidating caches", args.Property?.Name ?? "unknown");
            InvalidateLayoutCache();
            InvalidateIntrinsicNoWrapMeasureCache();
        }
    }

    private bool CanUseIntrinsicNoWrapTextMeasure()
    {
        var result = TextWrapping == TextWrapping.NoWrap &&
               !string.IsNullOrEmpty(Text) &&
               Text.IndexOfAny(['\r', '\n']) < 0;
        Log.Debug("[TextBlock] CanUseIntrinsicNoWrapTextMeasure returning {Result} (TextWrapping={TextWrapping}, HasText={HasText}, HasNoLineBreaks={HasNoLineBreaks})",
            result, TextWrapping, !string.IsNullOrEmpty(Text), Text.IndexOfAny(['\r', '\n']) < 0);
        return result;
    }

    private bool CanUseIntrinsicMeasure(float availableWidth)
    {
        Log.Debug("[TextBlock] CanUseIntrinsicMeasure entered with availableWidth={AvailableWidth}", availableWidth);

        if (!CanUseIntrinsicNoWrapTextMeasure())
        {
            if (TextWrapping == TextWrapping.NoWrap ||
                string.IsNullOrEmpty(Text) ||
                Text.IndexOfAny(['\r', '\n']) >= 0)
            {
                Log.Debug("[TextBlock] CanUseIntrinsicMeasure returning false - intrinsic measure conditions not met (TextWrapping={TextWrapping}, HasText={HasText})",
                    TextWrapping, !string.IsNullOrEmpty(Text));
                return false;
            }

            var intrinsicSize = ResolveIntrinsicNoWrapTextSize();
            var result = availableWidth >= intrinsicSize.X;
            Log.Debug("[TextBlock] CanUseIntrinsicMeasure returning {Result} (availableWidth={AvailableWidth} >= intrinsicSize={IntrinsicSize})",
                result, availableWidth, intrinsicSize.X);
            return result;
        }

        Log.Debug("[TextBlock] CanUseIntrinsicMeasure returning true - using intrinsic measure");
        return true;
    }

    private Vector2 ResolveIntrinsicNoWrapTextSize()
    {
        Log.Debug("[TextBlock] ResolveIntrinsicNoWrapTextSize entered");

        var typography = UiTextRenderer.ResolveTypography(this, FontSize);
        if (_hasIntrinsicNoWrapMeasureCache &&
            _intrinsicNoWrapMeasureTextVersion == _textVersion &&
            Nullable.Equals(_intrinsicNoWrapMeasureTypography, typography) &&
            WidthMatches(_intrinsicNoWrapMeasureFontSize, FontSize))
        {
            Log.Debug("[TextBlock] ResolveIntrinsicNoWrapTextSize cache hit - returning cached size={Size}", _intrinsicNoWrapMeasureSize);
            return _intrinsicNoWrapMeasureSize;
        }

        Log.Debug("[TextBlock] ResolveIntrinsicNoWrapTextSize cache miss - computing intrinsic size");
        var size = new Vector2(
            UiTextRenderer.MeasureWidth(typography, Text),
            UiTextRenderer.GetLineHeight(typography));
        _intrinsicNoWrapMeasureTextVersion = _textVersion;
        _intrinsicNoWrapMeasureTypography = typography;
        _intrinsicNoWrapMeasureFontSize = FontSize;
        _intrinsicNoWrapMeasureSize = size;
        _hasIntrinsicNoWrapMeasureCache = true;
        Log.Information("[TextBlock] ResolveIntrinsicNoWrapTextSize computed size={Size}, cached for textVersion={TextVersion}", size, _textVersion);
        return size;
    }

    protected float ResolveMeasureTextLayoutWidth(float availableWidth)
    {
        Log.Debug("[TextBlock] ResolveMeasureTextLayoutWidth entered with availableWidth={AvailableWidth}", availableWidth);

        if (TextWrapping == TextWrapping.NoWrap)
        {
            Log.Debug("[TextBlock] ResolveMeasureTextLayoutWidth returning PositiveInfinity (TextWrapping=NoWrap)");
            return float.PositiveInfinity;
        }

        var resolvedWidth = availableWidth;
        if (!float.IsNaN(Width))
        {
            Log.Debug("[TextBlock] ResolveMeasureTextLayoutWidth using explicit Width={Width} instead of availableWidth={AvailableWidth}", Width, availableWidth);
            resolvedWidth = Width;
        }

        if (float.IsFinite(MaxWidth))
        {
            var previousWidth = resolvedWidth;
            resolvedWidth = MathF.Min(resolvedWidth, MaxWidth);
            if (previousWidth != resolvedWidth)
            {
                Log.Debug("[TextBlock] ResolveMeasureTextLayoutWidth clamping to MaxWidth={MaxWidth}, was={PreviousWidth}", MaxWidth, previousWidth);
            }
        }

        Log.Debug("[TextBlock] ResolveMeasureTextLayoutWidth returning resolvedWidth={ResolvedWidth}", resolvedWidth);
        return resolvedWidth;
    }

    private TextLayout.TextLayoutResult ResolveLayout(float width)
    {
        Log.Debug("[TextBlock] ResolveLayout entered with width={Width}", width);

        var typography = UiTextRenderer.ResolveTypography(this, FontSize);
        var widthMatches = WidthMatches(_layoutCacheWidth, width);
        if (_hasLayoutCache &&
            _layoutCacheTextVersion == _textVersion &&
            Nullable.Equals(_layoutCacheTypography, typography) &&
            WidthMatches(_layoutCacheFontSize, FontSize) &&
            _layoutCacheWrapping == TextWrapping &&
            widthMatches)
        {
            _layoutCacheHitCount++;
            Log.Debug("[TextBlock] ResolveLayout cache hit (#{HitCount}) - returning cached result", _layoutCacheHitCount);
            return _layoutCacheResult;
        }

        _layoutCacheMissCount++;
        Log.Information("[TextBlock] ResolveLayout cache miss (#{MissCount}) - computing layout", _layoutCacheMissCount);
        var result = TextLayout.Layout(Text, typography, FontSize, width, TextWrapping);
        _layoutCacheTextVersion = _textVersion;
        _layoutCacheWidth = width;
        _layoutCacheTypography = typography;
        _layoutCacheFontSize = FontSize;
        _layoutCacheWrapping = TextWrapping;
        _layoutCacheResult = result;
        _hasLayoutCache = true;
        Log.Information("[TextBlock] ResolveLayout computed result with {LineCount} lines, updating cache", result.Lines.Count);
        return result;
    }

    private void InvalidateLayoutCache()
    {
        Log.Debug("[TextBlock] InvalidateLayoutCache called - clearing layout cache");
        _hasLayoutCache = false;
        _layoutCacheTextVersion = -1;
        _layoutCacheWidth = float.NaN;
        _layoutCacheTypography = null;
        _layoutCacheFontSize = float.NaN;
        _layoutCacheResult = TextLayout.TextLayoutResult.Empty;
    }

    private void InvalidateIntrinsicNoWrapMeasureCache()
    {
        Log.Debug("[TextBlock] InvalidateIntrinsicNoWrapMeasureCache called - clearing intrinsic measure cache");
        _hasIntrinsicNoWrapMeasureCache = false;
        _intrinsicNoWrapMeasureTextVersion = -1;
        _intrinsicNoWrapMeasureTypography = null;
        _intrinsicNoWrapMeasureFontSize = float.NaN;
        _intrinsicNoWrapMeasureSize = Vector2.Zero;
    }

    private static bool WidthMatches(float cached, float current)
    {
        if (float.IsNaN(cached) && float.IsNaN(current))
        {
            Log.Debug("[TextBlock] WidthMatches returning true (both NaN)");
            return true;
        }

        if (float.IsInfinity(cached) || float.IsInfinity(current))
        {
            var result = float.IsPositiveInfinity(cached) == float.IsPositiveInfinity(current) &&
                   float.IsNegativeInfinity(cached) == float.IsNegativeInfinity(current);
            Log.Debug("[TextBlock] WidthMatches returning {Result} for infinity comparison (cached={Cached}, current={Current})",
                result, cached, current);
            return result;
        }

        var matches = System.MathF.Abs(cached - current) < 0.01f;
        Log.Debug("[TextBlock] WidthMatches returning {Result} (cached={Cached}, current={Current}, diff={Diff})",
            matches, cached, current, System.MathF.Abs(cached - current));
        return matches;
    }

    private static double TicksToMilliseconds(long ticks)
    {
        var result = (double)ticks * 1000d / Stopwatch.Frequency;
        Log.Debug("[TextBlock] TicksToMilliseconds({Ticks}) = {Milliseconds}ms", ticks, result);
        return result;
    }

    private static double AverageTicksToMilliseconds(long totalTicks, int sampleCount)
    {
        if (sampleCount <= 0)
        {
            Log.Debug("[TextBlock] AverageTicksToMilliseconds returning 0 (sampleCount={SampleCount} <= 0)", sampleCount);
            return 0d;
        }

        var result = ((double)totalTicks * 1000d / Stopwatch.Frequency) / sampleCount;
        Log.Debug("[TextBlock] AverageTicksToMilliseconds(totalTicks={TotalTicks}, samples={SampleCount}) = {Milliseconds}ms",
            totalTicks, sampleCount, result);
        return result;
    }
}

public readonly record struct TextBlockPerformanceSnapshot(
    int LayoutCacheHitCount,
    int LayoutCacheMissCount,
    int RenderSampleCount,
    double LastRenderMilliseconds,
    double AverageRenderMilliseconds,
    double MaxRenderMilliseconds);
