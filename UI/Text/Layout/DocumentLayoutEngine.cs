using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly record struct DocumentLayoutStyle(bool IsBold, bool IsItalic, bool IsUnderline, bool IsHyperlink, Color? ForegroundOverride)
{
    public static readonly DocumentLayoutStyle Default = new(false, false, false, false, null);
}

public sealed class DocumentLayoutRun
{
    public required string Text { get; init; }

    public required LayoutRect Bounds { get; init; }

    public required int StartOffset { get; init; }

    public required int Length { get; init; }

    public required DocumentLayoutStyle Style { get; init; }

    public bool IsListMarker { get; init; }

    public bool IsTableContent { get; init; }
}

public sealed class DocumentLayoutLine
{
    public required int Index { get; init; }

    public required int StartOffset { get; init; }

    public required int Length { get; init; }

    public required string Text { get; init; }

    public required float TextStartX { get; init; }

    public required LayoutRect Bounds { get; init; }

    public required IReadOnlyList<DocumentLayoutRun> Runs { get; init; }

    public required float[] PrefixWidths { get; init; }
}

public sealed class DocumentLayoutBlockMetrics
{
    public required string BlockPath { get; init; }

    public required LayoutRect Bounds { get; init; }

    public bool IsListItem { get; init; }

    public bool IsTableCell { get; init; }
}

public sealed class DocumentLayoutHostedElement
{
    public required UIElement Child { get; init; }

    public required LayoutRect Bounds { get; init; }

    public int StartOffset { get; init; }

    public int Length { get; init; }

    public bool IsBlock { get; init; }
}

public sealed class DocumentLayoutResult
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentLayoutResult>();

    private readonly Dictionary<int, Vector2> _caretPositions;

    public DocumentLayoutResult(
        IReadOnlyList<DocumentLayoutLine> lines,
        IReadOnlyList<DocumentLayoutRun> runs,
        IReadOnlyList<DocumentLayoutBlockMetrics> blocks,
        IReadOnlyList<DocumentLayoutHostedElement> hostedElements,
        IReadOnlyList<LayoutRect> tableCellBounds,
        Dictionary<int, Vector2> caretPositions,
        float contentWidth,
        float contentHeight,
        int textLength)
    {
        Lines = lines;
        Runs = runs;
        Blocks = blocks;
        HostedElements = hostedElements;
        TableCellBounds = tableCellBounds;
        _caretPositions = caretPositions;
        ContentWidth = contentWidth;
        ContentHeight = contentHeight;
        TextLength = textLength;
        Log.Debug("[DocumentLayoutResult] Created result with lineCount={LineCount}, runCount={RunCount}, blockCount={BlockCount}, contentWidth={ContentWidth}, contentHeight={ContentHeight}, textLength={TextLength}",
            lines.Count, runs.Count, blocks.Count, contentWidth, contentHeight, textLength);
    }

    public static DocumentLayoutResult Empty { get; } = new(
        Array.Empty<DocumentLayoutLine>(),
        Array.Empty<DocumentLayoutRun>(),
        Array.Empty<DocumentLayoutBlockMetrics>(),
        Array.Empty<DocumentLayoutHostedElement>(),
        Array.Empty<LayoutRect>(),
        new Dictionary<int, Vector2> { [0] = Vector2.Zero },
        0f,
        0f,
        0);

    public IReadOnlyList<DocumentLayoutLine> Lines { get; }

    public IReadOnlyList<DocumentLayoutRun> Runs { get; }

    public IReadOnlyList<DocumentLayoutBlockMetrics> Blocks { get; }

    public IReadOnlyList<DocumentLayoutHostedElement> HostedElements { get; }

    public IReadOnlyList<LayoutRect> TableCellBounds { get; }

    public float ContentWidth { get; }

    public float ContentHeight { get; }

    public int TextLength { get; }

    public bool TryGetCaretPosition(int offset, out Vector2 position)
    {
        Log.Debug("[DocumentLayoutResult] TryGetCaretPosition called with offset={Offset}, TextLength={TextLength}", offset, TextLength);
        var clamped = Math.Clamp(offset, 0, TextLength);
        if (_caretPositions.TryGetValue(clamped, out position))
        {
            Log.Debug("[DocumentLayoutResult] TryGetCaretPosition found exact match for clamped={Clamped}, position={Position}", clamped, position);
            return true;
        }

        if (_caretPositions.Count == 0)
        {
            Log.Debug("[DocumentLayoutResult] TryGetCaretPosition _caretPositions is empty, returning Vector2.Zero");
            position = Vector2.Zero;
            return false;
        }

        var nearestDistance = int.MaxValue;
        var nearest = Vector2.Zero;
        foreach (var entry in _caretPositions)
        {
            var delta = Math.Abs(entry.Key - clamped);
            if (delta >= nearestDistance)
            {
                continue;
            }

            nearestDistance = delta;
            nearest = entry.Value;
        }

        position = nearest;
        Log.Debug("[DocumentLayoutResult] TryGetCaretPosition found nearest clamped={Clamped}, nearestDistance={NearestDistance}, position={Position}", clamped, nearestDistance, position);
        return true;
    }

    public int HitTestOffset(Vector2 point)
    {
        Log.Debug("[DocumentLayoutResult] HitTestOffset called with point={Point}, Lines.Count={LinesCount}", point, Lines.Count);
        if (Lines.Count == 0)
        {
            Log.Debug("[DocumentLayoutResult] HitTestOffset early return Lines.Count == 0, returning 0");
            return 0;
        }

        var line = ResolveLine(point);
        var localX = Math.Max(0f, point.X - line.TextStartX);
        var column = ResolveColumn(line, localX);
        var result = Math.Clamp(line.StartOffset + column, 0, TextLength);
        Log.Debug("[DocumentLayoutResult] HitTestOffset resolved to lineIndex={LineIndex}, localX={LocalX}, column={Column}, result={Result}", line.Index, localX, column, result);
        return result;
    }

    public IReadOnlyList<LayoutRect> BuildSelectionRects(int start, int length)
    {
        Log.Debug("[DocumentLayoutResult] BuildSelectionRects called with start={Start}, length={Length}, Lines.Count={LinesCount}, TextLength={TextLength}",
            start, length, Lines.Count, TextLength);
        if (length <= 0 || Lines.Count == 0)
        {
            Log.Debug("[DocumentLayoutResult] BuildSelectionRects early return length={Length} <= 0 || Lines.Count={LinesCount} == 0", length, Lines.Count);
            return Array.Empty<LayoutRect>();
        }

        var selectionStart = Math.Max(0, start);
        var selectionEnd = Math.Min(TextLength, selectionStart + length);
        if (selectionEnd <= selectionStart)
        {
            Log.Debug("[DocumentLayoutResult] BuildSelectionRects early return selectionEnd={SelectionEnd} <= selectionStart={SelectionStart}", selectionEnd, selectionStart);
            return Array.Empty<LayoutRect>();
        }

        var rects = new List<LayoutRect>();
        for (var i = 0; i < Lines.Count; i++)
        {
            var line = Lines[i];
            var lineStart = line.StartOffset;
            var lineEnd = lineStart + line.Length;
            if (selectionEnd <= lineStart || selectionStart >= lineEnd)
            {
                Log.Debug("[DocumentLayoutResult] BuildSelectionRects line {LineIndex} skipped: selectionEnd={SelectionEnd} <= lineStart={LineStart} || selectionStart={SelectionStart} >= lineEnd={LineEnd}",
                    i, selectionEnd, lineStart, selectionStart, lineEnd);
                continue;
            }

            var localStart = Math.Max(0, selectionStart - lineStart);
            var localEnd = Math.Min(line.Length, selectionEnd - lineStart);
            var left = line.TextStartX + line.PrefixWidths[localStart];
            var right = line.TextStartX + line.PrefixWidths[localEnd];
            var rect = new LayoutRect(left, line.Bounds.Y, Math.Max(1f, right - left), line.Bounds.Height);
            rects.Add(rect);
            Log.Debug("[DocumentLayoutResult] BuildSelectionRects line {LineIndex} added rect left={Left}, top={Top}, width={Width}, height={Height}",
                i, left, line.Bounds.Y, rect.Width, rect.Height);
        }

        Log.Debug("[DocumentLayoutResult] BuildSelectionRects returning {RectCount} rects", rects.Count);
        return rects;
    }

    private DocumentLayoutLine ResolveLine(Vector2 point)
    {
        Log.Debug("[DocumentLayoutResult] ResolveLine called with point={Point}, Lines.Count={LinesCount}", point, Lines.Count);
        var y = point.Y;
        if (y <= Lines[0].Bounds.Y)
        {
            Log.Debug("[DocumentLayoutResult] ResolveLine y={Y} <= Lines[0].Bounds.Y={BoundsY}, returning line 0", y, Lines[0].Bounds.Y);
            return Lines[0];
        }

        var last = Lines[Lines.Count - 1];
        if (y >= last.Bounds.Y + last.Bounds.Height)
        {
            Log.Debug("[DocumentLayoutResult] ResolveLine y={Y} >= last.Bounds.Y + last.Bounds.Height={LastBottom}, returning last line {LastIndex}", y, last.Bounds.Y + last.Bounds.Height, last.Index);
            return last;
        }

        var bestIndex = -1;
        var bestDistance = float.PositiveInfinity;
        for (var i = 0; i < Lines.Count; i++)
        {
            var line = Lines[i];
            var bottom = line.Bounds.Y + line.Bounds.Height;
            if (y >= line.Bounds.Y && y < bottom)
            {
                var left = line.Bounds.X;
                var right = line.Bounds.X + line.Bounds.Width;
                var distance = point.X < left
                    ? left - point.X
                    : point.X > right
                        ? point.X - right
                        : 0f;
                if (distance < bestDistance)
                {
                    bestDistance = distance;
                    bestIndex = i;
                    if (distance <= 0f)
                    {
                        Log.Debug("[DocumentLayoutResult] ResolveLine found exact match at line {LineIndex}, breaking", i);
                        break;
                    }
                }
            }
        }

        if (bestIndex >= 0)
        {
            Log.Debug("[DocumentLayoutResult] ResolveLine found bestIndex={BestIndex}, bestDistance={BestDistance}, returning Lines[bestIndex]", bestIndex, bestDistance);
            return Lines[bestIndex];
        }

        Log.Debug("[DocumentLayoutResult] ResolveLine no best match found, returning last line {LastIndex}", last.Index);
        return last;
    }

    private static int ResolveColumn(DocumentLayoutLine line, float localX)
    {
        Log.Debug("[DocumentLayoutResult] ResolveColumn called with lineIndex={LineIndex}, localX={LocalX}, PrefixWidths.Length={PrefixWidthsLength}",
            line.Index, localX, line.PrefixWidths.Length);
        for (var i = 0; i < line.PrefixWidths.Length - 1; i++)
        {
            var left = line.PrefixWidths[i];
            var right = line.PrefixWidths[i + 1];
            var mid = left + ((right - left) * 0.5f);
            if (localX <= mid)
            {
                Log.Debug("[DocumentLayoutResult] ResolveColumn found column {Column} at left={Left}, mid={Mid}, localX={LocalX} <= mid", i, left, mid, localX);
                return i;
            }
        }

        Log.Debug("[DocumentLayoutResult] ResolveColumn no column match, returning line.Length={LineLength}", line.Length);
        return line.Length;
    }
}

