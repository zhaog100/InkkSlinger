using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using System.Text;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class TextLayout
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(TextLayout));

    private const int CacheCapacity = 512;
    private static readonly Dictionary<TextLayoutCacheKey, TextLayoutResult> Cache = new();
    private static readonly Queue<TextLayoutCacheKey> CacheOrder = new();
    private static int _layoutRequestCount;
    private static int _cacheHitCount;
    private static int _cacheMissCount;
    private static int _buildCount;
    private static int _noWrapBuildCount;
    private static int _wrappedBuildCount;
    private static int _totalMeasuredTextLength;
    private static int _totalProducedLineCount;
    private static long _layoutElapsedTicks;
    private static long _buildElapsedTicks;

    public static TextLayoutMetricsSnapshot GetMetricsSnapshot()
    {
        Log.Debug("[TextLayout] GetMetricsSnapshot called");
        var result = new TextLayoutMetricsSnapshot(
            _layoutRequestCount,
            _cacheHitCount,
            _cacheMissCount,
            _buildCount,
            _noWrapBuildCount,
            _wrappedBuildCount,
            _totalMeasuredTextLength,
            _totalProducedLineCount,
            Cache.Count,
            _layoutElapsedTicks,
            _buildElapsedTicks);
        Log.Debug("[TextLayout] GetMetricsSnapshot returning snapshot with LayoutRequests={LayoutRequestCount}, CacheHits={CacheHitCount}, CacheMisses={CacheMissCount}, BuildCount={BuildCount}, CacheEntries={CacheEntryCount}",
            result.LayoutRequestCount, result.CacheHitCount, result.CacheMissCount, result.BuildCount, result.CacheEntryCount);
        return result;
    }

    public static void ResetMetricsForTests()
    {
        Log.Information("[TextLayout] ResetMetricsForTests called, resetting all metrics and clearing cache");
        _layoutRequestCount = 0;
        _cacheHitCount = 0;
        _cacheMissCount = 0;
        _buildCount = 0;
        _noWrapBuildCount = 0;
        _wrappedBuildCount = 0;
        _totalMeasuredTextLength = 0;
        _totalProducedLineCount = 0;
        _layoutElapsedTicks = 0;
        _buildElapsedTicks = 0;
        Cache.Clear();
        CacheOrder.Clear();
        Log.Information("[TextLayout] ResetMetricsForTests completed, cache cleared");
    }

    internal static TextLayoutResult Layout(string? text, UiTypography typography, float availableWidth, TextWrapping wrapping)
    {
        Log.Debug("[TextLayout] Layout overload#1 called with text={TextLength}, availableWidth={AvailableWidth}, wrapping={Wrapping}",
            text?.Length ?? 0, availableWidth, wrapping);
        var result = Layout(text, typography, typography.Size, availableWidth, wrapping);
        Log.Debug("[TextLayout] Layout overload#1 returning result with {LineCount} lines, size={Size}",
            result.Lines.Count, result.Size);
        return result;
    }

    internal static TextLayoutResult Layout(string? text, UiTypography typography, float fontSize, float availableWidth, TextWrapping wrapping)
    {
        Log.Debug("[TextLayout] Layout overload#2 called with text={TextLength}, fontSize={FontSize}, availableWidth={AvailableWidth}, wrapping={Wrapping}",
            text?.Length ?? 0, fontSize, availableWidth, wrapping);
        var start = Stopwatch.GetTimestamp();
        try
        {
            _layoutRequestCount++;
            Log.Debug("[TextLayout] Layout _layoutRequestCount incremented to {LayoutRequestCount}", _layoutRequestCount);

            if (string.IsNullOrEmpty(text))
            {
                Log.Debug("[TextLayout] Layout early return: text is null or empty, returning TextLayoutResult.Empty");
                return TextLayoutResult.Empty;
            }

            _totalMeasuredTextLength += text.Length;
            Log.Debug("[TextLayout] Layout _totalMeasuredTextLength updated to {TotalMeasuredTextLength}", _totalMeasuredTextLength);

            var key = TextLayoutCacheKey.Create(text, typography, fontSize, availableWidth, wrapping);
            if (Cache.TryGetValue(key, out var cached))
            {
                _cacheHitCount++;
                Log.Debug("[TextLayout] Layout cache hit, _cacheHitCount incremented to {CacheHitCount}", _cacheHitCount);
                return cached;
            }

            _cacheMissCount++;
            Log.Debug("[TextLayout] Layout cache miss, _cacheMissCount incremented to {CacheMissCount}", _cacheMissCount);

            var result = BuildLayout(text, typography, fontSize, availableWidth, wrapping);
            _totalProducedLineCount += result.Lines.Count;
            Log.Debug("[TextLayout] Layout _totalProducedLineCount updated to {TotalProducedLineCount}", _totalProducedLineCount);

            AddToCache(key, result);
            Log.Debug("[TextLayout] Layout returning result with {LineCount} lines, size={Size}",
                result.Lines.Count, result.Size);
            return result;
        }
        finally
        {
            _layoutElapsedTicks += Stopwatch.GetTimestamp() - start;
            Log.Debug("[TextLayout] Layout _layoutElapsedTicks updated");
        }
    }

    public static TextLayoutResult LayoutForElement(string? text, FrameworkElement element, float availableWidth, TextWrapping wrapping)
    {
        Log.Debug("[TextLayout] LayoutForElement overload#1 called with text={TextLength}, element type={ElementType}, availableWidth={AvailableWidth}, wrapping={Wrapping}",
            text?.Length ?? 0, element?.GetType().Name ?? "null", availableWidth, wrapping);
        var result = Layout(text, UiTextRenderer.ResolveTypography(element), availableWidth, wrapping);
        Log.Debug("[TextLayout] LayoutForElement overload#1 returning result with {LineCount} lines", result.Lines.Count);
        return result;
    }

    internal static TextLayoutResult LayoutForElement(string? text, FrameworkElement element, float fontSize, float availableWidth, TextWrapping wrapping)
    {
        Log.Debug("[TextLayout] LayoutForElement overload#2 called with text={TextLength}, element type={ElementType}, fontSize={FontSize}, availableWidth={AvailableWidth}, wrapping={Wrapping}",
            text?.Length ?? 0, element?.GetType().Name ?? "null", fontSize, availableWidth, wrapping);
        var result = Layout(text, UiTextRenderer.ResolveTypography(element, fontSize), fontSize, availableWidth, wrapping);
        Log.Debug("[TextLayout] LayoutForElement overload#2 returning result with {LineCount} lines", result.Lines.Count);
        return result;
    }

    private static TextLayoutResult BuildLayout(string text, UiTypography typography, float fontSize, float availableWidth, TextWrapping wrapping)
    {
        Log.Debug("[TextLayout] BuildLayout called with text length={TextLength}, fontSize={FontSize}, availableWidth={AvailableWidth}, wrapping={Wrapping}",
            text.Length, fontSize, availableWidth, wrapping);
        var start = Stopwatch.GetTimestamp();
        try
        {
            _buildCount++;
            Log.Debug("[TextLayout] BuildLayout _buildCount incremented to {BuildCount}", _buildCount);

            if (wrapping == TextWrapping.NoWrap ||
                float.IsInfinity(availableWidth) ||
                float.IsNaN(availableWidth) ||
                availableWidth <= 0f)
            {
                _noWrapBuildCount++;
                Log.Information("[TextLayout] BuildLayout choosing NoWrap path: wrapping={Wrapping}, isInfinity={IsInfinity}, isNaN={IsNaN}, availableWidth={AvailableWidth}, _noWrapBuildCount={NoWrapBuildCount}",
                    wrapping, float.IsInfinity(availableWidth), float.IsNaN(availableWidth), availableWidth, _noWrapBuildCount);
                return BuildNoWrapLayout(text, typography, fontSize);
            }

            _wrappedBuildCount++;
            Log.Information("[TextLayout] BuildLayout choosing Wrap path, _wrappedBuildCount={WrappedBuildCount}", _wrappedBuildCount);
            return BuildWrappedLayout(text, typography, fontSize, availableWidth);
        }
        finally
        {
            _buildElapsedTicks += Stopwatch.GetTimestamp() - start;
            Log.Debug("[TextLayout] BuildLayout _buildElapsedTicks updated");
        }
    }

    public readonly record struct TextLayoutMetricsSnapshot(
        int LayoutRequestCount,
        int CacheHitCount,
        int CacheMissCount,
        int BuildCount,
        int NoWrapBuildCount,
        int WrappedBuildCount,
        int TotalMeasuredTextLength,
        int TotalProducedLineCount,
        int CacheEntryCount,
        long LayoutElapsedTicks,
        long BuildElapsedTicks);

    private static TextLayoutResult BuildNoWrapLayout(string text, UiTypography typography, float fontSize)
    {
        Log.Debug("[TextLayout] BuildNoWrapLayout called with text length={TextLength}, fontSize={FontSize}", text.Length, fontSize);
        var lines = new List<string>();
        var widths = new List<float>();
        var index = 0;
        var lineCount = 0;
        while (TryReadLogicalLine(text, ref index, out var start, out var length))
        {
            lineCount++;
            var line = length == 0 ? string.Empty : text.Substring(start, length);
            lines.Add(line);
            widths.Add(line.Length == 0 ? 0f : UiTextRenderer.MeasureWidth(typography with { Size = fontSize }, line));
            Log.Debug("[TextLayout] BuildNoWrapLayout processed logical line {LineCount} with length={LineLength}", lineCount, line.Length);
        }

        var result = BuildResult(lines, widths, typography, fontSize);
        Log.Debug("[TextLayout] BuildNoWrapLayout returning result with {LineCount} lines, size={Size}", result.Lines.Count, result.Size);
        return result;
    }

    private static TextLayoutResult BuildWrappedLayout(string text, UiTypography typography, float fontSize, float availableWidth)
    {
        Log.Debug("[TextLayout] BuildWrappedLayout called with text length={TextLength}, fontSize={FontSize}, availableWidth={AvailableWidth}",
            text.Length, fontSize, availableWidth);
        var lines = new List<string>();
        var widths = new List<float>();
        var index = 0;
        var paragraphCount = 0;
        while (TryReadLogicalLine(text, ref index, out var start, out var length))
        {
            paragraphCount++;
            Log.Debug("[TextLayout] BuildWrappedLayout processing paragraph {ParagraphCount} at start={Start}, length={Length}",
                paragraphCount, start, length);
            LayoutParagraph(text, start, length, typography, fontSize, availableWidth, lines, widths);
        }

        var result = BuildResult(lines, widths, typography, fontSize);
        Log.Debug("[TextLayout] BuildWrappedLayout returning result with {LineCount} lines, size={Size}", result.Lines.Count, result.Size);
        return result;
    }

    private static void LayoutParagraph(
        string text,
        int start,
        int length,
        UiTypography typography,
        float fontSize,
        float availableWidth,
        IList<string> lines,
        IList<float> widths)
    {
        Log.Debug("[TextLayout] LayoutParagraph called with start={Start}, length={Length}, fontSize={FontSize}, availableWidth={AvailableWidth}",
            start, length, fontSize, availableWidth);

        if (length == 0)
        {
            lines.Add(string.Empty);
            widths.Add(0f);
            Log.Debug("[TextLayout] LayoutParagraph early return: length is 0, added empty line");
            return;
        }

        var initialLineCount = lines.Count;
        Log.Debug("[TextLayout] LayoutParagraph initialLineCount={InitialLineCount}", initialLineCount);

        var builder = new StringBuilder(length);
        var lineWidth = 0f;
        var index = start;
        var end = start + length;
        var tokenIndex = 0;

        while (index < end)
        {
            tokenIndex++;
            var tokenStart = index;
            var tokenIsWhitespace = char.IsWhiteSpace(text[index]);
            index++;

            while (index < end && char.IsWhiteSpace(text[index]) == tokenIsWhitespace)
            {
                index++;
            }

            var tokenLength = index - tokenStart;
            if (tokenLength == 0)
            {
                Log.Debug("[TextLayout] LayoutParagraph token {TokenIndex} skipped: tokenLength=0", tokenIndex);
                continue;
            }

            var tokenWidth = MeasureSegment(text, tokenStart, tokenLength, typography, fontSize);
            Log.Debug("[TextLayout] LayoutParagraph token {TokenIndex}: start={TokenStart}, length={TokenLength}, isWhitespace={TokenIsWhitespace}, width={TokenWidth}",
                tokenIndex, tokenStart, tokenLength, tokenIsWhitespace, tokenWidth);

            if ((lineWidth + tokenWidth) <= availableWidth)
            {
                builder.Append(text, tokenStart, tokenLength);
                lineWidth += tokenWidth;
                Log.Debug("[TextLayout] LayoutParagraph token {TokenIndex} appended, new lineWidth={LineWidth}", tokenIndex, lineWidth);
                continue;
            }

            if (builder.Length > 0)
            {
                lines.Add(builder.ToString());
                widths.Add(lineWidth);
                Log.Debug("[TextLayout] LayoutParagraph added line with text length={LineLength}, width={LineWidth}", builder.Length, lineWidth);
                builder.Clear();
                lineWidth = 0f;
                index = tokenStart;
                Log.Debug("[TextLayout] LayoutParagraph reset builder, index reset to {Index}", index);
                continue;
            }

            Log.Debug("[TextLayout] LayoutParagraph token {TokenIndex} exceeds availableWidth, calling BreakLongToken", tokenIndex);
            BreakLongToken(text, tokenStart, tokenLength, typography, fontSize, availableWidth, lines, widths);
        }

        if (builder.Length > 0 || lines.Count == initialLineCount)
        {
            lines.Add(builder.ToString());
            widths.Add(lineWidth);
            Log.Debug("[TextLayout] LayoutParagraph added final line with text length={LineLength}, width={LineWidth}, total lines now={TotalLines}",
                builder.Length, lineWidth, lines.Count);
        }
    }

    private static void BreakLongToken(
        string text,
        int start,
        int length,
        UiTypography typography,
        float fontSize,
        float availableWidth,
        IList<string> lines,
        IList<float> widths)
    {
        Log.Debug("[TextLayout] BreakLongToken called with start={Start}, length={Length}, fontSize={FontSize}, availableWidth={AvailableWidth}",
            start, length, fontSize, availableWidth);

        var remainingStart = start;
        var remainingLength = length;
        var segmentCount = 0;

        while (remainingLength > 0)
        {
            segmentCount++;
            var fitLength = FindLongestFittingSegmentLength(text, remainingStart, remainingLength, typography, fontSize, availableWidth);
            if (fitLength <= 0)
            {
                fitLength = 1;
                Log.Warning("[TextLayout] BreakLongToken segment {SegmentCount}: fitLength was <= 0, clamping to 1", segmentCount);
            }

            var line = text.Substring(remainingStart, fitLength);
            lines.Add(line);
            widths.Add(line.Length == 0 ? 0f : UiTextRenderer.MeasureWidth(typography with { Size = fontSize }, line));
            Log.Debug("[TextLayout] BreakLongToken segment {SegmentCount}: added line with {FitLength} chars", segmentCount, fitLength);

            remainingStart += fitLength;
            remainingLength -= fitLength;
        }

        Log.Debug("[TextLayout] BreakLongToken completed with {SegmentCount} segments", segmentCount);
    }

    private static int FindLongestFittingSegmentLength(
        string text,
        int start,
        int maxLength,
        UiTypography typography,
        float fontSize,
        float availableWidth)
    {
        Log.Debug("[TextLayout] FindLongestFittingSegmentLength called with start={Start}, maxLength={MaxLength}, fontSize={FontSize}, availableWidth={AvailableWidth}",
            start, maxLength, fontSize, availableWidth);

        var low = 1;
        var high = maxLength;
        var best = 0;
        var iterationCount = 0;

        while (low <= high)
        {
            iterationCount++;
            var mid = low + ((high - low) / 2);
            var width = MeasureSegment(text, start, mid, typography, fontSize);

            if (width <= availableWidth)
            {
                best = mid;
                low = mid + 1;
                Log.Debug("[TextLayout] FindLongestFittingSegmentLength iteration {Iteration}: mid={Mid}, width={Width} <= availableWidth, best={Best}",
                    iterationCount, mid, width, best);
            }
            else
            {
                high = mid - 1;
                Log.Debug("[TextLayout] FindLongestFittingSegmentLength iteration {Iteration}: mid={Mid}, width={Width} > availableWidth, high={High}",
                    iterationCount, mid, width, high);
            }
        }

        Log.Debug("[TextLayout] FindLongestFittingSegmentLength returning best={Best} after {Iterations} iterations", best, iterationCount);
        return best;
    }

    private static float MeasureSegment(string text, int start, int length, UiTypography typography, float fontSize)
    {
        if (length <= 0)
        {
            Log.Debug("[TextLayout] MeasureSegment early return: length={Length} <= 0, returning 0f", length);
            return 0f;
        }

        if (start == 0 && length == text.Length)
        {
            var result = UiTextRenderer.MeasureWidth(typography with { Size = fontSize }, text);
            Log.Debug("[TextLayout] MeasureSegment measuring full text, width={Width}", result);
            return result;
        }

        var width = UiTextRenderer.MeasureWidth(typography with { Size = fontSize }, text.Substring(start, length));
        Log.Debug("[TextLayout] MeasureSegment measuring substring start={Start}, length={Length}, width={Width}", start, length, width);
        return width;
    }

    private static bool TryReadLogicalLine(string text, ref int index, out int start, out int length)
    {
        Log.Debug("[TextLayout] TryReadLogicalLine called with index={Index}, text.Length={TextLength}", index, text.Length);

        if (index > text.Length)
        {
            start = 0;
            length = 0;
            Log.Debug("[TextLayout] TryReadLogicalLine returning false: index={Index} > text.Length={TextLength}", index, text.Length);
            return false;
        }

        start = index;
        while (index < text.Length && text[index] != '\r' && text[index] != '\n')
        {
            index++;
        }

        length = index - start;
        Log.Debug("[TextLayout] TryReadLogicalLine: consumed until index={Index}, line length={Length}", index, length);

        if (index >= text.Length)
        {
            index = text.Length + 1;
            Log.Debug("[TextLayout] TryReadLogicalLine returning true: end of text, index advanced to {Index}", index);
            return true;
        }

        if (text[index] == '\r' && index + 1 < text.Length && text[index + 1] == '\n')
        {
            index += 2;
            Log.Debug("[TextLayout] TryReadLogicalLine: CRLF detected, index advanced to {Index}", index);
        }
        else
        {
            index++;
            Log.Debug("[TextLayout] TryReadLogicalLine: CR or LF detected, index advanced to {Index}", index);
        }

        return true;
    }

    private static TextLayoutResult BuildResult(IReadOnlyList<string> lines, IReadOnlyList<float> widths, UiTypography typography, float fontSize)
    {
        Log.Debug("[TextLayout] BuildResult called with {LineCount} lines, fontSize={FontSize}", lines.Count, fontSize);

        if (lines.Count == 0)
        {
            Log.Debug("[TextLayout] BuildResult early return: lines.Count == 0, returning Empty");
            return TextLayoutResult.Empty;
        }

        float maxWidth = 0f;
        for (var i = 0; i < widths.Count; i++)
        {
            if (widths[i] > maxWidth)
            {
                maxWidth = widths[i];
            }
        }

        var size = new Vector2(maxWidth, lines.Count * UiTextRenderer.GetLineHeight(typography with { Size = fontSize }));
        var result = new TextLayoutResult(lines, widths, size);
        Log.Debug("[TextLayout] BuildResult returning result with {LineCount} lines, maxWidth={MaxWidth}, height={Height}, size={Size}",
            lines.Count, maxWidth, size.Y, size);
        return result;
    }

    private static void AddToCache(TextLayoutCacheKey key, TextLayoutResult result)
    {
        Log.Debug("[TextLayout] AddToCache: adding key, current Cache.Count={CacheCount}", Cache.Count);

        Cache[key] = result;
        CacheOrder.Enqueue(key);
        Log.Debug("[TextLayout] AddToCache: after add, Cache.Count={CacheCount}, CacheOrder.Count={CacheOrderCount}",
            Cache.Count, CacheOrder.Count);

        while (CacheOrder.Count > CacheCapacity)
        {
            var expired = CacheOrder.Dequeue();
            Cache.Remove(expired);
            Log.Debug("[TextLayout] AddToCache: evicted expired key, Cache.Count={CacheCount}, CacheOrder.Count={CacheOrderCount}",
                Cache.Count, CacheOrder.Count);
        }

        Log.Debug("[TextLayout] AddToCache completed, final Cache.Count={CacheCount}", Cache.Count);
    }

    public readonly struct TextLayoutResult
    {
        public static readonly TextLayoutResult Empty = new(Array.Empty<string>(), Array.Empty<float>(), Vector2.Zero);

        public TextLayoutResult(IReadOnlyList<string> lines, IReadOnlyList<float> lineWidths, Vector2 size)
        {
            Lines = lines;
            LineWidths = lineWidths;
            Size = size;
        }

        public IReadOnlyList<string> Lines { get; }

        internal IReadOnlyList<float> LineWidths { get; }

        public Vector2 Size { get; }
    }

    private readonly struct TextLayoutCacheKey : IEquatable<TextLayoutCacheKey>
    {
        private TextLayoutCacheKey(string text, UiTypography typography, int fontSizeBucket, int widthBucket, TextWrapping wrapping)
        {
            Text = text;
            Typography = typography;
            FontSizeBucket = fontSizeBucket;
            WidthBucket = widthBucket;
            Wrapping = wrapping;
        }

        private string Text { get; }

        private UiTypography Typography { get; }

        private int FontSizeBucket { get; }

        private int WidthBucket { get; }

        private TextWrapping Wrapping { get; }

        public static TextLayoutCacheKey Create(string text, UiTypography typography, float fontSize, float width, TextWrapping wrapping)
        {
            return new TextLayoutCacheKey(text, typography with { Size = fontSize }, QuantizeValue(fontSize), QuantizeValue(width), wrapping);
        }

        public bool Equals(TextLayoutCacheKey other)
        {
            return FontSizeBucket == other.FontSizeBucket &&
                   WidthBucket == other.WidthBucket &&
                   Wrapping == other.Wrapping &&
                   Typography.Equals(other.Typography) &&
                   string.Equals(Text, other.Text, StringComparison.Ordinal);
        }

        public override bool Equals(object? obj)
        {
            return obj is TextLayoutCacheKey other && Equals(other);
        }

        public override int GetHashCode()
        {
            return HashCode.Combine(
                StringComparer.Ordinal.GetHashCode(Text),
                Typography,
                FontSizeBucket,
                WidthBucket,
                (int)Wrapping);
        }

        private static int QuantizeValue(float value)
        {
            if (float.IsInfinity(value))
            {
                return int.MaxValue;
            }

            if (float.IsNaN(value))
            {
                return int.MinValue;
            }

            return (int)MathF.Round(value * 100f);
        }
    }
}
