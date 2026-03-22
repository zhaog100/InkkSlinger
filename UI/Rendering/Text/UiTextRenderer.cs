using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class UiTextRenderer
{
    private const int MetricsCacheCapacity = 4096;
    private const int LineHeightCacheCapacity = 256;
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(UiTextRenderer));
    private static readonly object SyncRoot = new();
    private static readonly HashSet<string> PrewarmedGlyphBuckets = new(StringComparer.Ordinal);
    private static readonly Dictionary<GraphicsDevice, UiGlyphAtlas> GrayscaleAtlases = new();
    private static readonly Dictionary<GraphicsDevice, UiGlyphAtlas> LcdAtlases = new();
    private static readonly Dictionary<UiGlyphKey, UiGlyphEntry> GlyphCache = new();
    private static readonly Dictionary<UiTypography, UiResolvedTypeface> TypefaceCache = new();
    private static readonly Dictionary<UiTextMetricsCacheKey, UiTextMetrics> MetricsCache = new();
    private static readonly Queue<UiTextMetricsCacheKey> MetricsCacheOrder = new();
    private static readonly Dictionary<UiLineHeightCacheKey, float> LineHeightCache = new();
    private static readonly Queue<UiLineHeightCacheKey> LineHeightCacheOrder = new();
    private static IUiFontCatalog _fontCatalog = CreateDefaultFontCatalog();
    private static IUiFontRasterizer _rasterizer = CreateDefaultRasterizer();
    private static UiTypography _defaultTypography = new("Segoe UI", 12f, "Normal", "Normal");
    private static long _measureWidthElapsedTicks;
    private static long _getLineHeightElapsedTicks;
    private static long _drawStringElapsedTicks;
    private static int _measureWidthCallCount;
    private static int _getLineHeightCallCount;
    private static int _drawStringCallCount;
    private static int _typefaceCacheHitCount;
    private static int _typefaceCacheMissCount;
    private static int _metricsCacheHitCount;
    private static int _metricsCacheMissCount;
    private static int _lineHeightCacheHitCount;
    private static int _lineHeightCacheMissCount;

    public static void SetDefaultTypography(string family, float size = 12f, string weight = "Normal", string style = "Normal")
    {
        Log.Debug("[UiTextRenderer] SetDefaultTypography called with family={Family}, size={Size}, weight={Weight}, style={Style}", family, size, weight, style);
        _defaultTypography = new UiTypography(
            UiTypography.NormalizeFamily(family),
            MathF.Max(1f, size),
            UiTypography.NormalizeWeight(weight),
            UiTypography.NormalizeStyle(style));
        Log.Information("[UiTextRenderer] Default typography set to family={Family}, size={Size}, weight={Weight}, style={Style}", _defaultTypography.Family, _defaultTypography.Size, _defaultTypography.Weight, _defaultTypography.Style);
    }

    internal static void ConfigureRuntimeServicesForTests(IUiFontCatalog? fontCatalog = null, IUiFontRasterizer? rasterizer = null)
    {
        Log.Debug("[UiTextRenderer] ConfigureRuntimeServicesForTests called with fontCatalog={HasFontCatalog}, rasterizer={HasRasterizer}", fontCatalog != null, rasterizer != null);
        lock (SyncRoot)
        {
            Log.Debug("[UiTextRenderer] Configuring runtime services - clearing caches");
            DisposeAtlasesNoLock();
            GlyphCache.Clear();
            Log.Debug("[UiTextRenderer] GlyphCache cleared, count={Count}", GlyphCache.Count);
            TypefaceCache.Clear();
            Log.Debug("[UiTextRenderer] TypefaceCache cleared, count={Count}", TypefaceCache.Count);
            MetricsCache.Clear();
            MetricsCacheOrder.Clear();
            Log.Debug("[UiTextRenderer] MetricsCache and MetricsCacheOrder cleared");
            LineHeightCache.Clear();
            LineHeightCacheOrder.Clear();
            Log.Debug("[UiTextRenderer] LineHeightCache and LineHeightCacheOrder cleared");
            PrewarmedGlyphBuckets.Clear();
            Log.Debug("[UiTextRenderer] PrewarmedGlyphBuckets cleared, count={Count}", PrewarmedGlyphBuckets.Count);

            var nextCatalog = fontCatalog ?? CreateDefaultFontCatalog();
            var nextRasterizer = rasterizer ?? CreateDefaultRasterizer();
            Log.Debug("[UiTextRenderer] nextCatalog={NextCatalogType}, nextRasterizer={NextRasterizerType}", nextCatalog.GetType().Name, nextRasterizer.GetType().Name);
            if (!ReferenceEquals(_rasterizer, nextRasterizer))
            {
                Log.Debug("[UiTextRenderer] Disposing old rasterizer");
                _rasterizer.Dispose();
            }

            _fontCatalog = nextCatalog;
            _rasterizer = nextRasterizer;
            Log.Information("[UiTextRenderer] Runtime services configured - catalog={CatalogType}, rasterizer={RasterizerType}", _fontCatalog.GetType().Name, _rasterizer.GetType().Name);
        }
    }

    internal static void PrewarmDefaultGlyphs(GraphicsDevice graphicsDevice)
    {
        Log.Debug("[UiTextRenderer] PrewarmDefaultGlyphs called with graphicsDevice={GraphicsDeviceHash}", RuntimeHelpers.GetHashCode(graphicsDevice));
        ArgumentNullException.ThrowIfNull(graphicsDevice);

        var presets = new[]
        {
            _defaultTypography with { Size = 12f, Weight = "Normal", Style = "Normal" },
            _defaultTypography with { Size = 15f, Weight = "SemiBold", Style = "Normal" },
            _defaultTypography with { Size = 16f, Weight = "SemiBold", Style = "Normal" }
        };

        Log.Debug("[UiTextRenderer] Prewarming {PresetCount} typography presets", presets.Length);
        foreach (var typography in presets)
        {
            PrewarmTypographyBucket(graphicsDevice, typography, UiTextAntialiasMode.Grayscale);
        }
        Log.Information("[UiTextRenderer] Prewarmed default glyphs for {PresetCount} typography presets", presets.Length);
    }

    public static UiTypography ResolveTypography(FrameworkElement element)
    {
        Log.Debug("[UiTextRenderer] ResolveTypography(FrameworkElement) called with element={ElementType}", element?.GetType().Name ?? "null");
        ArgumentNullException.ThrowIfNull(element);
        var typography = UiTypography.FromElement(element);
        Log.Debug("[UiTextRenderer] Resolved typography from element: family={Family}, size={Size}, weight={Weight}, style={Style}", typography.Family, typography.Size, typography.Weight, typography.Style);
        if (string.IsNullOrWhiteSpace(element.FontFamily))
        {
            Log.Debug("[UiTextRenderer] Element has no FontFamily specified, using default family={DefaultFamily}", _defaultTypography.Family);
            typography = typography with { Family = _defaultTypography.Family };
        }

        Log.Debug("[UiTextRenderer] ResolveTypography result: family={Family}, size={Size}, weight={Weight}, style={Style}", typography.Family, typography.Size, typography.Weight, typography.Style);
        return typography;
    }

    public static UiTypography ResolveTypography(FrameworkElement element, float fontSize, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] ResolveTypography(FrameworkElement, fontSize, styleOverride) called with element={ElementType}, fontSize={FontSize}, styleOverride={StyleOverride}", element?.GetType().Name ?? "null", fontSize, styleOverride);
        var result = (ResolveTypography(element) with { Size = MathF.Max(1f, fontSize) }).Apply(styleOverride);
        Log.Debug("[UiTextRenderer] ResolveTypography result: family={Family}, size={Size}, weight={Weight}, style={Style}", result.Family, result.Size, result.Weight, result.Style);
        return result;
    }

    public static void DrawString(
        SpriteBatch spriteBatch,
        FrameworkElement element,
        string text,
        Vector2 position,
        Color color,
        bool opaqueBackground = false,
        UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] DrawString(FrameworkElement) called with text length={TextLength}, position={Position}, opaqueBackground={OpaqueBackground}, styleOverride={StyleOverride}", text?.Length ?? 0, position, opaqueBackground, styleOverride);
        DrawString(spriteBatch, ResolveTypography(element), text, position, color, opaqueBackground, styleOverride);
    }

    public static void DrawString(
        SpriteBatch spriteBatch,
        FrameworkElement element,
        string text,
        Vector2 position,
        Color color,
        float fontSize,
        bool opaqueBackground = false,
        UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] DrawString(FrameworkElement, fontSize) called with text length={TextLength}, position={Position}, fontSize={FontSize}, opaqueBackground={OpaqueBackground}, styleOverride={StyleOverride}", text?.Length ?? 0, position, fontSize, opaqueBackground, styleOverride);
        DrawString(spriteBatch, ResolveTypography(element, fontSize, styleOverride), text, position, color, opaqueBackground);
    }

    public static void DrawString(
        SpriteBatch spriteBatch,
        UiTypography typography,
        string text,
        Vector2 position,
        Color color,
        bool opaqueBackground = false,
        UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] DrawString(UiTypography) called with text length={TextLength}, position={Position}, typography={Typography}, opaqueBackground={OpaqueBackground}, styleOverride={StyleOverride}", text?.Length ?? 0, position, typography, opaqueBackground, styleOverride);
        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[UiTextRenderer] DrawString early return - text is null or empty");
            return;
        }

        var start = Stopwatch.GetTimestamp();
        try
        {
            _drawStringCallCount++;
            Log.Debug("[UiTextRenderer] DrawString call count incremented to {CallCount}", _drawStringCallCount);

            var scaleX = MathF.Abs(UiDrawing.GetScaleX(spriteBatch));
            var scaleY = MathF.Abs(UiDrawing.GetScaleY(spriteBatch));
            Log.Debug("[UiTextRenderer] Original scaleX={ScaleX}, scaleY={ScaleY}", scaleX, scaleY);
            if (scaleX <= 0f)
            {
                Log.Debug("[UiTextRenderer] scaleX <= 0, defaulting to 1");
                scaleX = 1f;
            }

            if (scaleY <= 0f)
            {
                Log.Debug("[UiTextRenderer] scaleY <= 0, defaulting to 1");
                scaleY = 1f;
            }

            var transformedPosition = UiDrawing.TransformPoint(spriteBatch, position);
            Log.Debug("[UiTextRenderer] Transformed position: {TransformedPosition}", transformedPosition);
            // LCD/subpixel glyph masks are invalid in this pipeline because text is rendered into
            // an intermediate alpha-blended render target instead of directly onto the final surface.
            // Grayscale masks are the only correct mode until there is a real final-surface compositor.
            _ = opaqueBackground;
            var mode = UiTextAntialiasMode.Grayscale;
            Log.Debug("[UiTextRenderer] Using antialias mode={AntialiasMode}", mode);
            var effectiveTypography = typography.Apply(styleOverride);
            Log.Debug("[UiTextRenderer] Effective typography: family={Family}, size={Size}, weight={Weight}, style={Style}", effectiveTypography.Family, effectiveTypography.Size, effectiveTypography.Weight, effectiveTypography.Style);
            var typeface = ResolveTypefaceCached(effectiveTypography);
            var pixelSize = Math.Max(1, (int)MathF.Round(effectiveTypography.Size * scaleY));
            Log.Debug("[UiTextRenderer] Pixel size={PixelSize}", pixelSize);
            var scaledTypography = effectiveTypography with { Size = effectiveTypography.Size * scaleY };
            var metrics = GetTextMetrics(scaledTypography, text, UiTextStyleOverride.None);
            Log.Debug("[UiTextRenderer] Text metrics: width={Width}, height={Height}, ascent={Ascent}", metrics.Width, metrics.Height, metrics.Ascent);
            var lineHeight = GetLineHeight(scaledTypography);
            Log.Debug("[UiTextRenderer] Line height={LineHeight}", lineHeight);

            var currentX = transformedPosition.X;
            var baselineY = transformedPosition.Y + metrics.Ascent;
            uint previousGlyphIndex = 0;
            var runeCount = 0;
            foreach (var rune in text.EnumerateRunes())
            {
                runeCount++;
                if (rune.Value == '\r')
                {
                    Log.Debug("[UiTextRenderer] DrawString rune {RuneCount}: carriage return, skipping", runeCount);
                    continue;
                }

                if (rune.Value == '\n')
                {
                    Log.Debug("[UiTextRenderer] DrawString rune {RuneCount}: newline, advancing line", runeCount);
                    currentX = transformedPosition.X;
                    baselineY += lineHeight;
                    previousGlyphIndex = 0;
                    continue;
                }

                var glyph = ResolveGlyph(spriteBatch.GraphicsDevice, typeface, pixelSize, rune.Value, mode);
                Log.Debug("[UiTextRenderer] DrawString rune {RuneCount}: codepoint={Codepoint}, glyphIndex={GlyphIndex}, advanceX={AdvanceX}", runeCount, rune.Value, glyph.GlyphIndex, glyph.AdvanceX);
                if (previousGlyphIndex != 0 && glyph.GlyphIndex != 0)
                {
                    var kerning = _rasterizer.GetKerning(typeface, pixelSize, previousGlyphIndex, glyph.GlyphIndex);
                    Log.Debug("[UiTextRenderer] Applying kerning={Kerning} between glyphs {PrevGlyph} and {CurrGlyph}", kerning, previousGlyphIndex, glyph.GlyphIndex);
                    currentX += kerning;
                }

                DrawGlyph(spriteBatch, glyph, currentX, baselineY, color);
                currentX += glyph.AdvanceX;
                previousGlyphIndex = glyph.GlyphIndex;
            }
            Log.Debug("[UiTextRenderer] Drew {RuneCount} runes", runeCount);
        }
        finally
        {
            _drawStringElapsedTicks += Stopwatch.GetTimestamp() - start;
            Log.Debug("[UiTextRenderer] DrawString elapsed ticks={ElapsedTicks}, total elapsed={TotalElapsed}", Stopwatch.GetTimestamp() - start, _drawStringElapsedTicks);
        }
    }

    public static float MeasureWidth(FrameworkElement element, string text, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] MeasureWidth(FrameworkElement) called with text length={TextLength}, styleOverride={StyleOverride}", text?.Length ?? 0, styleOverride);
        var result = MeasureWidth(ResolveTypography(element), text, styleOverride);
        Log.Debug("[UiTextRenderer] MeasureWidth(FrameworkElement) result={Result}", result);
        return result;
    }

    public static float MeasureWidth(FrameworkElement element, string text, float fontSize, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] MeasureWidth(FrameworkElement, fontSize) called with text length={TextLength}, fontSize={FontSize}, styleOverride={StyleOverride}", text?.Length ?? 0, fontSize, styleOverride);
        var result = MeasureWidth(ResolveTypography(element, fontSize), text, styleOverride);
        Log.Debug("[UiTextRenderer] MeasureWidth(FrameworkElement, fontSize) result={Result}", result);
        return result;
    }

    public static float MeasureWidth(UiTypography typography, string text, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] MeasureWidth(UiTypography) called with text length={TextLength}, typography={Typography}, styleOverride={StyleOverride}", text?.Length ?? 0, typography, styleOverride);
        var start = Stopwatch.GetTimestamp();
        _measureWidthCallCount++;
        Log.Debug("[UiTextRenderer] MeasureWidth call count incremented to {CallCount}", _measureWidthCallCount);
        try
        {
            if (string.IsNullOrEmpty(text))
            {
                Log.Debug("[UiTextRenderer] MeasureWidth early return - text is null or empty, returning 0");
                return 0f;
            }

            var effectiveTypography = typography.Apply(styleOverride);
            Log.Debug("[UiTextRenderer] Effective typography: family={Family}, size={Size}", effectiveTypography.Family, effectiveTypography.Size);
            var result = GetTextMetrics(effectiveTypography, text, styleOverride).Width;
            Log.Debug("[UiTextRenderer] MeasureWidth result={Result}", result);
            return result;
        }
        finally
        {
            _measureWidthElapsedTicks += Stopwatch.GetTimestamp() - start;
            Log.Debug("[UiTextRenderer] MeasureWidth elapsed ticks={ElapsedTicks}", Stopwatch.GetTimestamp() - start);
        }
    }

    public static float MeasureWidth(string text, float fontSize)
    {
        Log.Debug("[UiTextRenderer] MeasureWidth(text, fontSize) called with text length={TextLength}, fontSize={FontSize}", text?.Length ?? 0, fontSize);
        var result = MeasureWidth(_defaultTypography with { Size = fontSize }, text);
        Log.Debug("[UiTextRenderer] MeasureWidth(text, fontSize) result={Result}", result);
        return result;
    }

    public static float MeasureHeight(UiTypography typography, string text, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] MeasureHeight(UiTypography) called with text length={TextLength}, typography={Typography}, styleOverride={StyleOverride}", text?.Length ?? 0, typography, styleOverride);
        var effectiveTypography = typography.Apply(styleOverride);
        var result = GetTextMetrics(effectiveTypography, text, styleOverride).Height;
        Log.Debug("[UiTextRenderer] MeasureHeight result={Result}", result);
        return result;
    }

    public static float MeasureHeight(FrameworkElement element, string text, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] MeasureHeight(FrameworkElement) called with text length={TextLength}, styleOverride={StyleOverride}", text?.Length ?? 0, styleOverride);
        var result = MeasureHeight(ResolveTypography(element), text, styleOverride);
        Log.Debug("[UiTextRenderer] MeasureHeight(FrameworkElement) result={Result}", result);
        return result;
    }

    public static float MeasureHeight(FrameworkElement element, string text, float fontSize, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] MeasureHeight(FrameworkElement, fontSize) called with text length={TextLength}, fontSize={FontSize}, styleOverride={StyleOverride}", text?.Length ?? 0, fontSize, styleOverride);
        var result = MeasureHeight(ResolveTypography(element, fontSize), text, styleOverride);
        Log.Debug("[UiTextRenderer] MeasureHeight(FrameworkElement, fontSize) result={Result}", result);
        return result;
    }

    public static float MeasureHeight(string text, float fontSize, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] MeasureHeight(text, fontSize, styleOverride) called with text length={TextLength}, fontSize={FontSize}, styleOverride={StyleOverride}", text?.Length ?? 0, fontSize, styleOverride);
        var result = MeasureHeight(_defaultTypography with { Size = fontSize }, text, styleOverride);
        Log.Debug("[UiTextRenderer] MeasureHeight(text, fontSize, styleOverride) result={Result}", result);
        return result;
    }

    public static float GetLineHeight(FrameworkElement element, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] GetLineHeight(FrameworkElement) called with styleOverride={StyleOverride}", styleOverride);
        var result = GetLineHeight(ResolveTypography(element), styleOverride);
        Log.Debug("[UiTextRenderer] GetLineHeight(FrameworkElement) result={Result}", result);
        return result;
    }

    public static float GetLineHeight(FrameworkElement element, float fontSize, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] GetLineHeight(FrameworkElement, fontSize) called with fontSize={FontSize}, styleOverride={StyleOverride}", fontSize, styleOverride);
        var result = GetLineHeight(ResolveTypography(element, fontSize), styleOverride);
        Log.Debug("[UiTextRenderer] GetLineHeight(FrameworkElement, fontSize) result={Result}", result);
        return result;
    }

    public static float GetLineHeight(UiTypography typography, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] GetLineHeight(UiTypography) called with typography={Typography}, styleOverride={StyleOverride}", typography, styleOverride);
        var start = Stopwatch.GetTimestamp();
        _getLineHeightCallCount++;
        Log.Debug("[UiTextRenderer] GetLineHeight call count incremented to {CallCount}", _getLineHeightCallCount);
        try
        {
            var effectiveTypography = typography.Apply(styleOverride);
            Log.Debug("[UiTextRenderer] Effective typography: family={Family}, size={Size}", effectiveTypography.Family, effectiveTypography.Size);
            var cacheKey = new UiLineHeightCacheKey(effectiveTypography);
            Log.Debug("[UiTextRenderer] LineHeight cache key created for typography");
            lock (SyncRoot)
            {
                if (LineHeightCache.TryGetValue(cacheKey, out var cached))
                {
                    _lineHeightCacheHitCount++;
                    Log.Debug("[UiTextRenderer] LineHeight cache hit, cached={Cached}, hitCount={HitCount}, missCount={MissCount}", cached, _lineHeightCacheHitCount, _lineHeightCacheMissCount);
                    return cached;
                }
            }

            _lineHeightCacheMissCount++;
            Log.Debug("[UiTextRenderer] LineHeight cache miss, missCount={MissCount}", _lineHeightCacheMissCount);
            var lineHeight = GetTextMetrics(effectiveTypography, "Ag", styleOverride).LineHeight;
            Log.Debug("[UiTextRenderer] Measured line height={LineHeight}", lineHeight);
            lock (SyncRoot)
            {
                AddLineHeightCacheEntryNoLock(cacheKey, lineHeight);
            }

            return lineHeight;
        }
        finally
        {
            _getLineHeightElapsedTicks += Stopwatch.GetTimestamp() - start;
            Log.Debug("[UiTextRenderer] GetLineHeight elapsed ticks={ElapsedTicks}", Stopwatch.GetTimestamp() - start);
        }
    }

    internal static UiTextRendererTimingSnapshot GetTimingSnapshotForTests()
    {
        Log.Debug("[UiTextRenderer] GetTimingSnapshotForTests called");
        var snapshot = new UiTextRendererTimingSnapshot(
            _measureWidthElapsedTicks,
            _measureWidthCallCount,
            _getLineHeightElapsedTicks,
            _getLineHeightCallCount,
            _drawStringElapsedTicks,
            _drawStringCallCount,
            _typefaceCacheHitCount,
            _typefaceCacheMissCount,
            _metricsCacheHitCount,
            _metricsCacheMissCount,
            _lineHeightCacheHitCount,
            _lineHeightCacheMissCount);
        Log.Information("[UiTextRenderer] Timing snapshot returned - measureWidth={MeasureWidthTicks}ticks/{MeasureWidthCalls}calls, getLineHeight={GetLineHeightTicks}ticks/{GetLineHeightCalls}calls, drawString={DrawStringTicks}ticks/{DrawStringCalls}calls, typefaceCache={TypefaceCacheHits}hits/{TypefaceCacheMisses}misses, metricsCache={MetricsCacheHits}hits/{MetricsCacheMisses}misses, lineHeightCache={LineHeightCacheHits}hits/{LineHeightCacheMisses}misses",
            snapshot.MeasureWidthElapsedTicks, snapshot.MeasureWidthCallCount,
            snapshot.GetLineHeightElapsedTicks, snapshot.GetLineHeightCallCount,
            snapshot.DrawStringElapsedTicks, snapshot.DrawStringCallCount,
            snapshot.TypefaceCacheHitCount, snapshot.TypefaceCacheMissCount,
            snapshot.MetricsCacheHitCount, snapshot.MetricsCacheMissCount,
            snapshot.LineHeightCacheHitCount, snapshot.LineHeightCacheMissCount);
        return snapshot;
    }

    internal static void ResetTimingForTests()
    {
        Log.Debug("[UiTextRenderer] ResetTimingForTests called");
        _measureWidthElapsedTicks = 0;
        _measureWidthCallCount = 0;
        _getLineHeightElapsedTicks = 0;
        _getLineHeightCallCount = 0;
        _drawStringElapsedTicks = 0;
        _drawStringCallCount = 0;
        _typefaceCacheHitCount = 0;
        _typefaceCacheMissCount = 0;
        _metricsCacheHitCount = 0;
        _metricsCacheMissCount = 0;
        _lineHeightCacheHitCount = 0;
        _lineHeightCacheMissCount = 0;
        Log.Information("[UiTextRenderer] All timing and cache statistics reset");
    }

    internal static float GetBaselineOffsetForTests(UiTypography typography, string text, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] GetBaselineOffsetForTests called with text length={TextLength}, styleOverride={StyleOverride}", text?.Length ?? 0, styleOverride);
        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[UiTextRenderer] GetBaselineOffsetForTests early return - text is null or empty, returning 0");
            return 0f;
        }

        var result = GetTextMetrics(typography.Apply(styleOverride), text, styleOverride).Ascent;
        Log.Debug("[UiTextRenderer] GetBaselineOffsetForTests result={Result}", result);
        return result;
    }

    internal static float GetDrawWidthForTests(UiTypography typography, string text, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] GetDrawWidthForTests called with text length={TextLength}, typography={Typography}, styleOverride={StyleOverride}", text?.Length ?? 0, typography, styleOverride);
        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[UiTextRenderer] GetDrawWidthForTests early return - text is null or empty, returning 0");
            return 0f;
        }

        var effectiveTypography = typography.Apply(styleOverride);
        var typeface = ResolveTypefaceCached(effectiveTypography);
        var penX = 0f;
        var maxWidth = 0f;
        uint previousGlyphIndex = 0;
        var pixelSize = Math.Max(1, (int)MathF.Round(effectiveTypography.Size));
        Log.Debug("[UiTextRenderer] GetDrawWidthForTests: effective typography size={Size}, pixelSize={PixelSize}", effectiveTypography.Size, pixelSize);

        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == '\r')
            {
                Log.Debug("[UiTextRenderer] GetDrawWidthForTests: rune U+{Codepoint:X} (CR), skipping", rune.Value);
                continue;
            }

            if (rune.Value == '\n')
            {
                Log.Debug("[UiTextRenderer] GetDrawWidthForTests: rune U+{Codepoint:X} (LF), maxWidth={MaxWidth}, penX reset", rune.Value, maxWidth);
                maxWidth = MathF.Max(maxWidth, penX);
                penX = 0f;
                previousGlyphIndex = 0;
                continue;
            }

            var glyph = _rasterizer.Rasterize(typeface, pixelSize, rune.Value, UiTextAntialiasMode.Grayscale);
            Log.Debug("[UiTextRenderer] GetDrawWidthForTests: rune U+{Codepoint:X}, glyphIndex={GlyphIndex}, advanceX={AdvanceX}", rune.Value, glyph.GlyphIndex, glyph.AdvanceX);
            if (previousGlyphIndex != 0 && glyph.GlyphIndex != 0)
            {
                var kerning = _rasterizer.GetKerning(typeface, pixelSize, previousGlyphIndex, glyph.GlyphIndex);
                Log.Debug("[UiTextRenderer] GetDrawWidthForTests: applying kerning={Kerning}", kerning);
                penX += kerning;
            }

            penX += glyph.AdvanceX;
            previousGlyphIndex = glyph.GlyphIndex;
        }

        var result = MathF.Max(maxWidth, penX);
        Log.Debug("[UiTextRenderer] GetDrawWidthForTests result={Result}", result);
        return result;
    }

    internal static IReadOnlyList<Vector2> GetGlyphDrawPositionsForTests(UiTypography typography, string text, UiTextStyleOverride styleOverride = UiTextStyleOverride.None)
    {
        Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests called with text length={TextLength}, typography={Typography}, styleOverride={StyleOverride}", text?.Length ?? 0, typography, styleOverride);
        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests early return - text is null or empty, returning empty list");
            return Array.Empty<Vector2>();
        }

        var effectiveTypography = typography.Apply(styleOverride);
        var typeface = ResolveTypefaceCached(effectiveTypography);
        var penX = 0f;
        var baselineY = GetTextMetrics(effectiveTypography, text, UiTextStyleOverride.None).Ascent;
        var lineHeight = GetLineHeight(effectiveTypography);
        uint previousGlyphIndex = 0;
        var pixelSize = Math.Max(1, (int)MathF.Round(effectiveTypography.Size));
        var positions = new List<Vector2>(text.Length);
        Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests: baselineY={BaselineY}, lineHeight={LineHeight}, pixelSize={PixelSize}", baselineY, lineHeight, pixelSize);

        foreach (var rune in text.EnumerateRunes())
        {
            if (rune.Value == '\r')
            {
                Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests: rune U+{Codepoint:X} (CR), skipping", rune.Value);
                continue;
            }

            if (rune.Value == '\n')
            {
                Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests: rune U+{Codepoint:X} (LF), penX reset, baselineY={BaselineY}", rune.Value, baselineY);
                penX = 0f;
                baselineY += lineHeight;
                previousGlyphIndex = 0;
                continue;
            }

            var glyph = _rasterizer.Rasterize(typeface, pixelSize, rune.Value, UiTextAntialiasMode.Grayscale);
            Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests: rune U+{Codepoint:X}, glyphIndex={GlyphIndex}, bearingX={BearingX}, bearingY={BearingY}", rune.Value, glyph.GlyphIndex, glyph.BearingX, glyph.BearingY);
            if (previousGlyphIndex != 0 && glyph.GlyphIndex != 0)
            {
                var kerning = _rasterizer.GetKerning(typeface, pixelSize, previousGlyphIndex, glyph.GlyphIndex);
                Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests: applying kerning={Kerning}", kerning);
                penX += kerning;
            }

            var position = GetGlyphDrawPosition(penX, baselineY, glyph.BearingX, glyph.BearingY);
            Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests: position={Position}", position);
            positions.Add(position);
            penX += glyph.AdvanceX;
            previousGlyphIndex = glyph.GlyphIndex;
        }

        Log.Debug("[UiTextRenderer] GetGlyphDrawPositionsForTests returning {Count} positions", positions.Count);
        return positions;
    }

    private static UiResolvedTypeface ResolveTypefaceCached(UiTypography typography)
    {
        Log.Debug("[UiTextRenderer] ResolveTypefaceCached called with typography={Typography}", typography);
        lock (SyncRoot)
        {
            if (TypefaceCache.TryGetValue(typography, out var cached))
            {
                _typefaceCacheHitCount++;
                Log.Debug("[UiTextRenderer] TypefaceCache hit, typeface={TypefacePath}, hitCount={HitCount}, missCount={MissCount}", cached.FontPath, _typefaceCacheHitCount, _typefaceCacheMissCount);
                return cached;
            }
        }

        _typefaceCacheMissCount++;
        Log.Debug("[UiTextRenderer] TypefaceCache miss, missCount={MissCount}", _typefaceCacheMissCount);
        var resolved = _fontCatalog.Resolve(typography);
        Log.Debug("[UiTextRenderer] Resolved typeface: path={TypefacePath}", resolved.FontPath);
        lock (SyncRoot)
        {
            TypefaceCache[typography] = resolved;
            Log.Debug("[UiTextRenderer] TypefaceCache updated, count={Count}", TypefaceCache.Count);
        }

        return resolved;
    }

    private static UiTextMetrics GetTextMetrics(UiTypography typography, string text, UiTextStyleOverride styleOverride)
    {
        Log.Debug("[UiTextRenderer] GetTextMetrics called with typography={Typography}, text length={TextLength}, styleOverride={StyleOverride}", typography, text?.Length ?? 0, styleOverride);
        var cacheKey = new UiTextMetricsCacheKey(typography, text);
        lock (SyncRoot)
        {
            if (MetricsCache.TryGetValue(cacheKey, out var cached))
            {
                _metricsCacheHitCount++;
                Log.Debug("[UiTextRenderer] MetricsCache hit, hitCount={HitCount}, missCount={MissCount}", _metricsCacheHitCount, _metricsCacheMissCount);
                return cached;
            }
        }

        _metricsCacheMissCount++;
        Log.Debug("[UiTextRenderer] MetricsCache miss, missCount={MissCount}", _metricsCacheMissCount);
        var typeface = ResolveTypefaceCached(typography);
        Log.Debug("[UiTextRenderer] Using typeface: path={TypefacePath}", typeface.FontPath);
        var measured = _rasterizer.Measure(typeface, typography.Size, text, styleOverride);
        Log.Debug("[UiTextRenderer] Measured: width={Width}, height={Height}, ascent={Ascent}, lineHeight={LineHeight}", measured.Width, measured.Height, measured.Ascent, measured.LineHeight);
        lock (SyncRoot)
        {
            AddMetricsCacheEntryNoLock(cacheKey, measured);
        }

        return measured;
    }

    private static void AddMetricsCacheEntryNoLock(UiTextMetricsCacheKey key, UiTextMetrics metrics)
    {
        Log.Debug("[UiTextRenderer] AddMetricsCacheEntryNoLock called with key typography={Typography}, text length={TextLength}", key.Typography, key.Text?.Length ?? 0);
        if (MetricsCache.ContainsKey(key))
        {
            Log.Debug("[UiTextRenderer] MetricsCache already contains key, skipping");
            return;
        }

        if (MetricsCache.Count >= MetricsCacheCapacity)
        {
            var evicted = MetricsCacheOrder.Dequeue();
            MetricsCache.Remove(evicted);
            Log.Warning("[UiTextRenderer] MetricsCache at capacity ({Capacity}), evicted entry with text length={EvictedTextLength}", MetricsCacheCapacity, evicted.Text?.Length ?? 0);
        }

        MetricsCache[key] = metrics;
        MetricsCacheOrder.Enqueue(key);
        Log.Debug("[UiTextRenderer] MetricsCache entry added, count={Count}", MetricsCache.Count);
    }

    private static void AddLineHeightCacheEntryNoLock(UiLineHeightCacheKey key, float lineHeight)
    {
        Log.Debug("[UiTextRenderer] AddLineHeightCacheEntryNoLock called with key typography={Typography}, lineHeight={LineHeight}", key.Typography, lineHeight);
        if (LineHeightCache.ContainsKey(key))
        {
            Log.Debug("[UiTextRenderer] LineHeightCache already contains key, skipping");
            return;
        }

        if (LineHeightCache.Count >= LineHeightCacheCapacity)
        {
            var evicted = LineHeightCacheOrder.Dequeue();
            LineHeightCache.Remove(evicted);
            Log.Warning("[UiTextRenderer] LineHeightCache at capacity ({Capacity}), evicted entry", LineHeightCacheCapacity);
        }

        LineHeightCache[key] = lineHeight;
        LineHeightCacheOrder.Enqueue(key);
        Log.Debug("[UiTextRenderer] LineHeightCache entry added, count={Count}", LineHeightCache.Count);
    }

    private static IUiFontCatalog CreateDefaultFontCatalog()
    {
        Log.Debug("[UiTextRenderer] CreateDefaultFontCatalog called");
        var result = new WindowsInstalledFontCatalog();
        Log.Information("[UiTextRenderer] Created default font catalog: {CatalogType}", result.GetType().Name);
        return result;
    }

    private static IUiFontRasterizer CreateDefaultRasterizer()
    {
        Log.Debug("[UiTextRenderer] CreateDefaultRasterizer called");
        var result = new FreeTypeFontRasterizer();
        Log.Information("[UiTextRenderer] Created default rasterizer: {RasterizerType}", result.GetType().Name);
        return result;
    }

    private static void PrewarmTypographyBucket(GraphicsDevice graphicsDevice, UiTypography typography, UiTextAntialiasMode mode)
    {
        Log.Debug("[UiTextRenderer] PrewarmTypographyBucket called with graphicsDevice={GraphicsDeviceHash}, typography={Typography}, mode={Mode}", RuntimeHelpers.GetHashCode(graphicsDevice), typography, mode);
        var key = $"{RuntimeHelpers.GetHashCode(graphicsDevice)}|{typography.Family}|{typography.Size:0.###}|{typography.Weight}|{typography.Style}|{mode}";
        Log.Debug("[UiTextRenderer] Prewarm bucket key={Key}", key);

        lock (SyncRoot)
        {
            if (!PrewarmedGlyphBuckets.Add(key))
            {
                Log.Debug("[UiTextRenderer] PrewarmTypographyBucket early return - bucket already prewarmed");
                return;
            }
        }

        Log.Debug("[UiTextRenderer] Prewarming bucket for typography");
        var typeface = _fontCatalog.Resolve(typography);
        var pixelSize = Math.Max(1, (int)MathF.Round(typography.Size));
        Log.Debug("[UiTextRenderer] Prewarming {Count} glyphs for pixelSize={PixelSize}", 0x7E - 0x20 + 1, pixelSize);
        for (var codePoint = 0x20; codePoint <= 0x7E; codePoint++)
        {
            _ = ResolveGlyph(graphicsDevice, typeface, pixelSize, codePoint, mode);
        }
        Log.Information("[UiTextRenderer] Prewarmed typography bucket: family={Family}, size={Size}, weight={Weight}, style={Style}, pixelSize={PixelSize}", typography.Family, typography.Size, typography.Weight, typography.Style, pixelSize);
    }

    private static UiGlyphEntry ResolveGlyph(
        GraphicsDevice graphicsDevice,
        UiResolvedTypeface typeface,
        int pixelSize,
        int codePoint,
        UiTextAntialiasMode mode)
    {
        Log.Debug("[UiTextRenderer] ResolveGlyph called with graphicsDevice={GraphicsDeviceHash}, typeface={TypefacePath}, pixelSize={PixelSize}, codePoint=U+{CodePoint:X4}, mode={Mode}", RuntimeHelpers.GetHashCode(graphicsDevice), typeface.FontPath, pixelSize, codePoint, mode);
        var key = new UiGlyphKey(typeface.FontPath, pixelSize, codePoint, mode);
        lock (SyncRoot)
        {
            if (GlyphCache.TryGetValue(key, out var cached))
            {
                Log.Debug("[UiTextRenderer] GlyphCache hit for key: fontPath={FontPath}, pixelSize={PixelSize}, codePoint=U+{CodePoint:X4}, mode={Mode}", typeface.FontPath, pixelSize, codePoint, mode);
                return cached;
            }

            Log.Debug("[UiTextRenderer] GlyphCache miss, rasterizing glyph");
            var rasterized = _rasterizer.Rasterize(typeface, pixelSize, codePoint, mode);
            var atlas = GetAtlas(graphicsDevice, mode);
            Log.Debug("[UiTextRenderer] Atlas for mode={Mode}: {AtlasType}", mode, atlas.GetType().Name);
            var created = atlas.AddGlyph(rasterized);
            GlyphCache[key] = created;
            Log.Debug("[UiTextRenderer] GlyphCache entry added, cache count={Count}", GlyphCache.Count);
            return created;
        }
    }

    private static UiGlyphAtlas GetAtlas(GraphicsDevice graphicsDevice, UiTextAntialiasMode mode)
    {
        Log.Debug("[UiTextRenderer] GetAtlas called with graphicsDevice={GraphicsDeviceHash}, mode={Mode}", RuntimeHelpers.GetHashCode(graphicsDevice), mode);
        var store = mode == UiTextAntialiasMode.Lcd ? LcdAtlases : GrayscaleAtlases;
        Log.Debug("[UiTextRenderer] Atlas store selected: {StoreType}, current count={Count}", store.GetType().Name, store.Count);
        if (store.TryGetValue(graphicsDevice, out var atlas))
        {
            Log.Debug("[UiTextRenderer] Atlas cache hit, returning existing atlas");
            return atlas;
        }

        Log.Debug("[UiTextRenderer] Atlas cache miss, creating new atlas");
        atlas = new UiGlyphAtlas(graphicsDevice);
        store.Add(graphicsDevice, atlas);
        Log.Information("[UiTextRenderer] Created new atlas for graphicsDevice={GraphicsDeviceHash}, mode={Mode}, store count={Count}", RuntimeHelpers.GetHashCode(graphicsDevice), mode, store.Count);
        return atlas;
    }

    private static void DisposeAtlasesNoLock()
    {
        Log.Debug("[UiTextRenderer] DisposeAtlasesNoLock called");
        Log.Debug("[UiTextRenderer] Disposing {Count} grayscale atlases", GrayscaleAtlases.Count);
        foreach (var atlas in GrayscaleAtlases.Values)
        {
            atlas.Dispose();
        }

        Log.Debug("[UiTextRenderer] Disposing {Count} LCD atlases", LcdAtlases.Count);
        foreach (var atlas in LcdAtlases.Values)
        {
            atlas.Dispose();
        }

        GrayscaleAtlases.Clear();
        Log.Debug("[UiTextRenderer] GrayscaleAtlases cleared");
        LcdAtlases.Clear();
        Log.Debug("[UiTextRenderer] LcdAtlases cleared");
    }

    private static Vector2 GetGlyphDrawPosition(float penX, float baselineY, float bearingX, float bearingY)
    {
        var result = new Vector2(penX + bearingX, baselineY - bearingY);
        Log.Debug("[UiTextRenderer] GetGlyphDrawPosition: penX={PenX}, baselineY={BaselineY}, bearingX={BearingX}, bearingY={BearingY} => {Result}", penX, baselineY, bearingX, bearingY, result);
        return result;
    }

    private static void DrawGlyph(SpriteBatch spriteBatch, UiGlyphEntry glyph, float penX, float baselineY, Color color)
    {
        Log.Debug("[UiTextRenderer] DrawGlyph called with penX={PenX}, baselineY={BaselineY}, glyphIndex={GlyphIndex}, sourceRect={SourceRect}", penX, baselineY, glyph.GlyphIndex, glyph.SourceRect);
        if (glyph.SourceRect.Width <= 0 || glyph.SourceRect.Height <= 0)
        {
            Log.Debug("[UiTextRenderer] DrawGlyph early return - invalid source rect width={Width}, height={Height}", glyph.SourceRect.Width, glyph.SourceRect.Height);
            return;
        }

        spriteBatch.Draw(
            glyph.Texture,
            GetGlyphDrawPosition(penX, baselineY, glyph.BearingX, glyph.BearingY),
            glyph.SourceRect,
            color);
        Log.Debug("[UiTextRenderer] Drew glyph texture at position");
    }
}

internal readonly record struct UiTextRendererTimingSnapshot(
    long MeasureWidthElapsedTicks,
    int MeasureWidthCallCount,
    long GetLineHeightElapsedTicks,
    int GetLineHeightCallCount,
    long DrawStringElapsedTicks,
    int DrawStringCallCount,
    int TypefaceCacheHitCount,
    int TypefaceCacheMissCount,
    int MetricsCacheHitCount,
    int MetricsCacheMissCount,
    int LineHeightCacheHitCount,
    int LineHeightCacheMissCount);

internal readonly record struct UiTextMetricsCacheKey(
    UiTypography Typography,
    string Text);

internal readonly record struct UiLineHeightCacheKey(
    UiTypography Typography);