public readonly record struct DocumentLayoutSettings(
    float AvailableWidth,
    UiTypography Typography,
    TextWrapping Wrapping,
    Color Foreground,
    float LineHeight,
    float ListIndent,
    float ListMarkerGap,
    float TableCellPadding,
    float TableBorderThickness);

public sealed class DocumentLayoutEngine
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentLayoutEngine>();

    public DocumentLayoutResult Layout(FlowDocument document, in DocumentLayoutSettings settings)
    {
        Log.Information("[DocumentLayoutEngine] Layout called with document={Document}, AvailableWidth={AvailableWidth}, Typography={Typography}, Wrapping={Wrapping}, LineHeight={LineHeight}",
            document != null ? "FlowDocument" : "null", settings.AvailableWidth, settings.Typography, settings.Wrapping, settings.LineHeight);
        try
        {
            ArgumentNullException.ThrowIfNull(document);
            var builder = new Builder(document, settings);
            var result = builder.Build();
            Log.Information("[DocumentLayoutEngine] Layout completed successfully with {LineCount} lines, {RunCount} runs, contentWidth={ContentWidth}, contentHeight={ContentHeight}",
                result.Lines.Count, result.Runs.Count, result.ContentWidth, result.ContentHeight);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentLayoutEngine] Layout failed with exception");
            throw;
        }
    }

    private sealed class Builder
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentLayoutEngine>();

        private readonly FlowDocument _document;
        private readonly DocumentLayoutSettings _settings;
        private readonly List<DocumentLayoutLine> _lines = [];
        private readonly List<DocumentLayoutRun> _runs = [];
        private readonly List<DocumentLayoutBlockMetrics> _blocks = [];
        private readonly List<DocumentLayoutHostedElement> _hostedElements = [];
        private readonly List<LayoutRect> _tableCellBounds = [];
        private readonly Dictionary<int, Vector2> _caretPositions = [];
        private readonly int _paragraphCount;
        private int _paragraphIndex;
        private int _lineIndex;
        private int _offset;
        private float _cursorY;
        private float _contentWidth;

        public Builder(FlowDocument document, in DocumentLayoutSettings settings)
        {
            Log.Debug("[DocumentLayoutEngine] Builder constructed with document={Document}, AvailableWidth={AvailableWidth}, LineHeight={LineHeight}",
                document != null ? "FlowDocument" : "null", settings.AvailableWidth, settings.LineHeight);
            _document = document;
            _settings = settings;
            _paragraphCount = CountParagraphs(document);
            _caretPositions[0] = Vector2.Zero;
            Log.Debug("[DocumentLayoutEngine] Builder initialized with paragraphCount={ParagraphCount}", _paragraphCount);
        }

        public DocumentLayoutResult Build()
        {
            Log.Debug("[DocumentLayoutEngine] Build started with _lines.Count={LinesCount}, _paragraphCount={ParagraphCount}", _lines.Count, _paragraphCount);
            LayoutBlocks(_document.Blocks, 0f, 0, "FlowDocument", isTableCell: false, isListItem: false);
            var contentHeight = _lines.Count == 0 ? _settings.LineHeight : _cursorY;
            Log.Debug("[DocumentLayoutEngine] Build completed with _lines.Count={LinesCount}, _cursorY={CursorY}, contentHeight={ContentHeight}, _contentWidth={ContentWidth}, _offset={Offset}",
                _lines.Count, _cursorY, contentHeight, _contentWidth, _offset);
            return new DocumentLayoutResult(
                _lines,
                _runs,
                _blocks,
                _hostedElements,
                _tableCellBounds,
                _caretPositions,
                _contentWidth,
                contentHeight,
                _offset);
        }

        private void LayoutBlocks(
            IEnumerable<Block> blocks,
            float baseX,
            int listDepth,
            string path,
            bool isTableCell,
            bool isListItem)
        {
            Log.Debug("[DocumentLayoutEngine] LayoutBlocks called with path={Path}, baseX={BaseX}, listDepth={ListDepth}, isTableCell={IsTableCell}, isListItem={IsListItem}",
                path, baseX, listDepth, isTableCell, isListItem);
            var index = 0;
            foreach (var block in blocks)
            {
                var blockPath = $"{path}/{block.GetType().Name}[{index}]";
                Log.Debug("[DocumentLayoutEngine] LayoutBlocks processing block {BlockType} at index={Index}, blockPath={BlockPath}",
                    block.GetType().Name, index, blockPath);
                switch (block)
                {
                    case Paragraph paragraph:
                        Log.Debug("[DocumentLayoutEngine] LayoutBlocks dispatching to LayoutParagraph for blockPath={BlockPath}", blockPath);
                        LayoutParagraph(paragraph, blockPath, baseX, listDepth, markerText: null, isTableCell, isListItem, fixedY: null, advanceCursor: true);
                        break;
                    case Section section:
                        Log.Debug("[DocumentLayoutEngine] LayoutBlocks recursing into Section for blockPath={BlockPath}", blockPath);
                        LayoutBlocks(section.Blocks, baseX, listDepth, blockPath, isTableCell, isListItem);
                        break;
                    case List list:
                        Log.Debug("[DocumentLayoutEngine] LayoutBlocks dispatching to LayoutList for blockPath={BlockPath}", blockPath);
                        LayoutList(list, blockPath, baseX, listDepth);
                        break;
                    case Table table:
                        Log.Debug("[DocumentLayoutEngine] LayoutBlocks dispatching to LayoutTable for blockPath={BlockPath}", blockPath);
                        LayoutTable(table, blockPath, baseX, listDepth);
                        break;
                    case BlockUIContainer blockUiContainer when blockUiContainer.Child != null:
                        Log.Debug("[DocumentLayoutEngine] LayoutBlocks dispatching to LayoutBlockContainer for blockPath={BlockPath}", blockPath);
                        LayoutBlockContainer(blockUiContainer, blockPath, baseX, listDepth, isTableCell, isListItem);
                        break;
                    case BlockUIContainer:
                        Log.Debug("[DocumentLayoutEngine] LayoutBlocks skipping empty BlockUIContainer at index={Index}", index);
                        break;
                }

                index++;
            }

            Log.Debug("[DocumentLayoutEngine] LayoutBlocks completed for path={Path}, processed {Index} blocks", path, index);
        }

        private void LayoutList(List list, string path, float baseX, int listDepth)
        {
            Log.Debug("[DocumentLayoutEngine] LayoutList called with path={Path}, baseX={BaseX}, listDepth={ListDepth}, IsOrdered={IsOrdered}, Items.Count={ItemsCount}",
                path, baseX, listDepth, list.IsOrdered, list.Items.Count);
            var itemIndex = 0;
            foreach (var item in list.Items)
            {
                var marker = list.IsOrdered ? $"{itemIndex + 1}." : "\u2022";
                var itemPath = $"{path}/ListItem[{itemIndex}]";
                Log.Debug("[DocumentLayoutEngine] LayoutList processing item {ItemIndex} with marker={Marker}, itemPath={ItemPath}",
                    itemIndex, marker, itemPath);
                var firstParagraph = true;
                var blockIndex = 0;
                foreach (var block in item.Blocks)
                {
                    var blockPath = $"{itemPath}/{block.GetType().Name}[{blockIndex}]";
                    if (block is Paragraph paragraph)
                    {
                        Log.Debug("[DocumentLayoutEngine] LayoutList item {ItemIndex} dispatching Paragraph to LayoutParagraph with marker={Marker}, firstParagraph={FirstParagraph}",
                            itemIndex, firstParagraph ? marker : "(none)", firstParagraph);
                        LayoutParagraph(
                            paragraph,
                            blockPath,
                            baseX,
                            listDepth + 1,
                            firstParagraph ? marker : null,
                            isTableCell: false,
                            isListItem: true,
                            fixedY: null,
                            advanceCursor: true);
                        firstParagraph = false;
                    }
                    else if (block is List nested)
                    {
                        Log.Debug("[DocumentLayoutEngine] LayoutList item {ItemIndex} recursing into nested List at blockPath={BlockPath}", itemIndex, blockPath);
                        LayoutList(nested, blockPath, baseX, listDepth + 1);
                    }
                    else if (block is Section section)
                    {
                        Log.Debug("[DocumentLayoutEngine] LayoutList item {ItemIndex} recursing into Section at blockPath={BlockPath}", itemIndex, blockPath);
                        LayoutBlocks(section.Blocks, baseX, listDepth + 1, blockPath, isTableCell: false, isListItem: true);
                    }
                    else if (block is Table table)
                    {
                        var tableBaseX = baseX + ((listDepth + 1) * _settings.ListIndent);
                        Log.Debug("[DocumentLayoutEngine] LayoutList item {ItemIndex} dispatching Table to LayoutTable at blockPath={BlockPath}, tableBaseX={TableBaseX}",
                            itemIndex, blockPath, tableBaseX);
                        LayoutTable(table, blockPath, tableBaseX, listDepth + 1);
                    }

                    blockIndex++;
                }

                itemIndex++;
            }

            Log.Debug("[DocumentLayoutEngine] LayoutList completed for path={Path}, processed {ItemCount} items", path, itemIndex);
        }

        private void LayoutTable(Table table, string path, float baseX, int listDepth)
        {
            Log.Debug("[DocumentLayoutEngine] LayoutTable called with path={Path}, baseX={BaseX}, listDepth={ListDepth}", path, baseX, listDepth);
            var placements = BuildTablePlacements(table);
            Log.Debug("[DocumentLayoutEngine] LayoutTable built {PlacementCount} placements", placements.Count);
            if (placements.Count == 0)
            {
                Log.Debug("[DocumentLayoutEngine] LayoutTable early return placements.Count={Count} == 0", placements.Count);
                return;
            }

            var availableWidth = ResolveMaxWidth(baseX, listDepth);
            var columnCount = 0;
            foreach (var placement in placements)
            {
                columnCount = Math.Max(columnCount, placement.StartColumn + placement.ColumnSpan);
            }

            if (columnCount <= 0)
            {
                Log.Warning("[DocumentLayoutEngine] LayoutTable columnCount={ColumnCount} <= 0, early return", columnCount);
                return;
            }

            Log.Debug("[DocumentLayoutEngine] LayoutTable resolved columnCount={ColumnCount}, availableWidth={AvailableWidth}", columnCount, availableWidth);

            var columnWidths = BuildColumnWidths(placements, columnCount, availableWidth);
            var rowHeights = BuildRowHeights(placements, columnWidths);
            var rowY = BuildRowOffsets(rowHeights, _cursorY);
            var columnX = BuildColumnOffsets(columnWidths, baseX + (listDepth * _settings.ListIndent));

            Log.Debug("[DocumentLayoutEngine] LayoutTable built layout: columnWidths.Length={ColumnWidthsLength}, rowHeights.Length={RowHeightsLength}, columnX.Length={ColumnXLength}",
                columnWidths.Length, rowHeights.Length, columnX.Length);

            foreach (var placement in placements)
            {
                var cellX = columnX[placement.StartColumn];
                var cellY = rowY[placement.RowIndex];
                var cellWidth = GetSpanWidth(columnWidths, placement.StartColumn, placement.ColumnSpan);
                var cellHeight = GetSpanHeight(rowHeights, placement.RowIndex, placement.RowSpan);
                var cellRect = new LayoutRect(cellX, cellY, cellWidth, cellHeight);
                _tableCellBounds.Add(cellRect);
                Log.Debug("[DocumentLayoutEngine] LayoutTable processing placement Row[{RowIndex}], Cell[{CellIndex}]: cellRect={CellRect}",
                    placement.RowIndex, placement.CellIndex, cellRect);

                var cellPath = $"{path}/Row[{placement.RowIndex}]/Cell[{placement.CellIndex}]";
                var paragraphOffsetY = cellY + _settings.TableCellPadding;
                var paragraphIndex = 0;
                foreach (var block in placement.Cell.Blocks)
                {
                    if (block is not Paragraph paragraph)
                    {
                        Log.Debug("[DocumentLayoutEngine] LayoutTable cell {CellPath} skipping non-Paragraph block at paragraphIndex={ParagraphIndex}", cellPath, paragraphIndex);
                        paragraphIndex++;
                        continue;
                    }

                    var paragraphPath = $"{cellPath}/Paragraph[{paragraphIndex}]";
                    Log.Debug("[DocumentLayoutEngine] LayoutTable cell {CellPath} LayoutParagraph at paragraphPath={ParagraphPath}, paragraphOffsetY={ParagraphOffsetY}",
                        cellPath, paragraphPath, paragraphOffsetY);
                    var used = LayoutParagraph(
                        paragraph,
                        paragraphPath,
                        cellX + _settings.TableCellPadding,
                        listDepth,
                        markerText: null,
                        isTableCell: true,
                        isListItem: false,
                        fixedY: paragraphOffsetY,
                        advanceCursor: false,
                        maxWidthOverride: Math.Max(1f, cellWidth - (_settings.TableCellPadding * 2f)));
                    paragraphOffsetY += used;
                    paragraphIndex++;
                }

                _blocks.Add(
                    new DocumentLayoutBlockMetrics
                    {
                        BlockPath = cellPath,
                        Bounds = cellRect,
                        IsListItem = false,
                        IsTableCell = true
                    });
                Log.Debug("[DocumentLayoutEngine] LayoutTable added block metrics for cellPath={CellPath}, bounds={Bounds}", cellPath, cellRect);
            }

            var tableHeight = 0f;
            for (var i = 0; i < rowHeights.Length; i++)
            {
                tableHeight += rowHeights[i];
            }

            _cursorY += tableHeight + (_settings.LineHeight * 0.2f);
            _contentWidth = Math.Max(_contentWidth, (columnX[columnX.Length - 1] - columnX[0]));
            Log.Debug("[DocumentLayoutEngine] LayoutTable completed: tableHeight={TableHeight}, _cursorY={CursorY}, _contentWidth={ContentWidth}",
                tableHeight, _cursorY, _contentWidth);
        }

        private float LayoutParagraph(
            Paragraph paragraph,
            string path,
            float baseX,
            int listDepth,
            string? markerText,
            bool isTableCell,
            bool isListItem,
            float? fixedY,
            bool advanceCursor,
            float? maxWidthOverride = null)
        {
            Log.Debug("[DocumentLayoutEngine] LayoutParagraph called with path={Path}, baseX={BaseX}, listDepth={ListDepth}, markerText={MarkerText}, isTableCell={IsTableCell}, isListItem={IsListItem}, fixedY={FixedY}, advanceCursor={AdvanceCursor}, maxWidthOverride={MaxWidthOverride}",
                path, baseX, listDepth, markerText ?? "(null)", isTableCell, isListItem, fixedY.HasValue ? fixedY.Value.ToString() : "(null)", advanceCursor, maxWidthOverride.HasValue ? maxWidthOverride.Value.ToString() : "(null)");
            try
            {
                var marker = string.IsNullOrWhiteSpace(markerText) ? string.Empty : markerText.TrimEnd() + " ";
                var markerX = baseX + (listDepth * _settings.ListIndent);
                var markerWidth = marker.Length == 0
                    ? 0f
                    : UiTextRenderer.MeasureWidth(_settings.Typography, marker);
                var textStartX = markerX + (markerWidth > 0f ? markerWidth + _settings.ListMarkerGap : 0f);

                var segments = new List<StyledChar>();
                foreach (var inline in paragraph.Inlines)
                {
                    AppendInlineStyledText(inline, DocumentLayoutStyle.Default, segments);
                }
                Log.Debug("[DocumentLayoutEngine] LayoutParagraph built {SegmentCount} segments, marker={Marker}, markerX={MarkerX}, markerWidth={MarkerWidth}, textStartX={TextStartX}",
                    segments.Count, marker, markerX, markerWidth, textStartX);

                var plainText = BuildPlainText(segments);
                var width = maxWidthOverride ?? ResolveMaxWidth(baseX, listDepth, markerWidth + _settings.ListMarkerGap);
                if (_settings.Wrapping == TextWrapping.NoWrap)
                {
                    Log.Debug("[DocumentLayoutEngine] LayoutParagraph NoWrap detected, width set to PositiveInfinity");
                    width = float.PositiveInfinity;
                }

                MeasureHostedSegments(segments, width);
                var hasHostedVisuals = ContainsHostedVisuals(segments);

                var y = fixedY ?? _cursorY;
                var blockTop = y;
                var blockBottom = y;

                if (!hasHostedVisuals)
                {
                    Log.Debug("[DocumentLayoutEngine] LayoutParagraph processing non-hosted line layout with plainText.Length={PlainTextLength}, width={Width}", plainText.Length, width);
                    var layoutLines = plainText.Length == 0
                        ? new[] { string.Empty }
                        : TextLayout.Layout(plainText, _settings.Typography, width, _settings.Wrapping).Lines;
                    var scanIndex = 0;
                    for (var lineIndex = 0; lineIndex < layoutLines.Count; lineIndex++)
                    {
                        while (scanIndex < plainText.Length && plainText[scanIndex] == '\n')
                        {
                            scanIndex++;
                        }

                        var lineText = layoutLines[lineIndex];
                        if (scanIndex + lineText.Length > plainText.Length)
                        {
                            lineText = scanIndex < plainText.Length ? plainText[scanIndex..] : string.Empty;
                        }

                        var globalLineStart = _offset + scanIndex;
                        var lineY = y + (lineIndex * _settings.LineHeight);
                        var lineRuns = BuildLineRuns(
                            segments,
                            scanIndex,
                            lineText.Length,
                            textStartX,
                            lineY,
                            globalLineStart,
                            isTableCell,
                            _settings.LineHeight,
                            _settings.Typography);
                        var prefixWidths = BuildPrefixWidths(segments, scanIndex, lineText.Length, _settings.Typography);
                        var lineWidth = prefixWidths[prefixWidths.Length - 1];
                        var lineBounds = new LayoutRect(textStartX, lineY, Math.Max(lineWidth, markerWidth), _settings.LineHeight);
                        for (var runIndex = 0; runIndex < lineRuns.Count; runIndex++)
                        {
                            _runs.Add(lineRuns[runIndex]);
                        }

                        if (lineIndex == 0 && markerWidth > 0f)
                        {
                            var markerRun = new DocumentLayoutRun
                            {
                                Text = marker,
                                Bounds = new LayoutRect(markerX, lineY, markerWidth, _settings.LineHeight),
                                StartOffset = globalLineStart,
                                Length = 0,
                                Style = DocumentLayoutStyle.Default,
                                IsListMarker = true,
                                IsTableContent = isTableCell
                            };
                            _runs.Add(markerRun);
                            lineRuns.Insert(0, markerRun);
                            Log.Debug("[DocumentLayoutEngine] LayoutParagraph line {LineIndex} added marker run at markerX={MarkerX}, markerWidth={MarkerWidth}", lineIndex, markerX, markerWidth);
                        }

                        for (var column = 0; column <= lineText.Length; column++)
                        {
                            var point = new Vector2(textStartX + prefixWidths[column], lineY);
                            _caretPositions[globalLineStart + column] = point;
                        }

                        var builtLine = new DocumentLayoutLine
                        {
                            Index = _lineIndex++,
                            StartOffset = globalLineStart,
                            Length = lineText.Length,
                            Text = lineText,
                            TextStartX = textStartX,
                            Bounds = lineBounds,
                            Runs = lineRuns,
                            PrefixWidths = prefixWidths
                        };

                        _lines.Add(builtLine);
                        blockBottom = Math.Max(blockBottom, lineY + _settings.LineHeight);
                        _contentWidth = Math.Max(_contentWidth, Math.Max(lineBounds.Width + lineBounds.X, markerX + markerWidth));
                        scanIndex += lineText.Length;
                    }
                }
                else
                {
                    Log.Debug("[DocumentLayoutEngine] LayoutParagraph processing hosted visuals layout");
                    var layoutLines = BuildStyledLines(segments, width, _settings.Wrapping, _settings.LineHeight, _settings.Typography);
                    var currentLineY = y;
                    for (var lineIndex = 0; lineIndex < layoutLines.Count; lineIndex++)
                    {
                        var styledLine = layoutLines[lineIndex];
                        var globalLineStart = _offset + styledLine.Start;
                        var lineRuns = BuildLineRuns(
                            segments,
                            styledLine.Start,
                            styledLine.Length,
                            textStartX,
                            currentLineY,
                            globalLineStart,
                            isTableCell,
                            styledLine.Height,
                            _settings.Typography);
                        var prefixWidths = BuildPrefixWidths(segments, styledLine.Start, styledLine.Length, _settings.Typography);
                        var lineBounds = new LayoutRect(textStartX, currentLineY, Math.Max(styledLine.Width, markerWidth), styledLine.Height);
                        for (var runIndex = 0; runIndex < lineRuns.Count; runIndex++)
                        {
                            _runs.Add(lineRuns[runIndex]);
                        }

                        if (lineIndex == 0 && markerWidth > 0f)
                        {
                            var markerRun = new DocumentLayoutRun
                            {
                                Text = marker,
                                Bounds = new LayoutRect(markerX, currentLineY, markerWidth, styledLine.Height),
                                StartOffset = globalLineStart,
                                Length = 0,
                                Style = DocumentLayoutStyle.Default,
                                IsListMarker = true,
                                IsTableContent = isTableCell
                            };
                            _runs.Add(markerRun);
                            lineRuns.Insert(0, markerRun);
                            Log.Debug("[DocumentLayoutEngine] LayoutParagraph hosted line {LineIndex} added marker run", lineIndex);
                        }

                        for (var column = 0; column <= styledLine.Length; column++)
                        {
                            var point = new Vector2(textStartX + prefixWidths[column], currentLineY);
                            _caretPositions[globalLineStart + column] = point;
                        }

                        for (var localIndex = 0; localIndex < styledLine.Length; localIndex++)
                        {
                            var segment = segments[styledLine.Start + localIndex];
                            if (segment.HostedChild == null)
                            {
                                continue;
                            }

                            var hostedHeight = Math.Max(1f, segment.HeightOverride);
                            var hostedWidth = Math.Max(1f, segment.WidthOverride);
                            var hostedY = currentLineY + Math.Max(0f, (styledLine.Height - hostedHeight) * 0.5f);
                            _hostedElements.Add(
                                new DocumentLayoutHostedElement
                                {
                                    Child = segment.HostedChild,
                                    Bounds = new LayoutRect(
                                        textStartX + prefixWidths[localIndex],
                                        hostedY,
                                        hostedWidth,
                                        hostedHeight),
                                    StartOffset = globalLineStart + localIndex,
                                    Length = 1,
                                    IsBlock = false
                                });
                        }

                        var builtLine = new DocumentLayoutLine
                        {
                            Index = _lineIndex++,
                            StartOffset = globalLineStart,
                            Length = styledLine.Length,
                            Text = BuildText(segments, styledLine.Start, styledLine.Length),
                            TextStartX = textStartX,
                            Bounds = lineBounds,
                            Runs = lineRuns,
                            PrefixWidths = prefixWidths
                        };

                        _lines.Add(builtLine);
                        blockBottom = Math.Max(blockBottom, currentLineY + styledLine.Height);
                        _contentWidth = Math.Max(_contentWidth, Math.Max(lineBounds.Width + lineBounds.X, markerX + markerWidth));
                        currentLineY += styledLine.Height;
                    }
                }

                var blockHeight = Math.Max(_settings.LineHeight, blockBottom - blockTop);
                _blocks.Add(
                    new DocumentLayoutBlockMetrics
                    {
                        BlockPath = path,
                        Bounds = new LayoutRect(markerX, blockTop, Math.Max(_contentWidth - markerX, 1f), blockHeight),
                        IsListItem = isListItem,
                        IsTableCell = isTableCell
                    });

                _offset += plainText.Length;
                _paragraphIndex++;
                if (_paragraphIndex < _paragraphCount)
                {
                    _offset++;
                }

                if (advanceCursor)
                {
                    _cursorY += blockHeight;
                }

                Log.Debug("[DocumentLayoutEngine] LayoutParagraph completed: blockHeight={BlockHeight}, _offset={Offset}, _paragraphIndex={ParagraphIndex}, _cursorY={CursorY}",
                    blockHeight, _offset, _paragraphIndex, _cursorY);
                return blockHeight;
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[DocumentLayoutEngine] LayoutParagraph failed for path={Path}", path);
                throw;
            }
        }

        private void LayoutBlockContainer(
            BlockUIContainer blockUiContainer,
            string path,
            float baseX,
            int listDepth,
            bool isTableCell,
            bool isListItem)
        {
            Log.Debug("[DocumentLayoutEngine] LayoutBlockContainer called with path={Path}, baseX={BaseX}, listDepth={ListDepth}, isTableCell={IsTableCell}, isListItem={IsListItem}",
                path, baseX, listDepth, isTableCell, isListItem);
            var child = blockUiContainer.Child;
            if (child == null)
            {
                Log.Debug("[DocumentLayoutEngine] LayoutBlockContainer early return: child == null");
                return;
            }

            var x = baseX + (listDepth * _settings.ListIndent);
            var maxWidth = ResolveMaxWidth(baseX, listDepth);
            var desired = MeasureHostedElement(child, maxWidth);
            var width = float.IsInfinity(maxWidth)
                ? Math.Max(1f, desired.X)
                : Math.Min(Math.Max(1f, desired.X), Math.Max(1f, maxWidth));
            var height = Math.Max(_settings.LineHeight, desired.Y);
            var rect = new LayoutRect(x, _cursorY, width, height);
            Log.Debug("[DocumentLayoutEngine] LayoutBlockContainer measured: x={X}, _cursorY={CursorY}, width={Width}, height={Height}", x, _cursorY, width, height);

            _hostedElements.Add(
                new DocumentLayoutHostedElement
                {
                    Child = child,
                    Bounds = rect,
                    StartOffset = _offset,
                    Length = 0,
                    IsBlock = true
                });

            _blocks.Add(
                new DocumentLayoutBlockMetrics
                {
                    BlockPath = path,
                    Bounds = rect,
                    IsListItem = isListItem,
                    IsTableCell = isTableCell
                });

            _contentWidth = Math.Max(_contentWidth, rect.X + rect.Width);
            _cursorY += rect.Height;
            Log.Debug("[DocumentLayoutEngine] LayoutBlockContainer completed: _contentWidth={ContentWidth}, _cursorY={CursorY}", _contentWidth, _cursorY);
        }

        private float ResolveMaxWidth(float baseX, int listDepth, float extraOffset = 0f)
        {
            Log.Debug("[DocumentLayoutEngine] ResolveMaxWidth called with baseX={BaseX}, listDepth={ListDepth}, extraOffset={ExtraOffset}, _settings.AvailableWidth={AvailableWidth}",
                baseX, listDepth, extraOffset, _settings.AvailableWidth);
            if (float.IsInfinity(_settings.AvailableWidth) || _settings.AvailableWidth <= 0f)
            {
                Log.Debug("[DocumentLayoutEngine] ResolveMaxWidth early return PositiveInfinity: AvailableWidth is infinite or <= 0");
                return float.PositiveInfinity;
            }

            var left = baseX + (listDepth * _settings.ListIndent) + extraOffset;
            var result = Math.Max(1f, _settings.AvailableWidth - left);
            Log.Debug("[DocumentLayoutEngine] ResolveMaxWidth computed left={Left}, result={Result}", left, result);
            return result;
        }

        private static List<DocumentLayoutRun> BuildLineRuns(
            IReadOnlyList<StyledChar> chars,
            int start,
            int length,
            float x,
            float y,
            int globalStartOffset,
            bool isTableCell,
            float lineHeight,
            UiTypography typography)
        {
            var runs = new List<DocumentLayoutRun>();
            if (length <= 0)
            {
                Log.Debug("[DocumentLayoutEngine] BuildLineRuns early return: length={Length} <= 0", length);
                return runs;
            }

            Log.Debug("[DocumentLayoutEngine] BuildLineRuns called with start={Start}, length={Length}, x={X}, y={Y}, globalStartOffset={GlobalStartOffset}, isTableCell={IsTableCell}, lineHeight={LineHeight}",
                start, length, x, y, globalStartOffset, isTableCell, lineHeight);
            var cursor = x;
            var index = start;
            var end = start + length;
            while (index < end)
            {
                if (chars[index].HostedChild != null)
                {
                    var hostedWidth = Math.Max(1f, chars[index].WidthOverride);
                    runs.Add(
                        new DocumentLayoutRun
                        {
                            Text = string.Empty,
                            Bounds = new LayoutRect(cursor, y, hostedWidth, Math.Max(lineHeight, chars[index].HeightOverride)),
                            StartOffset = globalStartOffset + (index - start),
                            Length = 1,
                            Style = chars[index].Style,
                            IsListMarker = false,
                            IsTableContent = isTableCell
                        });
                    cursor += hostedWidth;
                    index++;
                    continue;
                }

                var style = chars[index].Style;
                var chunkStart = index;
                while (index < end && chars[index].HostedChild == null && chars[index].Style.Equals(style))
                {
                    index++;
                }

                var text = BuildText(chars, chunkStart, index - chunkStart);
                var width = MeasureSegment(chars, chunkStart, index - chunkStart, typography);
                var run = new DocumentLayoutRun
                {
                    Text = text,
                    Bounds = new LayoutRect(cursor, y, width, lineHeight),
                    StartOffset = globalStartOffset + (chunkStart - start),
                    Length = text.Length,
                    Style = style,
                    IsListMarker = false,
                    IsTableContent = isTableCell
                };
                runs.Add(run);
                cursor += width;
            }

            Log.Debug("[DocumentLayoutEngine] BuildLineRuns completed: built {RunCount} runs, final cursor={Cursor}", runs.Count, cursor);
            return runs;
        }

        private static float[] BuildPrefixWidths(IReadOnlyList<StyledChar> chars, int start, int length, UiTypography typography)
        {
            Log.Debug("[DocumentLayoutEngine] BuildPrefixWidths called with start={Start}, length={Length}", start, length);
            var widths = new float[length + 1];
            widths[0] = 0f;
            var current = 0f;
            for (var index = 0; index < length; index++)
            {
                current += MeasureChar(chars[start + index], typography);
                widths[index + 1] = current;
            }

            Log.Debug("[DocumentLayoutEngine] BuildPrefixWidths completed: lastWidth={LastWidth}", widths[widths.Length - 1]);
            return widths;
        }

        private void MeasureHostedSegments(List<StyledChar> chars, float availableWidth)
        {
            Log.Debug("[DocumentLayoutEngine] MeasureHostedSegments called with chars.Count={CharsCount}, availableWidth={AvailableWidth}", chars.Count, availableWidth);
            var constraintWidth = (!float.IsFinite(availableWidth) || availableWidth <= 0f)
                ? 2048f
                : Math.Max(1f, availableWidth);
            for (var index = 0; index < chars.Count; index++)
            {
                var segment = chars[index];
                if (segment.HostedChild == null)
                {
                    continue;
                }

                var desired = MeasureHostedElement(segment.HostedChild, constraintWidth);
                chars[index] = segment with
                {
                    WidthOverride = Math.Max(1f, desired.X),
                    HeightOverride = Math.Max(_settings.LineHeight, desired.Y)
                };
                Log.Debug("[DocumentLayoutEngine] MeasureHostedSegments segment {Index}: desired={Desired}, WidthOverride={WidthOverride}, HeightOverride={HeightOverride}",
                    index, desired, chars[index].WidthOverride, chars[index].HeightOverride);
            }
        }

        private Vector2 MeasureHostedElement(UIElement child, float availableWidth)
        {
            Log.Debug("[DocumentLayoutEngine] MeasureHostedElement called with child type={ChildType}, availableWidth={AvailableWidth}", child.GetType().Name, availableWidth);
            if (child is FrameworkElement frameworkElement)
            {
                frameworkElement.Measure(new Vector2(Math.Max(1f, availableWidth), float.PositiveInfinity));
                var result = new Vector2(
                    Math.Max(1f, frameworkElement.DesiredSize.X),
                    Math.Max(_settings.LineHeight, frameworkElement.DesiredSize.Y));
                Log.Debug("[DocumentLayoutEngine] MeasureHostedElement FrameworkElement measured: DesiredSize={DesiredSize}, result={Result}", frameworkElement.DesiredSize, result);
                return result;
            }

            var slot = child.LayoutSlot;
            var result2 = new Vector2(Math.Max(1f, slot.Width), Math.Max(_settings.LineHeight, slot.Height));
            Log.Debug("[DocumentLayoutEngine] MeasureHostedElement using LayoutSlot: slot={Slot}, result={Result}", slot, result2);
            return result2;
        }

        private static bool ContainsHostedVisuals(IReadOnlyList<StyledChar> chars)
        {
            for (var index = 0; index < chars.Count; index++)
            {
                if (chars[index].HostedChild != null)
                {
                    Log.Debug("[DocumentLayoutEngine] ContainsHostedVisuals returning true at index={Index}", index);
                    return true;
                }
            }

            Log.Debug("[DocumentLayoutEngine] ContainsHostedVisuals returning false, chars.Count={CharsCount}", chars.Count);
            return false;
        }

        private static float MeasureSegment(IReadOnlyList<StyledChar> chars, int start, int length, UiTypography typography)
        {
            Log.Debug("[DocumentLayoutEngine] MeasureSegment called with start={Start}, length={Length}", start, length);
            var total = 0f;
            for (var index = 0; index < length; index++)
            {
                total += MeasureChar(chars[start + index], typography);
            }

            Log.Debug("[DocumentLayoutEngine] MeasureSegment returning total={Total}", total);
            return total;
        }

        private static float MeasureChar(StyledChar value, UiTypography typography)
        {
            if (value.WidthOverride > 0f)
            {
                Log.Debug("[DocumentLayoutEngine] MeasureChar using WidthOverride={WidthOverride}", value.WidthOverride);
                return value.WidthOverride;
            }

            var character = value.Character == '\0' || value.Character == '\uFFFC'
                ? ' '
                : value.Character;
            var result = UiTextRenderer.MeasureWidth(typography, character.ToString(), ToStyleOverride(value.Style));
            Log.Debug("[DocumentLayoutEngine] MeasureChar char={Character}, result={Result}", character, result);
            return result;
        }

        private static float ResolveLineHeight(IReadOnlyList<StyledChar> chars, int start, int length, float defaultLineHeight)
        {
            Log.Debug("[DocumentLayoutEngine] ResolveLineHeight called with start={Start}, length={Length}, defaultLineHeight={DefaultLineHeight}", start, length, defaultLineHeight);
            var lineHeight = defaultLineHeight;
            for (var index = 0; index < length; index++)
            {
                lineHeight = Math.Max(lineHeight, chars[start + index].HeightOverride);
            }

            var result = Math.Max(defaultLineHeight, lineHeight);
            Log.Debug("[DocumentLayoutEngine] ResolveLineHeight returning result={Result}", result);
            return result;
        }

        private static List<StyledLine> BuildStyledLines(
            IReadOnlyList<StyledChar> chars,
            float availableWidth,
            TextWrapping wrapping,
            float defaultLineHeight,
            UiTypography typography)
        {
            Log.Debug("[DocumentLayoutEngine] BuildStyledLines called with chars.Count={CharsCount}, availableWidth={AvailableWidth}, wrapping={Wrapping}, defaultLineHeight={DefaultLineHeight}",
                chars.Count, availableWidth, wrapping, defaultLineHeight);
            var lines = new List<StyledLine>();
            if (chars.Count == 0)
            {
                lines.Add(new StyledLine(0, 0, 0f, defaultLineHeight));
                Log.Debug("[DocumentLayoutEngine] BuildStyledLines early return empty chars, added StyledLine(0, 0, 0, {DefaultLineHeight})", defaultLineHeight);
                return lines;
            }

            var start = 0;
            while (start <= chars.Count)
            {
                var end = start;
                while (end < chars.Count && chars[end].Character != '\n')
                {
                    end++;
                }

                var logicalLength = end - start;
                if (wrapping == TextWrapping.NoWrap || float.IsInfinity(availableWidth) || availableWidth <= 0f)
                {
                    var width = MeasureSegment(chars, start, logicalLength, typography);
                    var height = ResolveLineHeight(chars, start, logicalLength, defaultLineHeight);
                    lines.Add(new StyledLine(start, logicalLength, width, height));
                    Log.Debug("[DocumentLayoutEngine] BuildStyledLines added unwrapped line: start={Start}, logicalLength={LogicalLength}, width={Width}, height={Height}",
                        start, logicalLength, width, height);
                }
                else
                {
                    LayoutStyledLogicalLine(chars, start, logicalLength, typography, availableWidth, defaultLineHeight, lines);
                }

                if (end >= chars.Count)
                {
                    Log.Debug("[DocumentLayoutEngine] BuildStyledLines end={End} >= chars.Count={CharsCount}, breaking", end, chars.Count);
                    break;
                }

                start = end + 1;
                if (start == chars.Count)
                {
                    lines.Add(new StyledLine(start, 0, 0f, defaultLineHeight));
                    Log.Debug("[DocumentLayoutEngine] BuildStyledLines added empty line at start={Start}, breaking", start);
                    break;
                }
            }

            Log.Debug("[DocumentLayoutEngine] BuildStyledLines completed: {LineCount} lines", lines.Count);
            return lines;
        }

        private static void LayoutStyledLogicalLine(
            IReadOnlyList<StyledChar> chars,
            int start,
            int length,
            UiTypography typography,
            float availableWidth,
            float defaultLineHeight,
            List<StyledLine> lines)
        {
            Log.Debug("[DocumentLayoutEngine] LayoutStyledLogicalLine called with start={Start}, length={Length}, availableWidth={AvailableWidth}", start, length, availableWidth);
            if (length == 0)
            {
                lines.Add(new StyledLine(start, 0, 0f, defaultLineHeight));
                Log.Debug("[DocumentLayoutEngine] LayoutStyledLogicalLine early return length == 0");
                return;
            }

            var initialLineCount = lines.Count;
            var lineStart = start;
            var lineLength = 0;
            var lineWidth = 0f;
            var lineHeight = defaultLineHeight;
            var index = start;
            var end = start + length;
            while (index < end)
            {
                var tokenStart = index;
                var tokenIsWhitespace = char.IsWhiteSpace(chars[index].Character) && chars[index].Character != '\uFFFC';
                index++;
                while (index < end && (char.IsWhiteSpace(chars[index].Character) && chars[index].Character != '\uFFFC') == tokenIsWhitespace)
                {
                    index++;
                }

                var tokenLength = index - tokenStart;
                if (tokenLength == 0)
                {
                    continue;
                }

                var tokenWidth = MeasureSegment(chars, tokenStart, tokenLength, typography);
                var tokenHeight = ResolveLineHeight(chars, tokenStart, tokenLength, defaultLineHeight);
                if ((lineWidth + tokenWidth) <= availableWidth)
                {
                    if (lineLength == 0)
                    {
                        lineStart = tokenStart;
                    }

                    lineLength += tokenLength;
                    lineWidth += tokenWidth;
                    lineHeight = Math.Max(lineHeight, tokenHeight);
                    Log.Debug("[DocumentLayoutEngine] LayoutStyledLogicalLine appended token: tokenLength={TokenLength}, tokenWidth={TokenWidth}, lineLength={LineLength}, lineWidth={LineWidth}",
                        tokenLength, tokenWidth, lineLength, lineWidth);
                    continue;
                }

                if (lineLength > 0)
                {
                    lines.Add(new StyledLine(lineStart, lineLength, lineWidth, lineHeight));
                    Log.Debug("[DocumentLayoutEngine] LayoutStyledLogicalLine flushed line: lineStart={LineStart}, lineLength={LineLength}, lineWidth={LineWidth}, lineHeight={LineHeight}",
                        lineStart, lineLength, lineWidth, lineHeight);
                    lineStart = tokenStart;
                    lineLength = 0;
                    lineWidth = 0f;
                    lineHeight = defaultLineHeight;
                    index = tokenStart;
                    continue;
                }

                Log.Debug("[DocumentLayoutEngine] LayoutStyledLogicalLine handling overflow token: tokenLength={TokenLength}, availableWidth={AvailableWidth}", tokenLength, availableWidth);
                var remainingStart = tokenStart;
                var remainingLength = tokenLength;
                while (remainingLength > 0)
                {
                    var fitLength = FindLongestFittingStyledSegmentLength(chars, remainingStart, remainingLength, typography, availableWidth);
                    if (fitLength <= 0)
                    {
                        fitLength = 1;
                    }

                    var fitWidth = MeasureSegment(chars, remainingStart, fitLength, typography);
                    var fitHeight = ResolveLineHeight(chars, remainingStart, fitLength, defaultLineHeight);
                    lines.Add(new StyledLine(remainingStart, fitLength, fitWidth, fitHeight));
                    remainingStart += fitLength;
                    remainingLength -= fitLength;
                }
            }

            if (lineLength > 0 || lines.Count == initialLineCount)
            {
                lines.Add(new StyledLine(lineStart, lineLength, lineWidth, lineHeight));
                Log.Debug("[DocumentLayoutEngine] LayoutStyledLogicalLine final flush: lineStart={LineStart}, lineLength={LineLength}, lineWidth={LineWidth}, lineHeight={LineHeight}",
                    lineStart, lineLength, lineWidth, lineHeight);
            }
        }

        private static int FindLongestFittingStyledSegmentLength(
            IReadOnlyList<StyledChar> chars,
            int start,
            int length,
            UiTypography typography,
            float availableWidth)
        {
            Log.Debug("[DocumentLayoutEngine] FindLongestFittingStyledSegmentLength called with start={Start}, length={Length}, availableWidth={AvailableWidth}", start, length, availableWidth);
            var width = 0f;
            var fitLength = 0;
            for (var index = 0; index < length; index++)
            {
                width += MeasureChar(chars[start + index], typography);
                if (width > availableWidth)
                {
                    Log.Debug("[DocumentLayoutEngine] FindLongestFittingStyledSegmentLength breaking at index={Index}, width={Width} > availableWidth={AvailableWidth}, fitLength={FitLength}",
                        index, width, availableWidth, fitLength);
                    break;
                }

                fitLength++;
            }

            Log.Debug("[DocumentLayoutEngine] FindLongestFittingStyledSegmentLength returning fitLength={FitLength}", fitLength);
            return fitLength;
        }

        private static string BuildText(IReadOnlyList<StyledChar> chars, int start, int length)
        {
            Log.Debug("[DocumentLayoutEngine] BuildText called with start={Start}, length={Length}", start, length);
            if (length <= 0)
            {
                Log.Debug("[DocumentLayoutEngine] BuildText early return string.Empty");
                return string.Empty;
            }

            var buffer = new char[length];
            for (var i = 0; i < length; i++)
            {
                var value = chars[start + i].Character;
                buffer[i] = value == '\0' ? ' ' : value;
            }

            var result = new string(buffer);
            Log.Debug("[DocumentLayoutEngine] BuildText returning \"{Result}\"", result);
            return result;
        }

        private static string BuildPlainText(IReadOnlyList<StyledChar> chars)
        {
            Log.Debug("[DocumentLayoutEngine] BuildPlainText called with chars.Count={CharsCount}", chars.Count);
            if (chars.Count == 0)
            {
                Log.Debug("[DocumentLayoutEngine] BuildPlainText early return string.Empty");
                return string.Empty;
            }

            var buffer = new char[chars.Count];
            for (var i = 0; i < chars.Count; i++)
            {
                var value = chars[i].Character;
                buffer[i] = value == '\0' ? ' ' : value;
            }

            var result = new string(buffer);
            Log.Debug("[DocumentLayoutEngine] BuildPlainText returning \"{Result}\"", result);
            return result;
        }

        private static int CountParagraphs(FlowDocument document)
        {
            Log.Debug("[DocumentLayoutEngine] CountParagraphs called");
            var count = 0;
            foreach (var _ in FlowDocumentPlainText.EnumerateParagraphs(document))
            {
                count++;
            }

            Log.Debug("[DocumentLayoutEngine] CountParagraphs returning {Count}", count);
            return Math.Max(1, count);
        }

        private static void AppendInlineStyledText(Inline inline, DocumentLayoutStyle style, List<StyledChar> buffer)
        {
            Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText called with inline type={InlineType}, buffer.Count={BufferCount}", inline.GetType().Name, buffer.Count);
            switch (inline)
            {
                case Run run:
                    if (run.Text.Length == 0)
                    {
                        Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText early return: run.Text.Length == 0");
                        return;
                    }

                    var runStyle = run.Foreground.HasValue
                        ? style with { ForegroundOverride = run.Foreground.Value }
                        : style;
                    foreach (var character in run.Text)
                    {
                        buffer.Add(new StyledChar(character, runStyle, null, 0f, 0f));
                    }
                    Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText Run added {CharCount} chars, runStyle.IsBold={IsBold}, runStyle.IsItalic={IsItalic}",
                        run.Text.Length, runStyle.IsBold, runStyle.IsItalic);

                    break;
                case LineBreak:
                    buffer.Add(new StyledChar('\n', style, null, 0f, 0f));
                    Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText LineBreak added");
                    break;
                case Bold bold:
                    Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText Bold recursing with IsBold=true");
                    AppendSpanStyledText(bold, style with { IsBold = true }, buffer);
                    break;
                case Italic italic:
                    Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText Italic recursing with IsItalic=true");
                    AppendSpanStyledText(italic, style with { IsItalic = true }, buffer);
                    break;
                case Underline underline:
                    Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText Underline recursing with IsUnderline=true");
                    AppendSpanStyledText(underline, style with { IsUnderline = true }, buffer);
                    break;
                case Hyperlink hyperlink:
                    var hyperlinkForeground = style.ForegroundOverride;
                    if (hyperlink.GetValueSource(Hyperlink.ForegroundProperty) != DependencyPropertyValueSource.Default)
                    {
                        hyperlinkForeground = hyperlink.Foreground;
                    }

                    var hyperlinkUnderline = true;
                    if (hyperlink.GetValueSource(Hyperlink.TextDecorationsProperty) != DependencyPropertyValueSource.Default)
                    {
                        hyperlinkUnderline = ContainsUnderlineDecoration(hyperlink.TextDecorations);
                    }

                    Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText Hyperlink recursing with IsHyperlink=true, hyperlinkUnderline={HyperlinkUnderline}",
                        hyperlinkUnderline);
                    AppendSpanStyledText(
                        hyperlink,
                        style with
                        {
                            IsHyperlink = true,
                            IsUnderline = hyperlinkUnderline,
                            ForegroundOverride = hyperlinkForeground
                        },
                        buffer);
                    break;
                case Span span:
                    Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText Span recursing");
                    AppendSpanStyledText(span, style, buffer);
                    break;
                case InlineUIContainer inlineUiContainer:
                    buffer.Add(new StyledChar('\uFFFC', style, inlineUiContainer.Child, 0f, 0f));
                    Log.Debug("[DocumentLayoutEngine] AppendInlineStyledText InlineUIContainer added U+FFFC, HasChild={HasChild}", inlineUiContainer.Child != null);
                    break;
            }
        }

        private static void AppendSpanStyledText(Span span, DocumentLayoutStyle style, List<StyledChar> buffer)
        {
            Log.Debug("[DocumentLayoutEngine] AppendSpanStyledText called with span type={SpanType}, span.Inlines.Count={InlinesCount}, buffer.Count={BufferCount}",
                span.GetType().Name, span.Inlines.Count, buffer.Count);
            foreach (var inline in span.Inlines)
            {
                AppendInlineStyledText(inline, style, buffer);
            }
        }

        private static bool ContainsUnderlineDecoration(string? decorations)
        {
            Log.Debug("[DocumentLayoutEngine] ContainsUnderlineDecoration called with decorations={Decorations}", decorations ?? "(null)");
            if (string.IsNullOrWhiteSpace(decorations))
            {
                Log.Debug("[DocumentLayoutEngine] ContainsUnderlineDecoration returning false: decorations is null/empty");
                return false;
            }

            var parts = decorations.Split(new[] { ',', ';', '|' }, StringSplitOptions.RemoveEmptyEntries);
            for (var i = 0; i < parts.Length; i++)
            {
                if (string.Equals(parts[i].Trim(), "Underline", StringComparison.OrdinalIgnoreCase))
                {
                    Log.Debug("[DocumentLayoutEngine] ContainsUnderlineDecoration returning true: found \"Underline\" at index {Index}", i);
                    return true;
                }
            }

            Log.Debug("[DocumentLayoutEngine] ContainsUnderlineDecoration returning false: no \"Underline\" found");
            return false;
        }

        private static UiTextStyleOverride ToStyleOverride(DocumentLayoutStyle style)
        {
            Log.Debug("[DocumentLayoutEngine] ToStyleOverride called with IsBold={IsBold}, IsItalic={IsItalic}", style.IsBold, style.IsItalic);
            var value = UiTextStyleOverride.None;
            if (style.IsBold)
            {
                value |= UiTextStyleOverride.Bold;
            }

            if (style.IsItalic)
            {
                value |= UiTextStyleOverride.Italic;
            }

            Log.Debug("[DocumentLayoutEngine] ToStyleOverride returning {Value}", value);
            return value;
        }

        private static List<TableCellPlacement> BuildTablePlacements(Table table)
        {
            Log.Debug("[DocumentLayoutEngine] BuildTablePlacements called");
            var placements = new List<TableCellPlacement>();
            var openRowSpans = new Dictionary<int, int>();
            var globalRow = 0;
            foreach (var group in table.RowGroups)
            {
                Log.Debug("[DocumentLayoutEngine] BuildTablePlacements processing RowGroup, Rows.Count={RowsCount}", group.Rows.Count);
                foreach (var row in group.Rows)
                {
                    var keys = new List<int>(openRowSpans.Keys);
                    for (var i = 0; i < keys.Count; i++)
                    {
                        var key = keys[i];
                        openRowSpans[key] = Math.Max(0, openRowSpans[key] - 1);
                    }

                    var cellIndex = 0;
                    var column = 0;
                    foreach (var cell in row.Cells)
                    {
                        while (openRowSpans.TryGetValue(column, out var remaining) && remaining > 0)
                        {
                            column++;
                        }

                        var rowSpan = Math.Max(1, cell.RowSpan);
                        var columnSpan = Math.Max(1, cell.ColumnSpan);
                        placements.Add(new TableCellPlacement(globalRow, cellIndex, column, rowSpan, columnSpan, cell));
                        for (var span = 0; span < columnSpan; span++)
                        {
                            openRowSpans[column + span] = Math.Max(openRowSpans.GetValueOrDefault(column + span), rowSpan - 1);
                        }

                        column += columnSpan;
                        cellIndex++;
                    }

                    globalRow++;
                }
            }

            Log.Debug("[DocumentLayoutEngine] BuildTablePlacements returning {PlacementCount} placements", placements.Count);
            return placements;
        }

        private float[] BuildColumnWidths(IReadOnlyList<TableCellPlacement> placements, int columnCount, float availableWidth)
        {
            Log.Debug("[DocumentLayoutEngine] BuildColumnWidths called with columnCount={ColumnCount}, availableWidth={AvailableWidth}", columnCount, availableWidth);
            var widths = new float[columnCount];
            for (var i = 0; i < widths.Length; i++)
            {
                widths[i] = 48f;
            }

            foreach (var placement in placements)
            {
                var desired = MeasureCellDesiredWidth(placement.Cell) + (_settings.TableCellPadding * 2f);
                if (placement.ColumnSpan == 1)
                {
                    widths[placement.StartColumn] = Math.Max(widths[placement.StartColumn], desired);
                    Log.Debug("[DocumentLayoutEngine] BuildColumnWidths placement Cell[{CellIndex}] Column[{StartColumn}]: desired={Desired}, new width={Width}",
                        placement.CellIndex, placement.StartColumn, desired, widths[placement.StartColumn]);
                    continue;
                }

                var slice = Math.Max(1f, desired / placement.ColumnSpan);
                for (var col = placement.StartColumn; col < placement.StartColumn + placement.ColumnSpan; col++)
                {
                    widths[col] = Math.Max(widths[col], slice);
                }
                Log.Debug("[DocumentLayoutEngine] BuildColumnWidths placement Cell[{CellIndex}] spans {ColumnSpan} cols: slice={Slice}", placement.CellIndex, placement.ColumnSpan, slice);
            }

            if (!float.IsInfinity(availableWidth) && availableWidth > 0f)
            {
                var total = 0f;
                for (var i = 0; i < widths.Length; i++)
                {
                    total += widths[i];
                }

                if (total > availableWidth)
                {
                    var scale = availableWidth / total;
                    for (var i = 0; i < widths.Length; i++)
                    {
                        widths[i] = Math.Max(20f, widths[i] * scale);
                    }
                    Log.Warning("[DocumentLayoutEngine] BuildColumnWidths total={Total} > availableWidth={AvailableWidth}, scaled by {Scale}", total, availableWidth, scale);
                }
            }

            Log.Debug("[DocumentLayoutEngine] BuildColumnWidths returning widths with first={First}, last={Last}", widths[0], widths[widths.Length - 1]);
            return widths;
        }

        private float[] BuildRowHeights(IReadOnlyList<TableCellPlacement> placements, float[] columnWidths)
        {
            Log.Debug("[DocumentLayoutEngine] BuildRowHeights called with columnWidths.Length={ColumnWidthsLength}", columnWidths.Length);
            var rowCount = 0;
            foreach (var placement in placements)
            {
                rowCount = Math.Max(rowCount, placement.RowIndex + placement.RowSpan);
            }

            var heights = new float[Math.Max(1, rowCount)];
            for (var i = 0; i < heights.Length; i++)
            {
                heights[i] = _settings.LineHeight + (_settings.TableCellPadding * 2f);
            }

            foreach (var placement in placements)
            {
                var spanWidth = GetSpanWidth(columnWidths, placement.StartColumn, placement.ColumnSpan);
                var textWidth = Math.Max(1f, spanWidth - (_settings.TableCellPadding * 2f));
                var desired = MeasureCellDesiredHeight(placement.Cell, textWidth) + (_settings.TableCellPadding * 2f);
                var slice = desired / placement.RowSpan;
                for (var row = placement.RowIndex; row < placement.RowIndex + placement.RowSpan && row < heights.Length; row++)
                {
                    heights[row] = Math.Max(heights[row], slice);
                }
                Log.Debug("[DocumentLayoutEngine] BuildRowHeights placement Row[{RowIndex}], Cell[{CellIndex}]: spanWidth={SpanWidth}, desired={Desired}, slice={Slice}",
                    placement.RowIndex, placement.CellIndex, spanWidth, desired, slice);
            }

            Log.Debug("[DocumentLayoutEngine] BuildRowHeights returning heights.Length={HeightsLength}", heights.Length);
            return heights;
        }

        private static float[] BuildRowOffsets(float[] rowHeights, float startY)
        {
            Log.Debug("[DocumentLayoutEngine] BuildRowOffsets called with rowHeights.Length={RowHeightsLength}, startY={StartY}", rowHeights.Length, startY);
            var offsets = new float[rowHeights.Length + 1];
            offsets[0] = startY;
            for (var i = 0; i < rowHeights.Length; i++)
            {
                offsets[i + 1] = offsets[i] + rowHeights[i];
            }

            Log.Debug("[DocumentLayoutEngine] BuildRowOffsets returning offsets with last={Last}", offsets[offsets.Length - 1]);
            return offsets;
        }

        private static float[] BuildColumnOffsets(float[] columnWidths, float startX)
        {
            Log.Debug("[DocumentLayoutEngine] BuildColumnOffsets called with columnWidths.Length={ColumnWidthsLength}, startX={StartX}", columnWidths.Length, startX);
            var offsets = new float[columnWidths.Length + 1];
            offsets[0] = startX;
            for (var i = 0; i < columnWidths.Length; i++)
            {
                offsets[i + 1] = offsets[i] + columnWidths[i];
            }

            Log.Debug("[DocumentLayoutEngine] BuildColumnOffsets returning offsets with last={Last}", offsets[offsets.Length - 1]);
            return offsets;
        }

        private static float GetSpanWidth(float[] widths, int start, int span)
        {
            Log.Debug("[DocumentLayoutEngine] GetSpanWidth called with start={Start}, span={Span}, widths.Length={WidthsLength}", start, span, widths.Length);
            var total = 0f;
            for (var i = start; i < start + span && i < widths.Length; i++)
            {
                total += widths[i];
            }

            Log.Debug("[DocumentLayoutEngine] GetSpanWidth returning {Total}", total);
            return total;
        }

        private static float GetSpanHeight(float[] heights, int start, int span)
        {
            Log.Debug("[DocumentLayoutEngine] GetSpanHeight called with start={Start}, span={Span}, heights.Length={HeightsLength}", start, span, heights.Length);
            var total = 0f;
            for (var i = start; i < start + span && i < heights.Length; i++)
            {
                total += heights[i];
            }

            Log.Debug("[DocumentLayoutEngine] GetSpanHeight returning {Total}", total);
            return total;
        }

        private float MeasureCellDesiredWidth(TableCell cell)
        {
            Log.Debug("[DocumentLayoutEngine] MeasureCellDesiredWidth called");
            var maxWidth = 40f;
            foreach (var paragraph in FlowDocumentPlainTextExtensions.EnumerateParagraphs(cell))
            {
                var text = FlowDocumentPlainText.GetInlineText(paragraph.Inlines);
                maxWidth = Math.Max(maxWidth, UiTextRenderer.MeasureWidth(_settings.Typography, text));
            }

            Log.Debug("[DocumentLayoutEngine] MeasureCellDesiredWidth returning {MaxWidth}", maxWidth);
            return maxWidth;
        }

        private float MeasureCellDesiredHeight(TableCell cell, float width)
        {
            Log.Debug("[DocumentLayoutEngine] MeasureCellDesiredHeight called with width={Width}", width);
            var total = 0f;
            var any = false;
            foreach (var paragraph in FlowDocumentPlainTextExtensions.EnumerateParagraphs(cell))
            {
                var text = FlowDocumentPlainText.GetInlineText(paragraph.Inlines);
                var layout = TextLayout.Layout(text, _settings.Typography, width, _settings.Wrapping);
                total += Math.Max(_settings.LineHeight, layout.Lines.Count * _settings.LineHeight);
                any = true;
            }

            if (!any)
            {
                total = _settings.LineHeight;
                Log.Debug("[DocumentLayoutEngine] MeasureCellDesiredHeight no paragraphs, using LineHeight={LineHeight}", total);
            }

            Log.Debug("[DocumentLayoutEngine] MeasureCellDesiredHeight returning {Total}", total);
            return total;
        }

        private readonly record struct StyledChar(
            char Character,
            DocumentLayoutStyle Style,
            UIElement? HostedChild,
            float WidthOverride,
            float HeightOverride);

        private readonly record struct StyledLine(int Start, int Length, float Width, float Height);

        private readonly record struct TableCellPlacement(int RowIndex, int CellIndex, int StartColumn, int RowSpan, int ColumnSpan, TableCell Cell);
    }
}

