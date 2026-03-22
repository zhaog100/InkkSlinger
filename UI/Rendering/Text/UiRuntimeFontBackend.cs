using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using FreeTypeSharp;
using InkkSlinger.Logging;
using Microsoft.Win32;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using static FreeTypeSharp.FT;
using static FreeTypeSharp.FT_Kerning_Mode_;
using static FreeTypeSharp.FT_LOAD;
using static FreeTypeSharp.FT_Render_Mode_;

namespace InkkSlinger;

internal interface IUiFontCatalog
{
    UiResolvedTypeface Resolve(UiTypography typography);
}

internal interface IUiFontRasterizer : IDisposable
{
    UiTextMetrics Measure(UiResolvedTypeface typeface, float fontSize, string text, UiTextStyleOverride styleOverride);

    UiGlyphRasterized Rasterize(UiResolvedTypeface typeface, float fontSize, int codePoint, UiTextAntialiasMode antialiasMode);

    float GetKerning(UiResolvedTypeface typeface, float fontSize, uint leftGlyphIndex, uint rightGlyphIndex);
}

internal sealed class WindowsInstalledFontCatalog : IUiFontCatalog
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<WindowsInstalledFontCatalog>();

    private const string WindowsFontsRegistryPath = @"SOFTWARE\Microsoft\Windows NT\CurrentVersion\Fonts";
    private readonly object _syncRoot = new();
    private Dictionary<string, List<UiResolvedTypeface>>? _facesByFamily;

    public UiResolvedTypeface Resolve(UiTypography typography)
    {
        Log.Debug("[WindowsInstalledFontCatalog] Resolve called for family={Family} weight={Weight} style={Style}",
            typography.Family, typography.Weight, typography.Style);

        EnsureLoaded();

        var requestedFamily = UiTypography.NormalizeFamily(typography.Family);
        Log.Debug("[WindowsInstalledFontCatalog] Normalized family={NormalizedFamily}", requestedFamily);

        if (TryResolveFromFamily(requestedFamily, typography.Weight, typography.Style, out var resolved))
        {
            Log.Debug("[WindowsInstalledFontCatalog] Resolve succeeded from family={Family}", requestedFamily);
            return resolved;
        }

        Log.Debug("[WindowsInstalledFontCatalog] Failed to resolve from family={Family}, trying Segoe UI fallback", requestedFamily);

        if (!requestedFamily.Equals("Segoe UI", StringComparison.OrdinalIgnoreCase) &&
            TryResolveFromFamily("Segoe UI", typography.Weight, typography.Style, out resolved))
        {
            Log.Debug("[WindowsInstalledFontCatalog] Resolve succeeded via Segoe UI fallback");
            return resolved;
        }

        if (!requestedFamily.Equals("Segoe UI Symbol", StringComparison.OrdinalIgnoreCase) &&
            TryResolveFromFamily("Segoe UI Symbol", typography.Weight, typography.Style, out resolved))
        {
            Log.Debug("[WindowsInstalledFontCatalog] Resolve succeeded via Segoe UI Symbol fallback");
            return resolved;
        }

        Log.Warning("[WindowsInstalledFontCatalog] All font resolution attempts failed, falling back to first available font");

        if (_facesByFamily is { Count: > 0 })
        {
            var fallback = _facesByFamily.Values.SelectMany(static faces => faces).First();
            Log.Debug("[WindowsInstalledFontCatalog] Using fallback font family={Family}", fallback.Family);
            return fallback;
        }

        Log.Error("[WindowsInstalledFontCatalog] No Windows fonts were discovered");
        throw new InvalidOperationException("No Windows fonts were discovered.");
    }

    private bool TryResolveFromFamily(string family, string weight, string style, out UiResolvedTypeface resolved)
    {
        Log.Debug("[WindowsInstalledFontCatalog] TryResolveFromFamily called family={Family} weight={Weight} style={Style}",
            family, weight, style);

        EnsureLoaded();
        if (_facesByFamily == null ||
            !_facesByFamily.TryGetValue(family, out var faces) ||
            faces.Count == 0)
        {
            Log.Debug("[WindowsInstalledFontCatalog] TryResolveFromFamily failed: no faces found for family={Family}", family);
            resolved = default;
            return false;
        }

        Log.Debug("[WindowsInstalledFontCatalog] Found {FaceCount} faces for family={Family}", faces.Count, family);

        var requestedWeight = ParseWeight(weight);
        var requestedItalic = IsItalic(style);
        resolved = faces
            .OrderBy(face => Math.Abs(face.WeightValue - requestedWeight))
            .ThenBy(face => string.Equals(face.Style, requestedItalic ? "Italic" : "Normal", StringComparison.OrdinalIgnoreCase) ? 0 : 1)
            .ThenBy(face => face.FontPath, StringComparer.OrdinalIgnoreCase)
            .First();

        Log.Debug("[WindowsInstalledFontCatalog] TryResolveFromFamily succeeded resolvedFamily={ResolvedFamily} resolvedWeight={ResolvedWeight} resolvedStyle={ResolvedStyle}",
            resolved.Family, resolved.Weight, resolved.Style);
        return true;
    }

    private void EnsureLoaded()
    {
        Log.Debug("[WindowsInstalledFontCatalog] EnsureLoaded called");

        if (!OperatingSystem.IsWindows())
        {
            Log.Error("[WindowsInstalledFontCatalog] Platform not supported: not running on Windows");
            throw new PlatformNotSupportedException("The Windows installed font catalog is only supported on Windows.");
        }

        if (_facesByFamily != null)
        {
            Log.Debug("[WindowsInstalledFontCatalog] EnsureLoaded skipped: already loaded");
            return;
        }

        lock (_syncRoot)
        {
            if (_facesByFamily != null)
            {
                Log.Debug("[WindowsInstalledFontCatalog] EnsureLoaded skipped: already loaded (double-checked)");
                return;
            }

            Log.Information("[WindowsInstalledFontCatalog] Loading Windows font catalog from registry");

            var catalog = new Dictionary<string, List<UiResolvedTypeface>>(StringComparer.OrdinalIgnoreCase);
            using var fontsKey = Registry.LocalMachine.OpenSubKey(WindowsFontsRegistryPath);
            if (fontsKey == null)
            {
                Log.Error("[WindowsInstalledFontCatalog] Windows fonts registry key not found at path={Path}", WindowsFontsRegistryPath);
                throw new PlatformNotSupportedException("Windows fonts registry key was not found.");
            }

            var fontsDirectory = Environment.GetFolderPath(Environment.SpecialFolder.Fonts);
            Log.Debug("[WindowsInstalledFontCatalog] Fonts directory={FontsDirectory}", fontsDirectory);

            var fontCount = 0;
            var skippedCount = 0;
            foreach (var valueName in fontsKey.GetValueNames())
            {
                if (fontsKey.GetValue(valueName) is not string fileName ||
                    string.IsNullOrWhiteSpace(fileName))
                {
                    Log.Debug("[WindowsInstalledFontCatalog] Skipping registry value={ValueName}: invalid or empty filename", valueName);
                    skippedCount++;
                    continue;
                }

                var fontPath = Path.IsPathRooted(fileName)
                    ? fileName
                    : Path.Combine(fontsDirectory, fileName);

                if (!File.Exists(fontPath))
                {
                    Log.Debug("[WindowsInstalledFontCatalog] Skipping font valueName={ValueName}: file does not exist path={FontPath}", valueName, fontPath);
                    skippedCount++;
                    continue;
                }

                var descriptor = ParseDescriptor(valueName, fontPath);
                Log.Debug("[WindowsInstalledFontCatalog] Parsed font descriptor family={Family} weight={Weight} style={Style} path={FontPath}",
                    descriptor.Family, descriptor.Weight, descriptor.Style, descriptor.FontPath);

                if (!catalog.TryGetValue(descriptor.Family, out var faces))
                {
                    faces = [];
                    catalog.Add(descriptor.Family, faces);
                    Log.Debug("[WindowsInstalledFontCatalog] Added new font family={Family}", descriptor.Family);
                }

                if (faces.Any(existing => string.Equals(existing.FontPath, descriptor.FontPath, StringComparison.OrdinalIgnoreCase)))
                {
                    Log.Debug("[WindowsInstalledFontCatalog] Skipping duplicate font path={FontPath}", descriptor.FontPath);
                    skippedCount++;
                    continue;
                }

                faces.Add(descriptor);
                fontCount++;
            }

            _facesByFamily = catalog;
            Log.Information("[WindowsInstalledFontCatalog] Windows font catalog loaded: {LoadedCount} fonts added, {SkippedCount} skipped, {TotalFamilies} families",
                fontCount, skippedCount, catalog.Count);
        }
    }

    private static UiResolvedTypeface ParseDescriptor(string registryName, string fontPath)
    {
        Log.Debug("[WindowsInstalledFontCatalog] ParseDescriptor called registryName={RegistryName} fontPath={FontPath}", registryName, fontPath);

        var normalizedName = registryName;
        var trueTypeMarker = normalizedName.IndexOf("(", StringComparison.Ordinal);
        if (trueTypeMarker >= 0)
        {
            Log.Debug("[WindowsInstalledFontCatalog] TrueType marker found at index={TrueTypeMarker}, trimming", trueTypeMarker);
            normalizedName = normalizedName[..trueTypeMarker];
        }

        normalizedName = normalizedName.Trim();
        var style = "Normal";
        var weight = "Normal";

        if (normalizedName.Contains("Italic", StringComparison.OrdinalIgnoreCase) ||
            normalizedName.Contains("Oblique", StringComparison.OrdinalIgnoreCase))
        {
            style = "Italic";
            Log.Debug("[WindowsInstalledFontCatalog] Style detected as italic/oblique");
            normalizedName = normalizedName.Replace("Italic", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Replace("Oblique", string.Empty, StringComparison.OrdinalIgnoreCase)
                .Trim();
        }

        foreach (var candidate in WeightTokens)
        {
            if (!normalizedName.Contains(candidate.Key, StringComparison.OrdinalIgnoreCase))
            {
                continue;
            }

            weight = candidate.Key;
            Log.Debug("[WindowsInstalledFontCatalog] Weight token matched candidate={Candidate}", candidate.Key);
            normalizedName = normalizedName.Replace(candidate.Key, string.Empty, StringComparison.OrdinalIgnoreCase).Trim();
            break;
        }

        if (string.IsNullOrWhiteSpace(normalizedName))
        {
            Log.Debug("[WindowsInstalledFontCatalog] Normalized name was empty, defaulting to Segoe UI");
            normalizedName = "Segoe UI";
        }

        weight = UiTypography.NormalizeWeight(weight);
        style = UiTypography.NormalizeStyle(style);

        Log.Debug("[WindowsInstalledFontCatalog] ParseDescriptor result family={Family} weight={Weight} style={Style}",
            normalizedName, weight, style);

        return new UiResolvedTypeface(
            normalizedName,
            weight,
            style,
            fontPath,
            ParseWeight(weight));
    }

    private static bool IsItalic(string style)
    {
        var result = UiTypography.NormalizeStyle(style).Equals("Italic", StringComparison.OrdinalIgnoreCase);
        Log.Debug("[WindowsInstalledFontCatalog] IsItalic style={Style} result={Result}", style, result);
        return result;
    }

    private static int ParseWeight(string weight)
    {
        Log.Debug("[WindowsInstalledFontCatalog] ParseWeight called weight={Weight}", weight);

        var normalized = UiTypography.NormalizeWeight(weight);
        foreach (var candidate in WeightTokens)
        {
            if (normalized.Equals(candidate.Key, StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[WindowsInstalledFontCatalog] ParseWeight matched candidate={Candidate} value={Value}", candidate.Key, candidate.Value);
                return candidate.Value;
            }
        }

        Log.Warning("[WindowsInstalledFontCatalog] ParseWeight no match found, returning default=400");
        return 400;
    }

    private static readonly IReadOnlyList<KeyValuePair<string, int>> WeightTokens =
    [
        new("Black", 900),
        new("ExtraBold", 800),
        new("UltraBold", 800),
        new("Bold", 700),
        new("SemiBold", 600),
        new("DemiBold", 600),
        new("Medium", 500),
        new("Normal", 400),
        new("Regular", 400),
        new("Book", 400),
        new("Light", 300),
        new("Thin", 200)
    ];
}

internal sealed class UiGlyphAtlas : IDisposable
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<UiGlyphAtlas>();

    private const int PageSize = 2048;
    private readonly GraphicsDevice _graphicsDevice;
    private readonly List<UiGlyphAtlasPage> _pages = [];

    public UiGlyphAtlas(GraphicsDevice graphicsDevice)
    {
        Log.Information("[UiGlyphAtlas] Constructor called graphicsDevice={GraphicsDevice}", graphicsDevice != null);
        _graphicsDevice = graphicsDevice ?? throw new ArgumentNullException(nameof(graphicsDevice));
        Log.Debug("[UiGlyphAtlas] Constructor completed");
    }

    public UiGlyphEntry AddGlyph(UiGlyphRasterized rasterized)
    {
        Log.Debug("[UiGlyphAtlas] AddGlyph called glyphIndex={GlyphIndex} width={Width} height={Height}",
            rasterized.GlyphIndex, rasterized.Width, rasterized.Height);

        foreach (var page in _pages)
        {
            if (page.TryAllocate(rasterized.Width, rasterized.Height, out var sourceRect))
            {
                Log.Debug("[UiGlyphAtlas] AddGlyph allocated on existing page sourceRect={SourceRect}", sourceRect);
                page.Texture.SetData(0, sourceRect, rasterized.PixelData, 0, rasterized.PixelData.Length);
                return new UiGlyphEntry(
                    page.Texture,
                    sourceRect,
                    rasterized.GlyphIndex,
                    rasterized.BearingX,
                    rasterized.BearingY,
                    rasterized.AdvanceX,
                    rasterized.AntialiasMode);
            }
        }

        Log.Information("[UiGlyphAtlas] AddGlyph no existing page had room, creating new page");
        var createdPage = new UiGlyphAtlasPage(_graphicsDevice, PageSize, PageSize);
        _pages.Add(createdPage);
        Log.Debug("[UiGlyphAtlas] AddGlyph added new page, total pages={PageCount}", _pages.Count);

        if (!createdPage.TryAllocate(rasterized.Width, rasterized.Height, out var rect))
        {
            Log.Error("[UiGlyphAtlas] AddGlyph failed: could not allocate glyph in fresh page width={Width} height={Height}",
                rasterized.Width, rasterized.Height);
            throw new InvalidOperationException("Failed to allocate glyph in a fresh atlas page.");
        }

        createdPage.Texture.SetData(0, rect, rasterized.PixelData, 0, rasterized.PixelData.Length);
        Log.Debug("[UiGlyphAtlas] AddGlyph completed successfully rect={Rect}", rect);

        return new UiGlyphEntry(
            createdPage.Texture,
            rect,
            rasterized.GlyphIndex,
            rasterized.BearingX,
            rasterized.BearingY,
            rasterized.AdvanceX,
            rasterized.AntialiasMode);
    }

    public void Dispose()
    {
        Log.Information("[UiGlyphAtlas] Dispose called pageCount={PageCount}", _pages.Count);

        for (var i = 0; i < _pages.Count; i++)
        {
            Log.Debug("[UiGlyphAtlas] Disposing page index={Index}", i);
            _pages[i].Dispose();
        }

        _pages.Clear();
        Log.Debug("[UiGlyphAtlas] Dispose completed, all pages cleared");
    }

    private sealed class UiGlyphAtlasPage : IDisposable
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<UiGlyphAtlasPage>();

        private readonly int _width;
        private readonly int _height;
        private int _cursorX = 1;
        private int _cursorY = 1;
        private int _rowHeight;

        public UiGlyphAtlasPage(GraphicsDevice graphicsDevice, int width, int height)
        {
            Log.Debug("[UiGlyphAtlasPage] Constructor called width={Width} height={Height}", width, height);
            _width = width;
            _height = height;
            Texture = new Texture2D(graphicsDevice, width, height, false, SurfaceFormat.Color);
            var clear = new Color[width * height];
            Texture.SetData(clear);
            Log.Debug("[UiGlyphAtlasPage] Constructor completed, texture created");
        }

        public Texture2D Texture { get; }

        public bool TryAllocate(int width, int height, out Rectangle rect)
        {
            Log.Debug("[UiGlyphAtlasPage] TryAllocate called width={Width} height={Height}", width, height);

            width = Math.Max(1, width);
            height = Math.Max(1, height);
            Log.Debug("[UiGlyphAtlasPage] TryAllocate clamped dimensions width={Width} height={Height}", width, height);

            if (_cursorX + width + 1 > _width)
            {
                Log.Debug("[UiGlyphAtlasPage] TryAllocate: row overflow, advancing to next row cursorX={CursorX} + width={Width} + 1 > _width={MaxWidth}",
                    _cursorX, width, _width);
                _cursorX = 1;
                _cursorY += _rowHeight + 1;
                _rowHeight = 0;
            }

            if (_cursorY + height + 1 > _height)
            {
                Log.Debug("[UiGlyphAtlasPage] TryAllocate failed: no room left in atlas cursorY={CursorY} + height={Height} + 1 > _height={MaxHeight}",
                    _cursorY, height, _height);
                rect = Rectangle.Empty;
                return false;
            }

            rect = new Rectangle(_cursorX, _cursorY, width, height);
            _cursorX += width + 1;
            _rowHeight = Math.Max(_rowHeight, height);
            Log.Debug("[UiGlyphAtlasPage] TryAllocate succeeded rect={Rect} nextCursorX={NextCursorX} nextCursorY={NextCursorY} rowHeight={RowHeight}",
                rect, _cursorX, _cursorY, _rowHeight);
            return true;
        }

        public void Dispose()
        {
            Log.Debug("[UiGlyphAtlasPage] Dispose called");
            Texture.Dispose();
            Log.Debug("[UiGlyphAtlasPage] Dispose completed");
        }
    }
}

