using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal readonly record struct DocumentPageEntry(
    int PageNumber,
    int StartOffset,
    int EndOffset,
    float Top,
    float Bottom);

internal sealed class DocumentPageMap
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentPageMap>();

    public static readonly DocumentPageMap Empty = new(Array.Empty<DocumentPageEntry>());

    public DocumentPageMap(IReadOnlyList<DocumentPageEntry> pages)
    {
        Pages = pages;
        Log.Debug("[DocumentPageMap] Constructed with PageCount={PageCount}", pages.Count);
    }

    public IReadOnlyList<DocumentPageEntry> Pages { get; }

    public int PageCount => Pages.Count;

    public int ResolveCurrentPageNumber(float verticalOffset)
    {
        Log.Debug("[DocumentPageMap] ResolveCurrentPageNumber called with verticalOffset={VerticalOffset}", verticalOffset);

        if (Pages.Count == 0)
        {
            Log.Debug("[DocumentPageMap] ResolveCurrentPageNumber: early return 0 (Pages is empty)");
            return 0;
        }

        var y = Math.Max(0f, verticalOffset);
        Log.Debug("[DocumentPageMap] ResolveCurrentPageNumber: clamped y={Y}, Pages.Count={PageCount}", y, Pages.Count);

        for (var i = 0; i < Pages.Count; i++)
        {
            var page = Pages[i];
            Log.Debug("[DocumentPageMap] ResolveCurrentPageNumber: checking page index={Index}, PageNumber={PageNumber}, Top={Top}, Bottom={Bottom}",
                i, page.PageNumber, page.Top, page.Bottom);

            if (y >= page.Top && y < page.Bottom)
            {
                Log.Debug("[DocumentPageMap] ResolveCurrentPageNumber: matched page PageNumber={PageNumber} for y={Y}", page.PageNumber, y);
                return page.PageNumber;
            }
        }

        var lastPageNumber = Pages[Pages.Count - 1].PageNumber;
        Log.Debug("[DocumentPageMap] ResolveCurrentPageNumber: no match found, returning last page PageNumber={LastPageNumber}", lastPageNumber);
        return lastPageNumber;
    }

    public bool TryGetPage(int pageNumber, out DocumentPageEntry page)
    {
        Log.Debug("[DocumentPageMap] TryGetPage called with pageNumber={PageNumber}, Pages.Count={PageCount}", pageNumber, Pages.Count);

        if (pageNumber <= 0 || pageNumber > Pages.Count)
        {
            Log.Debug("[DocumentPageMap] TryGetPage: early return false (pageNumber={PageNumber} out of range [1, {PageCount}])",
                pageNumber, Pages.Count);
            page = default;
            return false;
        }

        page = Pages[pageNumber - 1];
        Log.Debug("[DocumentPageMap] TryGetPage: returning true for page PageNumber={PageNumber}, StartOffset={StartOffset}, EndOffset={EndOffset}, Top={Top}, Bottom={Bottom}",
            page.PageNumber, page.StartOffset, page.EndOffset, page.Top, page.Bottom);
        return true;
    }

    public static DocumentPageMap Build(DocumentLayoutResult layout, float viewportHeight)
    {
        Log.Information("[DocumentPageMap] Build called with layout.LineCount={LineCount}, viewportHeight={ViewportHeight}",
            layout.Lines.Count, viewportHeight);

        if (layout.Lines.Count == 0 || viewportHeight <= 0f || float.IsNaN(viewportHeight) || float.IsInfinity(viewportHeight))
        {
            var reason = layout.Lines.Count == 0 ? "layout has no lines"
                : float.IsNaN(viewportHeight) ? "viewportHeight is NaN"
                : float.IsInfinity(viewportHeight) ? "viewportHeight is Infinity"
                : "viewportHeight <= 0";
            Log.Debug("[DocumentPageMap] Build: early return Empty (viewportHeight={ViewportHeight}, reason={Reason})",
                viewportHeight, reason);
            return Empty;
        }

        var pages = new List<DocumentPageEntry>();
        var pageNumber = 1;
        var pageStartY = 0f;
        var pageEndY = viewportHeight;
        var pageStartOffset = 0;
        var lastLineEndOffset = 0;

        Log.Debug("[DocumentPageMap] Build: initialized first page PageNumber={PageNumber}, PageStartY={PageStartY}, PageEndY={PageEndY}, PageStartOffset={PageStartOffset}",
            pageNumber, pageStartY, pageEndY, pageStartOffset);

        for (var i = 0; i < layout.Lines.Count; i++)
        {
            var line = layout.Lines[i];
            var lineTop = line.Bounds.Y;
            var lineBottom = line.Bounds.Y + line.Bounds.Height;
            var lineEndOffset = line.StartOffset + line.Length;

            Log.Debug("[DocumentPageMap] Build: processing line index={Index}, StartOffset={StartOffset}, Length={Length}, LineTop={LineTop}, LineBottom={LineBottom}",
                i, line.StartOffset, line.Length, lineTop, lineBottom);

            // Start a new page if the line starts after the current page frame and
            // we already have at least one line committed for the current page.
            if (lineTop >= pageEndY && lastLineEndOffset > pageStartOffset)
            {
                var entry = new DocumentPageEntry(
                    pageNumber,
                    pageStartOffset,
                    lastLineEndOffset,
                    pageStartY,
                    pageEndY);
                pages.Add(entry);
                Log.Debug("[DocumentPageMap] Build: committed page PageNumber={PageNumber}, StartOffset={StartOffset}, EndOffset={EndOffset}, Top={Top}, Bottom={Bottom}",
                    pageNumber, pageStartOffset, lastLineEndOffset, pageStartY, pageEndY);

                pageNumber++;
                pageStartY = pageEndY;
                pageEndY = pageStartY + viewportHeight;
                pageStartOffset = line.StartOffset;
                Log.Debug("[DocumentPageMap] Build: advanced to next page PageNumber={PageNumber}, PageStartY={PageStartY}, PageEndY={PageEndY}, PageStartOffset={PageStartOffset}",
                    pageNumber, pageStartY, pageEndY, pageStartOffset);
            }

            // Ensure very tall lines still advance page buckets.
            while (lineBottom > pageEndY && lastLineEndOffset > pageStartOffset)
            {
                var entry = new DocumentPageEntry(
                    pageNumber,
                    pageStartOffset,
                    lastLineEndOffset,
                    pageStartY,
                    pageEndY);
                pages.Add(entry);
                Log.Debug("[DocumentPageMap] Build: committed overflow page PageNumber={PageNumber}, StartOffset={StartOffset}, EndOffset={EndOffset}, Top={Top}, Bottom={Bottom}",
                    pageNumber, pageStartOffset, lastLineEndOffset, pageStartY, pageEndY);

                pageNumber++;
                pageStartY = pageEndY;
                pageEndY = pageStartY + viewportHeight;
                pageStartOffset = lastLineEndOffset;
                Log.Debug("[DocumentPageMap] Build: advanced after overflow to PageNumber={PageNumber}, PageStartY={PageStartY}, PageEndY={PageEndY}, PageStartOffset={PageStartOffset}",
                    pageNumber, pageStartY, pageEndY, pageStartOffset);
            }

            var prevLastLineEndOffset = lastLineEndOffset;
            lastLineEndOffset = Math.Max(lastLineEndOffset, lineEndOffset);
            Log.Debug("[DocumentPageMap] Build: updated lastLineEndOffset={PrevOffset} -> {NewOffset}",
                prevLastLineEndOffset, lastLineEndOffset);
        }

        var finalEntry = new DocumentPageEntry(
            pageNumber,
            pageStartOffset,
            Math.Max(pageStartOffset, lastLineEndOffset),
            pageStartY,
            pageEndY);
        pages.Add(finalEntry);
        Log.Debug("[DocumentPageMap] Build: committed final page PageNumber={PageNumber}, StartOffset={StartOffset}, EndOffset={EndOffset}, Top={Top}, Bottom={Bottom}",
            pageNumber, pageStartOffset, Math.Max(pageStartOffset, lastLineEndOffset), pageStartY, pageEndY);

        var result = new DocumentPageMap(pages);
        Log.Information("[DocumentPageMap] Build completed: TotalPages={TotalPages}", result.PageCount);
        return result;
    }
}