public sealed class DocumentViewportLayoutCache
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentViewportLayoutCache>();

    private CacheKey _key;
    private DocumentLayoutResult? _result;

    public bool TryGet(in CacheKey key, out DocumentLayoutResult result)
    {
        Log.Debug("[DocumentViewportLayoutCache] TryGet called with key.DocumentSignature={DocumentSignature}, key.Width={Width}, key.Wrapping={Wrapping}",
            key.DocumentSignature, key.Width, key.Wrapping);
        if (_result != null && _key.Equals(key))
        {
            result = _result;
            Log.Debug("[DocumentViewportLayoutCache] TryGet cache hit, returning result with {LineCount} lines", result.Lines.Count);
            return true;
        }

        result = DocumentLayoutResult.Empty;
        Log.Debug("[DocumentViewportLayoutCache] TryGet cache miss");
        return false;
    }

    public void Store(in CacheKey key, DocumentLayoutResult result)
    {
        Log.Debug("[DocumentViewportLayoutCache] Store called with key.DocumentSignature={DocumentSignature}, result.Lines.Count={LinesCount}",
            key.DocumentSignature, result.Lines.Count);
        _key = key;
        _result = result;
    }

    public void Invalidate()
    {
        Log.Debug("[DocumentViewportLayoutCache] Invalidate called");
        _result = null;
        Log.Debug("[DocumentViewportLayoutCache] Invalidate completed");
    }

    public readonly record struct CacheKey(
        int DocumentSignature,
        float Width,
        TextWrapping Wrapping,
        int FontIdentity,
        float LineHeight,
        Color Foreground);
}

