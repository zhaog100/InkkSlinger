using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class DocumentViewportController
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(DocumentViewportController));

    internal readonly record struct ParagraphSelectionEntry(Paragraph Paragraph, int StartOffset, int EndOffset);

    public static void ClampOffsets(
        ref float horizontalOffset,
        ref float verticalOffset,
        DocumentLayoutResult layout,
        float viewportWidth,
        float viewportHeight)
    {
        Log.Debug("[DocumentViewportController] ClampOffsets entry: horizontalOffset={HorizontalOffset}, verticalOffset={VerticalOffset}, layout={Layout}, viewportWidth={ViewportWidth}, viewportHeight={ViewportHeight}",
            horizontalOffset, verticalOffset, layout, viewportWidth, viewportHeight);

        var maxHorizontal = Math.Max(0f, layout.ContentWidth - Math.Max(0f, viewportWidth));
        var maxVertical = Math.Max(0f, layout.ContentHeight - Math.Max(0f, viewportHeight));
        Log.Debug("[DocumentViewportController] ClampOffsets computed bounds: maxHorizontal={MaxHorizontal}, maxVertical={MaxVertical}",
            maxHorizontal, maxVertical);

        horizontalOffset = Math.Clamp(horizontalOffset, 0f, maxHorizontal);
        verticalOffset = Math.Clamp(verticalOffset, 0f, maxVertical);

        Log.Debug("[DocumentViewportController] ClampOffsets exit: horizontalOffset={HorizontalOffset}, verticalOffset={VerticalOffset}",
            horizontalOffset, verticalOffset);
    }

    public static int HitTestDocumentOffset(
        DocumentLayoutResult layout,
        Vector2 pointerPosition,
        LayoutRect textRect,
        float horizontalOffset,
        float verticalOffset,
        float zoomScale)
    {
        Log.Debug("[DocumentViewportController] HitTestDocumentOffset entry: layout={Layout}, pointerPosition={PointerPosition}, textRect={TextRect}, horizontalOffset={HorizontalOffset}, verticalOffset={VerticalOffset}, zoomScale={ZoomScale}",
            layout, pointerPosition, textRect, horizontalOffset, verticalOffset, zoomScale);

        if (layout.Lines.Count == 0)
        {
            Log.Debug("[DocumentViewportController] HitTestDocumentOffset early return 0: layout has no lines");
            return 0;
        }

        var localX = ((pointerPosition.X - textRect.X) + horizontalOffset) / zoomScale;
        var localY = ((pointerPosition.Y - textRect.Y) + verticalOffset) / zoomScale;
        Log.Debug("[DocumentViewportController] HitTestDocumentOffset computed local position: localX={LocalX}, localY={LocalY}", localX, localY);

        var result = layout.HitTestOffset(new Vector2(localX, localY));
        Log.Debug("[DocumentViewportController] HitTestDocumentOffset exit: result={Result}", result);
        return result;
    }

    public static DocumentPageMap BuildPageMap(DocumentLayoutResult layout, float viewportHeight, float zoomScale)
    {
        Log.Debug("[DocumentViewportController] BuildPageMap entry: layout={Layout}, viewportHeight={ViewportHeight}, zoomScale={ZoomScale}",
            layout, viewportHeight, zoomScale);

        var unscaledViewportHeight = viewportHeight <= 0f ? 0f : viewportHeight / zoomScale;
        Log.Debug("[DocumentViewportController] BuildPageMap computed unscaledViewportHeight={UnscaledViewportHeight}", unscaledViewportHeight);

        var result = DocumentPageMap.Build(layout, unscaledViewportHeight);
        Log.Debug("[DocumentViewportController] BuildPageMap exit: result={Result}", result);
        return result;
    }

    public static Hyperlink? ResolveHyperlinkAtOffset(FlowDocument document, int offset)
    {
        Log.Debug("[DocumentViewportController] ResolveHyperlinkAtOffset entry: document={Document}, offset={Offset}", document, offset);

        var paragraphs = CollectParagraphEntries(document);
        Log.Debug("[DocumentViewportController] ResolveHyperlinkAtOffset collected paragraphs: count={Count}", paragraphs.Count);

        for (var i = 0; i < paragraphs.Count; i++)
        {
            Log.Debug("[DocumentViewportController] ResolveHyperlinkAtOffset loop iteration: i={I}, StartOffset={StartOffset}, EndOffset={EndOffset}",
                i, paragraphs[i].StartOffset, paragraphs[i].EndOffset);

            if (offset < paragraphs[i].StartOffset || offset > paragraphs[i].EndOffset)
            {
                Log.Debug("[DocumentViewportController] ResolveHyperlinkAtOffset offset outside range, continuing: offset={Offset}", offset);
                continue;
            }

            var localOffset = Math.Clamp(offset - paragraphs[i].StartOffset, 0, Math.Max(0, paragraphs[i].EndOffset - paragraphs[i].StartOffset));
            Log.Debug("[DocumentViewportController] ResolveHyperlinkAtOffset computed localOffset={LocalOffset}", localOffset);

            var hyperlink = ResolveHyperlinkWithinInlines(paragraphs[i].Paragraph.Inlines, localOffset);
            if (hyperlink != null)
            {
                Log.Information("[DocumentViewportController] ResolveHyperlinkAtOffset found hyperlink: NavigateUri={NavigateUri}, Command={Command}",
                    hyperlink.NavigateUri, hyperlink.Command);
                return hyperlink;
            }
        }

        Log.Debug("[DocumentViewportController] ResolveHyperlinkAtOffset no hyperlink found, returning null");
        return null;
    }

    public static List<ParagraphSelectionEntry> CollectParagraphEntries(FlowDocument document)
    {
        Log.Debug("[DocumentViewportController] CollectParagraphEntries entry: document={Document}", document);

        var entries = new List<ParagraphSelectionEntry>();
        Log.Debug("[DocumentViewportController] CollectParagraphEntries created entries list");

        var runningOffset = 0;
        Log.Debug("[DocumentViewportController] CollectParagraphEntries initialized runningOffset={RunningOffset}", runningOffset);

        var paragraphs = new List<Paragraph>(FlowDocumentPlainText.EnumerateParagraphs(document));
        Log.Debug("[DocumentViewportController] CollectParagraphEntries enumerated paragraphs: count={Count}", paragraphs.Count);

        for (var i = 0; i < paragraphs.Count; i++)
        {
            var paragraph = paragraphs[i];
            Log.Debug("[DocumentViewportController] CollectParagraphEntries loop: i={I}, paragraph={Paragraph}", i, paragraph);

            var length = GetParagraphLogicalLength(paragraph);
            Log.Debug("[DocumentViewportController] CollectParagraphEntries computed paragraph length: length={Length}", length);

            entries.Add(new ParagraphSelectionEntry(paragraph, runningOffset, runningOffset + length));
            Log.Debug("[DocumentViewportController] CollectParagraphEntries added entry: StartOffset={StartOffset}, EndOffset={EndOffset}",
                runningOffset, runningOffset + length);

            runningOffset += length;
            Log.Debug("[DocumentViewportController] CollectParagraphEntries updated runningOffset={RunningOffset}", runningOffset);

            if (i < paragraphs.Count - 1)
            {
                Log.Debug("[DocumentViewportController] CollectParagraphEntries adding 1 for paragraph separator");
                runningOffset += 1;
            }
        }

        Log.Debug("[DocumentViewportController] CollectParagraphEntries exit: entries.Count={Count}", entries.Count);
        return entries;
    }

    public static IEnumerable<Hyperlink> EnumerateHyperlinks(FlowDocument document)
    {
        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(FlowDocument) entry: document={Document}", document);
        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(FlowDocument) document.Blocks.Count={Count}", document.Blocks.Count);

        for (var i = 0; i < document.Blocks.Count; i++)
        {
            Log.Debug("[DocumentViewportController] EnumerateHyperlinks(FlowDocument) loop: i={I}, block={Block}", i, document.Blocks[i]);

            foreach (var hyperlink in EnumerateHyperlinks(document.Blocks[i]))
            {
                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(FlowDocument) yielding hyperlink: {Hyperlink}", hyperlink);
                yield return hyperlink;
            }
        }

        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(FlowDocument) exit");
    }

    private static Hyperlink? ResolveHyperlinkWithinInlines(IEnumerable<Inline> inlines, int localOffset)
    {
        Log.Debug("[DocumentViewportController] ResolveHyperlinkWithinInlines entry: inlines={Inlines}, localOffset={LocalOffset}", inlines, localOffset);

        var cursor = 0;
        Log.Debug("[DocumentViewportController] ResolveHyperlinkWithinInlines initialized cursor={Cursor}", cursor);

        foreach (var inline in inlines)
        {
            Log.Debug("[DocumentViewportController] ResolveHyperlinkWithinInlines foreach: inline={Inline}", inline);

            var length = GetInlineLogicalLength(inline);
            var end = cursor + length;
            Log.Debug("[DocumentViewportController] ResolveHyperlinkWithinInlines computed: length={Length}, end={End}", length, end);

            if (localOffset < cursor || localOffset > end)
            {
                Log.Debug("[DocumentViewportController] ResolveHyperlinkWithinInlines offset outside inline range, advancing cursor: localOffset={LocalOffset}, cursor={Cursor}, end={End}",
                    localOffset, cursor, end);
                cursor = end;
                continue;
            }

            if (inline is Hyperlink hyperlink &&
                (!string.IsNullOrWhiteSpace(hyperlink.NavigateUri) || hyperlink.Command != null))
            {
                Log.Information("[DocumentViewportController] ResolveHyperlinkWithinInlines found hyperlink: NavigateUri={NavigateUri}, Command={Command}",
                    hyperlink.NavigateUri, hyperlink.Command);
                return hyperlink;
            }

            if (inline is Span span)
            {
                Log.Debug("[DocumentViewportController] ResolveHyperlinkWithinInlines inline is Span, recursing with adjusted offset: adjustedOffset={AdjustedOffset}",
                    Math.Max(0, localOffset - cursor));

                var nested = ResolveHyperlinkWithinInlines(span.Inlines, Math.Max(0, localOffset - cursor));
                if (nested != null)
                {
                    Log.Information("[DocumentViewportController] ResolveHyperlinkWithinInlines found nested hyperlink: {Hyperlink}", nested);
                    return nested;
                }
            }

            cursor = end;
            Log.Debug("[DocumentViewportController] ResolveHyperlinkWithinInlines advanced cursor={Cursor}", cursor);
        }

        Log.Debug("[DocumentViewportController] ResolveHyperlinkWithinInlines no hyperlink found, returning null");
        return null;
    }

    private static int GetParagraphLogicalLength(Paragraph paragraph)
    {
        Log.Debug("[DocumentViewportController] GetParagraphLogicalLength entry: paragraph={Paragraph}", paragraph);

        var length = 0;
        Log.Debug("[DocumentViewportController] GetParagraphLogicalLength initialized length={Length}", length);

        foreach (var inline in paragraph.Inlines)
        {
            Log.Debug("[DocumentViewportController] GetParagraphLogicalLength foreach: inline={Inline}", inline);

            length += GetInlineLogicalLength(inline);
            Log.Debug("[DocumentViewportController] GetParagraphLogicalLength updated length={Length}", length);
        }

        Log.Debug("[DocumentViewportController] GetParagraphLogicalLength exit: length={Length}", length);
        return length;
    }

    private static int GetInlineLogicalLength(Inline inline)
    {
        Log.Debug("[DocumentViewportController] GetInlineLogicalLength entry: inline={Inline}", inline);

        int result;
        switch (inline)
        {
            case Run run:
                result = run.Text.Length;
                Log.Debug("[DocumentViewportController] GetInlineLogicalLength case Run: result={Result}, Text=\"{Text}\"", result, run.Text);
                break;
            case LineBreak:
                result = 1;
                Log.Debug("[DocumentViewportController] GetInlineLogicalLength case LineBreak: result={Result}", result);
                break;
            case Span span:
            {
                var total = 0;
                Log.Debug("[DocumentViewportController] GetInlineLogicalLength case Span: Inlines.Count={Count}", span.Inlines.Count);

                foreach (var nested in span.Inlines)
                {
                    Log.Debug("[DocumentViewportController] GetInlineLogicalLength case Span nested: nested={Nested}", nested);
                    total += GetInlineLogicalLength(nested);
                    Log.Debug("[DocumentViewportController] GetInlineLogicalLength case Span accumulated total={Total}", total);
                }

                result = total;
                Log.Debug("[DocumentViewportController] GetInlineLogicalLength case Span exit: result={Result}", result);
                break;
            }
            case InlineUIContainer:
                result = 1;
                Log.Debug("[DocumentViewportController] GetInlineLogicalLength case InlineUIContainer: result={Result}", result);
                break;
            default:
                result = 0;
                Log.Debug("[DocumentViewportController] GetInlineLogicalLength case default: result={Result}", result);
                break;
        }

        Log.Debug("[DocumentViewportController] GetInlineLogicalLength exit: result={Result}", result);
        return result;
    }

    private static IEnumerable<Hyperlink> EnumerateHyperlinks(Block block)
    {
        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) entry: block={Block}", block);

        switch (block)
        {
            case Paragraph paragraph:
                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) case Paragraph: Inlines.Count={Count}", paragraph.Inlines.Count);

                for (var i = 0; i < paragraph.Inlines.Count; i++)
                {
                    Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Paragraph loop: i={I}", i);

                    foreach (var hyperlink in EnumerateHyperlinks(paragraph.Inlines[i]))
                    {
                        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Paragraph yielding: {Hyperlink}", hyperlink);
                        yield return hyperlink;
                    }
                }

                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Paragraph yield break");
                yield break;
            case Section section:
                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) case Section: Blocks.Count={Count}", section.Blocks.Count);

                for (var i = 0; i < section.Blocks.Count; i++)
                {
                    Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Section loop: i={I}", i);

                    foreach (var hyperlink in EnumerateHyperlinks(section.Blocks[i]))
                    {
                        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Section yielding: {Hyperlink}", hyperlink);
                        yield return hyperlink;
                    }
                }

                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Section yield break");
                yield break;
            case InkkSlinger.List list:
                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) case List: Items.Count={Count}", list.Items.Count);

                for (var i = 0; i < list.Items.Count; i++)
                {
                    Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) List item loop: i={I}, Blocks.Count={BlocksCount}",
                        i, list.Items[i].Blocks.Count);

                    for (var j = 0; j < list.Items[i].Blocks.Count; j++)
                    {
                        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) List item block loop: j={J}", j);

                        foreach (var hyperlink in EnumerateHyperlinks(list.Items[i].Blocks[j]))
                        {
                            Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) List yielding: {Hyperlink}", hyperlink);
                            yield return hyperlink;
                        }
                    }
                }

                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) List yield break");
                yield break;
            case Table table:
                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) case Table: RowGroups.Count={Count}", table.RowGroups.Count);

                for (var i = 0; i < table.RowGroups.Count; i++)
                {
                    var rowGroup = table.RowGroups[i];
                    Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Table rowGroup loop: i={I}, Rows.Count={RowsCount}", i, rowGroup.Rows.Count);

                    for (var j = 0; j < rowGroup.Rows.Count; j++)
                    {
                        var row = rowGroup.Rows[j];
                        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Table row loop: j={J}, Cells.Count={CellsCount}", j, row.Cells.Count);

                        for (var k = 0; k < row.Cells.Count; k++)
                        {
                            var cell = row.Cells[k];
                            Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Table cell loop: k={K}, Blocks.Count={BlocksCount}", k, cell.Blocks.Count);

                            for (var m = 0; m < cell.Blocks.Count; m++)
                            {
                                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Table cell block loop: m={M}", m);

                                foreach (var hyperlink in EnumerateHyperlinks(cell.Blocks[m]))
                                {
                                    Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Table yielding: {Hyperlink}", hyperlink);
                                    yield return hyperlink;
                                }
                            }
                        }
                    }
                }

                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) Table yield break");
                yield break;
        }

        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Block) exit");
    }

    private static IEnumerable<Hyperlink> EnumerateHyperlinks(Inline inline)
    {
        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Inline) entry: inline={Inline}", inline);

        if (inline is Hyperlink hyperlink)
        {
            Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Inline) is Hyperlink, yielding: {Hyperlink}", hyperlink);
            yield return hyperlink;
        }

        if (inline is not Span span)
        {
            Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Inline) not a Span, yield break");
            yield break;
        }

        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Inline) is Span: Inlines.Count={Count}", span.Inlines.Count);

        for (var i = 0; i < span.Inlines.Count; i++)
        {
            Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Inline) Span loop: i={I}", i);

            foreach (var nested in EnumerateHyperlinks(span.Inlines[i]))
            {
                Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Inline) Span yielding nested: {Hyperlink}", nested);
                yield return nested;
            }
        }

        Log.Debug("[DocumentViewportController] EnumerateHyperlinks(Inline) exit");
    }
}