internal sealed unsafe class FreeTypeFontRasterizer : IUiFontRasterizer
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<FreeTypeFontRasterizer>();

    private static long _measureElapsedTicks;
    private static int _measureCallCount;
    private static long _rasterizeElapsedTicks;
    private static int _rasterizeCallCount;
    private static int _faceCacheHitCount;
    private static int _faceCacheMissCount;
    private static int _faceSizeReuseHitCount;
    private static int _faceSizeChangeCount;
    private static int _glyphAdvanceCacheHitCount;
    private static int _glyphAdvanceCacheMissCount;
    private static int _kerningCacheHitCount;
    private static int _kerningCacheMissCount;
    private static int _verticalMetricsCacheHitCount;
    private static int _verticalMetricsCacheMissCount;
    private readonly object _syncRoot = new();
    private FT_LibraryRec_* _library;
    private readonly Dictionary<string, nint> _facesByPath = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, int> _activeFacePixelSizes = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<UiGlyphAdvanceCacheKey, UiGlyphAdvanceEntry> _glyphAdvanceCache = new();
    private readonly Dictionary<UiKerningCacheKey, float> _kerningCache = new();
    private readonly Dictionary<UiFaceSizeCacheKey, UiFaceVerticalMetrics> _verticalMetricsCache = new();
    private bool _disposed;

    public FreeTypeFontRasterizer()
    {
        Log.Information("[FreeTypeFontRasterizer] Constructor called");

        if (!OperatingSystem.IsWindows())
        {
            Log.Error("[FreeTypeFontRasterizer] Platform not supported: not running on Windows");
            throw new PlatformNotSupportedException("The FreeType text renderer is Windows-only in this wave.");
        }

        FT_LibraryRec_* library = null;
        var error = FT_Init_FreeType(&library);
        if (error != 0)
        {
            Log.Error("[FreeTypeFontRasterizer] FT_Init_FreeType failed with error={Error}", error);
            throw new InvalidOperationException($"FT_Init_FreeType failed with error {error}.");
        }

        _library = library;
        Log.Information("[FreeTypeFontRasterizer] Constructor completed, FreeType library initialized");
    }

    public UiTextMetrics Measure(UiResolvedTypeface typeface, float fontSize, string text, UiTextStyleOverride styleOverride)
    {
        Log.Debug("[FreeTypeFontRasterizer] Measure called typeface={Typeface} fontSize={FontSize} textLength={TextLength} styleOverride={StyleOverride}",
            typeface.Family, fontSize, text.Length, styleOverride);

        var start = Stopwatch.GetTimestamp();
        _measureCallCount++;
        try
        {
            _ = styleOverride;
            lock (_syncRoot)
            {
                Log.Debug("[FreeTypeFontRasterizer] Measure acquiring face for fontPath={FontPath}", typeface.FontPath);
                var face = GetFace(typeface.FontPath);
                var pixelSize = ResolvePixelSize(fontSize);
                Log.Debug("[FreeTypeFontRasterizer] Measure resolved pixelSize={PixelSize}", pixelSize);
                EnsureFaceSize(face, typeface.FontPath, pixelSize);

                float width = 0f;
                var previousGlyphIndex = 0u;
                var runeCount = 0;
                foreach (var rune in text.EnumerateRunes())
                {
                    runeCount++;
                    var glyph = ResolveGlyphAdvance(face, typeface.FontPath, pixelSize, rune.Value, ResolveLoadFlags(UiTextAntialiasMode.Grayscale));
                    if (previousGlyphIndex != 0 && glyph.GlyphIndex != 0)
                    {
                        width += ResolveKerning(face, typeface.FontPath, pixelSize, previousGlyphIndex, glyph.GlyphIndex);
                    }

                    width += glyph.AdvanceX;
                    previousGlyphIndex = glyph.GlyphIndex;
                }

                Log.Debug("[FreeTypeFontRasterizer] Measure completed runeCount={RuneCount} totalWidth={Width}", runeCount, width);

                var verticalMetrics = ResolveVerticalMetrics(face, typeface.FontPath, pixelSize);
                return new UiTextMetrics(
                    width,
                    verticalMetrics.Height,
                    verticalMetrics.LineHeight,
                    verticalMetrics.Ascent,
                    verticalMetrics.Descent);
            }
        }
        finally
        {
            _measureElapsedTicks += Stopwatch.GetTimestamp() - start;
        }
    }

    public UiGlyphRasterized Rasterize(UiResolvedTypeface typeface, float fontSize, int codePoint, UiTextAntialiasMode antialiasMode)
    {
        Log.Debug("[FreeTypeFontRasterizer] Rasterize called typeface={Typeface} fontSize={FontSize} codePoint={CodePoint} antialiasMode={AntialiasMode}",
            typeface.Family, fontSize, codePoint, antialiasMode);

        var start = Stopwatch.GetTimestamp();
        _rasterizeCallCount++;
        try
        {
            lock (_syncRoot)
            {
                var face = GetFace(typeface.FontPath);
                var pixelSize = ResolvePixelSize(fontSize);
                EnsureFaceSize(face, typeface.FontPath, pixelSize);

                var glyphIndex = ResolveGlyphIndex(face, codePoint);
                Log.Debug("[FreeTypeFontRasterizer] Rasterize resolved glyphIndex={GlyphIndex}", glyphIndex);

                var loadFlags = ResolveLoadFlags(antialiasMode);
                var loadError = FT_Load_Glyph(face, glyphIndex, loadFlags);
                if (loadError != 0)
                {
                    Log.Error("[FreeTypeFontRasterizer] FT_Load_Glyph failed error={Error} glyphIndex={GlyphIndex}", loadError, glyphIndex);
                    throw new InvalidOperationException($"FT_Load_Glyph failed with error {loadError}.");
                }

                var renderMode = antialiasMode == UiTextAntialiasMode.Lcd ? FT_RENDER_MODE_LCD : FT_RENDER_MODE_NORMAL;
                Log.Debug("[FreeTypeFontRasterizer] Rasterize rendering with mode={RenderMode}", renderMode);

                var renderError = FT_Render_Glyph(face->glyph, renderMode);
                if (renderError != 0)
                {
                    Log.Error("[FreeTypeFontRasterizer] FT_Render_Glyph failed error={Error}", renderError);
                    throw new InvalidOperationException($"FT_Render_Glyph failed with error {renderError}.");
                }

                var bitmap = face->glyph->bitmap;
                var pixelData = ConvertBitmap(bitmap, antialiasMode);
                Log.Debug("[FreeTypeFontRasterizer] Rasterize completed bitmapWidth={BitmapWidth} bitmapRows={BitmapRows}",
                    bitmap.width, bitmap.rows);

                return new UiGlyphRasterized(
                    pixelData,
                    (int)(antialiasMode == UiTextAntialiasMode.Lcd ? bitmap.width / 3 : bitmap.width),
                    (int)bitmap.rows,
                    glyphIndex,
                    face->glyph->bitmap_left,
                    face->glyph->bitmap_top,
                    face->glyph->advance.x / 64f,
                    antialiasMode);
            }
        }
        finally
        {
            _rasterizeElapsedTicks += Stopwatch.GetTimestamp() - start;
        }
    }

    public void Dispose()
    {
        Log.Information("[FreeTypeFontRasterizer] Dispose called disposed={Disposed}", _disposed);

        if (_disposed)
        {
            Log.Debug("[FreeTypeFontRasterizer] Dispose early return: already disposed");
            return;
        }

        _disposed = true;
        Log.Debug("[FreeTypeFontRasterizer] Dispose clearing faces count={FaceCount}", _facesByPath.Count);

        foreach (var pair in _facesByPath)
        {
            Log.Debug("[FreeTypeFontRasterizer] Dispose calling FT_Done_Face for fontPath={FontPath}", pair.Key);
            FT_Done_Face((FT_FaceRec_*)pair.Value);
        }

        _facesByPath.Clear();
        _activeFacePixelSizes.Clear();
        _glyphAdvanceCache.Clear();
        _kerningCache.Clear();
        _verticalMetricsCache.Clear();

        if (_library != null)
        {
            Log.Debug("[FreeTypeFontRasterizer] Dispose calling FT_Done_FreeType");
            FT_Done_FreeType(_library);
            _library = null;
        }

        Log.Information("[FreeTypeFontRasterizer] Dispose completed");
    }

    public float GetKerning(UiResolvedTypeface typeface, float fontSize, uint leftGlyphIndex, uint rightGlyphIndex)
    {
        Log.Debug("[FreeTypeFontRasterizer] GetKerning called typeface={Typeface} fontSize={FontSize} leftGlyphIndex={LeftGlyphIndex} rightGlyphIndex={RightGlyphIndex}",
            typeface.Family, fontSize, leftGlyphIndex, rightGlyphIndex);

        if (leftGlyphIndex == 0 || rightGlyphIndex == 0)
        {
            Log.Debug("[FreeTypeFontRasterizer] GetKerning early return: zero glyph index left={LeftGlyphIndex} right={RightGlyphIndex}", leftGlyphIndex, rightGlyphIndex);
            return 0f;
        }

        lock (_syncRoot)
        {
            var face = GetFace(typeface.FontPath);
            var pixelSize = ResolvePixelSize(fontSize);
            EnsureFaceSize(face, typeface.FontPath, pixelSize);
            var kerning = ResolveKerning(face, typeface.FontPath, pixelSize, leftGlyphIndex, rightGlyphIndex);
            Log.Debug("[FreeTypeFontRasterizer] GetKerning returning kerning={Kerning}", kerning);
            return kerning;
        }
    }

    private FT_FaceRec_* GetFace(string fontPath)
    {
        Log.Debug("[FreeTypeFontRasterizer] GetFace called fontPath={FontPath}", fontPath);

        lock (_syncRoot)
        {
            if (_facesByPath.TryGetValue(fontPath, out var cached))
            {
                _faceCacheHitCount++;
                Log.Debug("[FreeTypeFontRasterizer] GetFace cache hit count={HitCount} missCount={MissCount}", _faceCacheHitCount, _faceCacheMissCount);
                return (FT_FaceRec_*)cached;
            }

            _faceCacheMissCount++;
            Log.Debug("[FreeTypeFontRasterizer] GetFace cache miss, loading new face hitCount={HitCount} missCount={MissCount}", _faceCacheHitCount, _faceCacheMissCount);

            var ansi = Marshal.StringToHGlobalAnsi(fontPath);
            try
            {
                FT_FaceRec_* face;
                var error = FT_New_Face(_library, (byte*)ansi, 0, &face);
                if (error != 0)
                {
                    Log.Error("[FreeTypeFontRasterizer] FT_New_Face failed for fontPath={FontPath} error={Error}", fontPath, error);
                    throw new InvalidOperationException($"FT_New_Face failed for '{fontPath}' with error {error}.");
                }

                _facesByPath.Add(fontPath, (nint)face);
                Log.Information("[FreeTypeFontRasterizer] GetFace loaded new face fontPath={FontPath} totalFaces={FaceCount}", fontPath, _facesByPath.Count);
                return face;
            }
            finally
            {
                Marshal.FreeHGlobal(ansi);
            }
        }
    }

    private void EnsureFaceSize(FT_FaceRec_* face, string fontPath, int pixelSize)
    {
        Log.Debug("[FreeTypeFontRasterizer] EnsureFaceSize called fontPath={FontPath} pixelSize={PixelSize}", fontPath, pixelSize);

        if (_activeFacePixelSizes.TryGetValue(fontPath, out var activePixelSize) &&
            activePixelSize == pixelSize)
        {
            _faceSizeReuseHitCount++;
            Log.Debug("[FreeTypeFontRasterizer] EnsureFaceSize reuse hit reuseCount={ReuseCount} changeCount={ChangeCount}", _faceSizeReuseHitCount, _faceSizeChangeCount);
            return;
        }

        Log.Debug("[FreeTypeFontRasterizer] EnsureFaceSize setting new pixel size pixelSize={PixelSize}", pixelSize);

        var error = FT_Set_Pixel_Sizes(face, 0, (uint)Math.Max(1, pixelSize));
        if (error != 0)
        {
            Log.Error("[FreeTypeFontRasterizer] FT_Set_Pixel_Sizes failed error={Error} pixelSize={PixelSize}", error, pixelSize);
            throw new InvalidOperationException($"FT_Set_Pixel_Sizes failed with error {error}.");
        }

        _faceSizeChangeCount++;
        _activeFacePixelSizes[fontPath] = pixelSize;
        Log.Debug("[FreeTypeFontRasterizer] EnsureFaceSize completed changeCount={ChangeCount}", _faceSizeChangeCount);
    }

    private static int ResolvePixelSize(float fontSize)
    {
        var result = Math.Max(1, (int)MathF.Round(fontSize));
        Log.Debug("[FreeTypeFontRasterizer] ResolvePixelSize fontSize={FontSize} result={Result}", fontSize, result);
        return result;
    }

    private static FT_LOAD ResolveLoadFlags(UiTextAntialiasMode antialiasMode)
    {
        var result = antialiasMode == UiTextAntialiasMode.Lcd
            ? (FT_LOAD)((int)FT_LOAD_DEFAULT | (int)FT_LOAD_TARGET_LCD)
            : (FT_LOAD)((int)FT_LOAD_DEFAULT | (int)FT_LOAD_TARGET_NORMAL);
        Log.Debug("[FreeTypeFontRasterizer] ResolveLoadFlags antialiasMode={AntialiasMode} flags={Flags}", antialiasMode, result);
        return result;
    }

    private static uint ResolveGlyphIndex(FT_FaceRec_* face, int codePoint)
    {
        Log.Debug("[FreeTypeFontRasterizer] ResolveGlyphIndex called codePoint={CodePoint}", codePoint);

        var glyphIndex = FT_Get_Char_Index(face, (uint)codePoint);
        if (glyphIndex == 0)
        {
            Log.Debug("[FreeTypeFontRasterizer] ResolveGlyphIndex glyph not found for codePoint={CodePoint}, falling back to '?'", codePoint);
            glyphIndex = FT_Get_Char_Index(face, (uint)'?');
            Log.Debug("[FreeTypeFontRasterizer] ResolveGlyphIndex fallback glyph index={GlyphIndex}", glyphIndex);
        }

        return glyphIndex;
    }

    private UiGlyphAdvanceEntry ResolveGlyphAdvance(FT_FaceRec_* face, string fontPath, int pixelSize, int codePoint, FT_LOAD loadFlags)
    {
        Log.Debug("[FreeTypeFontRasterizer] ResolveGlyphAdvance called fontPath={FontPath} pixelSize={PixelSize} codePoint={CodePoint}", fontPath, pixelSize, codePoint);

        var key = new UiGlyphAdvanceCacheKey(fontPath, pixelSize, codePoint);
        if (_glyphAdvanceCache.TryGetValue(key, out var cached))
        {
            _glyphAdvanceCacheHitCount++;
            Log.Debug("[FreeTypeFontRasterizer] ResolveGlyphAdvance cache hit hitCount={HitCount} missCount={MissCount}", _glyphAdvanceCacheHitCount, _glyphAdvanceCacheMissCount);
            return cached;
        }

        _glyphAdvanceCacheMissCount++;
        Log.Debug("[FreeTypeFontRasterizer] ResolveGlyphAdvance cache miss hitCount={HitCount} missCount={MissCount}", _glyphAdvanceCacheHitCount, _glyphAdvanceCacheMissCount);

        var glyphIndex = ResolveGlyphIndex(face, codePoint);
        var error = FT_Load_Glyph(face, glyphIndex, loadFlags);
        if (error != 0)
        {
            Log.Error("[FreeTypeFontRasterizer] FT_Load_Glyph failed error={Error} glyphIndex={GlyphIndex}", error, glyphIndex);
            throw new InvalidOperationException($"FT_Load_Glyph failed with error {error}.");
        }

        cached = new UiGlyphAdvanceEntry(glyphIndex, face->glyph->advance.x / 64f);
        _glyphAdvanceCache[key] = cached;
        Log.Debug("[FreeTypeFontRasterizer] ResolveGlyphAdvance cached entry glyphIndex={GlyphIndex} advanceX={AdvanceX}",
            cached.GlyphIndex, cached.AdvanceX);
        return cached;
    }

    private float ResolveKerning(FT_FaceRec_* face, string fontPath, int pixelSize, uint leftGlyphIndex, uint rightGlyphIndex)
    {
        Log.Debug("[FreeTypeFontRasterizer] ResolveKerning called fontPath={FontPath} pixelSize={PixelSize} left={Left} right={Right}",
            fontPath, pixelSize, leftGlyphIndex, rightGlyphIndex);

        var key = new UiKerningCacheKey(fontPath, pixelSize, leftGlyphIndex, rightGlyphIndex);
        if (_kerningCache.TryGetValue(key, out var cached))
        {
            _kerningCacheHitCount++;
            Log.Debug("[FreeTypeFontRasterizer] ResolveKerning cache hit hitCount={HitCount} missCount={MissCount}", _kerningCacheHitCount, _kerningCacheMissCount);
            return cached;
        }

        _kerningCacheMissCount++;
        Log.Debug("[FreeTypeFontRasterizer] ResolveKerning cache miss hitCount={HitCount} missCount={MissCount}", _kerningCacheHitCount, _kerningCacheMissCount);

        FT_Vector_ kerning;
        FT_Get_Kerning(face, leftGlyphIndex, rightGlyphIndex, FT_KERNING_DEFAULT, &kerning);
        cached = kerning.x / 64f;
        _kerningCache[key] = cached;
        Log.Debug("[FreeTypeFontRasterizer] ResolveKerning cached kerning={Kerning}", cached);
        return cached;
    }

    private UiFaceVerticalMetrics ResolveVerticalMetrics(FT_FaceRec_* face, string fontPath, int pixelSize)
    {
        Log.Debug("[FreeTypeFontRasterizer] ResolveVerticalMetrics called fontPath={FontPath} pixelSize={PixelSize}", fontPath, pixelSize);

        var key = new UiFaceSizeCacheKey(fontPath, pixelSize);
        if (_verticalMetricsCache.TryGetValue(key, out var cached))
        {
            _verticalMetricsCacheHitCount++;
            Log.Debug("[FreeTypeFontRasterizer] ResolveVerticalMetrics cache hit hitCount={HitCount} missCount={MissCount}", _verticalMetricsCacheHitCount, _verticalMetricsCacheMissCount);
            return cached;
        }

        _verticalMetricsCacheMissCount++;
        Log.Debug("[FreeTypeFontRasterizer] ResolveVerticalMetrics cache miss hitCount={HitCount} missCount={MissCount}", _verticalMetricsCacheHitCount, _verticalMetricsCacheMissCount);

        var lineHeight = face->size->metrics.height / 64f;
        var ascent = face->size->metrics.ascender / 64f;
        var descent = Math.Abs(face->size->metrics.descender / 64f);
        cached = new UiFaceVerticalMetrics(ascent + descent, lineHeight, ascent, descent);
        _verticalMetricsCache[key] = cached;

        Log.Debug("[FreeTypeFontRasterizer] ResolveVerticalMetrics lineHeight={LineHeight} ascent={Ascent} descent={Descent}", lineHeight, ascent, descent);

        return cached;
    }

    internal static UiRuntimeFontBackendTimingSnapshot GetTimingSnapshotForTests()
    {
        Log.Debug("[FreeTypeFontRasterizer] GetTimingSnapshotForTests called");
        var snapshot = new UiRuntimeFontBackendTimingSnapshot(
            _measureElapsedTicks,
            _measureCallCount,
            _rasterizeElapsedTicks,
            _rasterizeCallCount,
            _faceCacheHitCount,
            _faceCacheMissCount,
            _faceSizeReuseHitCount,
            _faceSizeChangeCount,
            _glyphAdvanceCacheHitCount,
            _glyphAdvanceCacheMissCount,
            _kerningCacheHitCount,
            _kerningCacheMissCount,
            _verticalMetricsCacheHitCount,
            _verticalMetricsCacheMissCount);
        Log.Debug("[FreeTypeFontRasterizer] GetTimingSnapshotForTests returning snapshot", snapshot);
        return snapshot;
    }

    internal static void ResetTimingForTests()
    {
        Log.Information("[FreeTypeFontRasterizer] ResetTimingForTests called");
        _measureElapsedTicks = 0;
        _measureCallCount = 0;
        _rasterizeElapsedTicks = 0;
        _rasterizeCallCount = 0;
        _faceCacheHitCount = 0;
        _faceCacheMissCount = 0;
        _faceSizeReuseHitCount = 0;
        _faceSizeChangeCount = 0;
        _glyphAdvanceCacheHitCount = 0;
        _glyphAdvanceCacheMissCount = 0;
        _kerningCacheHitCount = 0;
        _kerningCacheMissCount = 0;
        _verticalMetricsCacheHitCount = 0;
        _verticalMetricsCacheMissCount = 0;
        Log.Information("[FreeTypeFontRasterizer] ResetTimingForTests completed");
    }

    private static Color[] ConvertBitmap(FT_Bitmap_ bitmap, UiTextAntialiasMode antialiasMode)
    {
        Log.Debug("[FreeTypeFontRasterizer] ConvertBitmap called rows={Rows} width={Width} pitch={Pitch} antialiasMode={AntialiasMode}",
            bitmap.rows, bitmap.width, bitmap.pitch, antialiasMode);

        var source = bitmap.buffer;
        if (source == null || bitmap.rows <= 0 || bitmap.width <= 0)
        {
            Log.Warning("[FreeTypeFontRasterizer] ConvertBitmap returning transparent: source is null or dimensions invalid");
            return [Color.Transparent];
        }

        if (antialiasMode == UiTextAntialiasMode.Lcd)
        {
            Log.Debug("[FreeTypeFontRasterizer] ConvertBitmap LCD mode");
            var width = bitmap.width / 3;
            var pixels = new Color[Math.Max(1, width * bitmap.rows)];
            for (var y = 0; y < bitmap.rows; y++)
            {
                for (var x = 0; x < width; x++)
                {
                    var index = (y * bitmap.pitch) + (x * 3);
                    var r = source[index];
                    var g = source[index + 1];
                    var b = source[index + 2];
                    pixels[(y * width) + x] = CreatePremultipliedLcdCoverageColor(r, g, b);
                }
            }

            Log.Debug("[FreeTypeFontRasterizer] ConvertBitmap LCD completed pixelCount={PixelCount}", pixels.Length);
            return pixels;
        }

        {
            Log.Debug("[FreeTypeFontRasterizer] ConvertBitmap Grayscale mode");
            var pixels = new Color[Math.Max(1, bitmap.width * bitmap.rows)];
            for (var y = 0; y < bitmap.rows; y++)
            {
                for (var x = 0; x < bitmap.width; x++)
                {
                    var coverage = source[(y * bitmap.pitch) + x];
                    pixels[(y * bitmap.width) + x] = CreatePremultipliedCoverageColor(coverage);
                }
            }

            Log.Debug("[FreeTypeFontRasterizer] ConvertBitmap Grayscale completed pixelCount={PixelCount}", pixels.Length);
            return pixels;
        }
    }

    internal static Color CreatePremultipliedCoverageColor(byte coverage)
    {
        return new Color(coverage, coverage, coverage, coverage);
    }

    internal static Color CreatePremultipliedLcdCoverageColor(byte redCoverage, byte greenCoverage, byte blueCoverage)
    {
        var alpha = Math.Max(redCoverage, Math.Max(greenCoverage, blueCoverage));
        if (alpha == 0)
        {
            return Color.Transparent;
        }

        return new Color(
            PremultiplyChannel(redCoverage, alpha),
            PremultiplyChannel(greenCoverage, alpha),
            PremultiplyChannel(blueCoverage, alpha),
            alpha);
    }

    private static byte PremultiplyChannel(byte channel, byte alpha)
    {
        return (byte)((channel * alpha + 127) / 255);
    }
}

internal readonly record struct UiGlyphAdvanceCacheKey(
    string FontPath,
    int PixelSize,
    int CodePoint);

internal readonly record struct UiKerningCacheKey(
    string FontPath,
    int PixelSize,
    uint LeftGlyphIndex,
    uint RightGlyphIndex);

internal readonly record struct UiFaceSizeCacheKey(
    string FontPath,
    int PixelSize);

internal readonly record struct UiGlyphAdvanceEntry(
    uint GlyphIndex,
    float AdvanceX);

internal readonly record struct UiFaceVerticalMetrics(
    float Height,
    float LineHeight,
    float Ascent,
    float Descent);

internal readonly record struct UiRuntimeFontBackendTimingSnapshot(
    long MeasureElapsedTicks,
    int MeasureCallCount,
    long RasterizeElapsedTicks,
    int RasterizeCallCount,
    int FaceCacheHitCount,
    int FaceCacheMissCount,
    int FaceSizeReuseHitCount,
    int FaceSizeChangeCount,
    int GlyphAdvanceCacheHitCount,
    int GlyphAdvanceCacheMissCount,
    int KerningCacheHitCount,
    int KerningCacheMissCount,
    int VerticalMetricsCacheHitCount,
    int VerticalMetricsCacheMissCount);