internal static class FlowDocumentPlainTextExtensions
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(FlowDocumentPlainTextExtensions));

    internal static IEnumerable<Paragraph> EnumerateParagraphs(TableCell cell)
    {
        Log.Debug("[FlowDocumentPlainTextExtensions] EnumerateParagraphs(TableCell) called");
        foreach (var block in cell.Blocks)
        {
            foreach (var paragraph in EnumerateParagraphs(block))
            {
                yield return paragraph;
            }
        }
    }

    private static IEnumerable<Paragraph> EnumerateParagraphs(Block block)
    {
        Log.Debug("[FlowDocumentPlainTextExtensions] EnumerateParagraphs(Block) called with block type={BlockType}", block.GetType().Name);
        switch (block)
        {
            case Paragraph paragraph:
                Log.Debug("[FlowDocumentPlainTextExtensions] EnumerateParagraphs found Paragraph");
                yield return paragraph;
                yield break;
            case Section section:
                Log.Debug("[FlowDocumentPlainTextExtensions] EnumerateParagraphs recursing into Section, Blocks.Count={BlocksCount}", section.Blocks.Count);
                foreach (var nested in section.Blocks)
                {
                    foreach (var paragraph in EnumerateParagraphs(nested))
                    {
                        yield return paragraph;
                    }
                }

                yield break;
            case List list:
                Log.Debug("[FlowDocumentPlainTextExtensions] EnumerateParagraphs processing List, Items.Count={ItemsCount}", list.Items.Count);
                foreach (var item in list.Items)
                {
                    foreach (var nested in item.Blocks)
                    {
                        foreach (var paragraph in EnumerateParagraphs(nested))
                        {
                            yield return paragraph;
                        }
                    }
                }

                yield break;
            case Table table:
                Log.Debug("[FlowDocumentPlainTextExtensions] EnumerateParagraphs processing Table, RowGroups.Count={RowGroupsCount}", table.RowGroups.Count);
                foreach (var group in table.RowGroups)
                {
                    foreach (var row in group.Rows)
                    {
                        foreach (var cell in row.Cells)
                        {
                            foreach (var paragraph in EnumerateParagraphs(cell))
                            {
                                yield return paragraph;
                            }
                        }
                    }
                }

                yield break;
        }
    }
}
