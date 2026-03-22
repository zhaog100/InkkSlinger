using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly record struct TextPointer(Run Run, int Offset)
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(TextPointer));

    public TextPointer Normalize()
    {
        Log.Debug("[TextPointer] Normalize called with Offset={Offset}, Run.Text.Length={RunTextLength}", Offset, Run.Text.Length);
        var clamped = Math.Clamp(Offset, 0, Run.Text.Length);
        if (clamped == Offset)
        {
            Log.Debug("[TextPointer] Normalize early return - offset already in range");
            return this;
        }
        var result = new TextPointer(Run, clamped);
        Log.Debug("[TextPointer] Normalize returning clamped TextPointer with Offset={ClampedOffset}", clamped);
        return result;
    }
}

public readonly record struct TextRange(TextPointer Start, TextPointer End)
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(TextRange));

    public bool IsEmpty => Start.Run == End.Run && Start.Offset == End.Offset;

    public TextRange Normalize()
    {
        Log.Debug("[TextRange] Normalize called with Start.Run={StartRun}, Start.Offset={StartOffset}, End.Run={EndRun}, End.Offset={EndOffset}",
            Start.Run, Start.Offset, End.Run, End.Offset);
        var left = Start.Normalize();
        var right = End.Normalize();
        var comparison = DocumentPointers.Compare(left, right);
        Log.Debug("[TextRange] Normalize comparing left vs right, Compare result={Comparison}", comparison);
        if (comparison <= 0)
        {
            var result = new TextRange(left, right);
            Log.Debug("[TextRange] Normalize returning left<=right range");
            return result;
        }

        var reversed = new TextRange(right, left);
        Log.Debug("[TextRange] Normalize returning reversed range (right<left)");
        return reversed;
    }
}

public readonly record struct DocumentTextSelection(TextPointer Anchor, TextPointer Active)
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(DocumentTextSelection));

    public TextRange ToRange()
    {
        Log.Debug("[DocumentTextSelection] ToRange called with Anchor.Run={AnchorRun}, Anchor.Offset={AnchorOffset}, Active.Run={ActiveRun}, Active.Offset={ActiveOffset}",
            Anchor.Run, Anchor.Offset, Active.Run, Active.Offset);
        var range = new TextRange(Anchor, Active).Normalize();
        Log.Debug("[DocumentTextSelection] ToRange returning normalized range IsEmpty={IsEmpty}", range.IsEmpty);
        return range;
    }
}

public static class DocumentPointers
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(DocumentPointers));

    public static int Compare(TextPointer left, TextPointer right)
    {
        Log.Debug("[DocumentPointers] Compare called with left.Run={LeftRun}, left.Offset={LeftOffset}, right.Run={RightRun}, right.Offset={RightOffset}",
            left.Run, left.Offset, right.Run, right.Offset);
        if (ReferenceEquals(left.Run, right.Run))
        {
            var result = left.Offset.CompareTo(right.Offset);
            Log.Debug("[DocumentPointers] Compare returning same-run comparison result={Result}", result);
            return result;
        }

        Log.Debug("[DocumentPointers] Compare runs are different, getting document order indices");
        var leftIndex = GetRunDocumentOrderIndex(left.Run);
        var rightIndex = GetRunDocumentOrderIndex(right.Run);
        var result2 = leftIndex.CompareTo(rightIndex);
        Log.Debug("[DocumentPointers] Compare returning cross-run comparison result={Result}, leftIndex={LeftIndex}, rightIndex={RightIndex}",
            result2, leftIndex, rightIndex);
        return result2;
    }

    public static TextPointer CreateAtDocumentOffset(FlowDocument document, int offset)
    {
        Log.Information("[DocumentPointers] CreateAtDocumentOffset called with document={Document}, offset={Offset}", document, offset);
        ArgumentNullException.ThrowIfNull(document);
        var clamped = Math.Max(0, offset);
        Log.Debug("[DocumentPointers] CreateAtDocumentOffset clamped offset={Clamped}", clamped);
        var traversed = 0;
        foreach (var run in EnumerateRuns(document))
        {
            var runLength = run.Text.Length;
            Log.Debug("[DocumentPointers] CreateAtDocumentOffset traversing run with length={RunLength}, traversed={Traversed}", runLength, traversed);
            if (clamped <= traversed + runLength)
            {
                var pointerOffset = clamped - traversed;
                var result = new TextPointer(run, pointerOffset);
                Log.Information("[DocumentPointers] CreateAtDocumentOffset found run, returning TextPointer with Offset={PointerOffset}", pointerOffset);
                return result;
            }

            traversed += runLength;
        }

        Log.Debug("[DocumentPointers] CreateAtDocumentOffset offset beyond existing runs, ensuring trailing run");
        var fallback = EnsureTrailingRun(document);
        var fallbackResult = new TextPointer(fallback, fallback.Text.Length);
        Log.Information("[DocumentPointers] CreateAtDocumentOffset returning fallback TextPointer with Offset={FallbackOffset}", fallback.Text.Length);
        return fallbackResult;
    }

    public static int GetDocumentOffset(TextPointer pointer)
    {
        Log.Debug("[DocumentPointers] GetDocumentOffset called with pointer.Run={PointerRun}, pointer.Offset={PointerOffset}",
            pointer.Run, pointer.Offset);
        var root = FindOwningDocument(pointer.Run);
        var traversed = 0;
        foreach (var run in EnumerateRuns(root))
        {
            Log.Debug("[DocumentPointers] GetDocumentOffset checking run={Run}, traversed={Traversed}", run, traversed);
            if (ReferenceEquals(run, pointer.Run))
            {
                var clampedOffset = Math.Clamp(pointer.Offset, 0, run.Text.Length);
                var result = traversed + clampedOffset;
                Log.Debug("[DocumentPointers] GetDocumentOffset found matching run, returning offset={Result}", result);
                return result;
            }

            traversed += run.Text.Length;
        }

        Log.Debug("[DocumentPointers] GetDocumentOffset run not found during enumeration, returning traversed={Traversed}", traversed);
        return traversed;
    }

    public static bool TryGetDocumentOffset(FlowDocument document, TextPointer pointer, out int offset)
    {
        Log.Debug("[DocumentPointers] TryGetDocumentOffset called with document={Document}, pointer.Run={PointerRun}, pointer.Offset={PointerOffset}",
            document, pointer.Run, pointer.Offset);
        try
        {
            ArgumentNullException.ThrowIfNull(document);
            if (!TryFindOwningDocument(pointer.Run, out var owningDocument))
            {
                Log.Debug("[DocumentPointers] TryGetDocumentOffset pointer run has no owning document");
                offset = 0;
                return false;
            }

            if (!ReferenceEquals(owningDocument, document))
            {
                Log.Debug("[DocumentPointers] TryGetDocumentOffset pointer belongs to different document");
                offset = 0;
                return false;
            }

            offset = GetDocumentOffset(pointer);
            Log.Debug("[DocumentPointers] TryGetDocumentOffset succeeded, offset={Offset}", offset);
            return true;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DocumentPointers] TryGetDocumentOffset exception occurred");
            offset = 0;
            return false;
        }
    }

    private static int GetRunDocumentOrderIndex(Run run)
    {
        Log.Debug("[DocumentPointers] GetRunDocumentOrderIndex called with run={Run}", run);
        var root = FindOwningDocument(run);
        var index = 0;
        foreach (var candidate in EnumerateRuns(root))
        {
            Log.Debug("[DocumentPointers] GetRunDocumentOrderIndex checking candidate index={Index}, candidate={Candidate}", index, candidate);
            if (ReferenceEquals(candidate, run))
            {
                Log.Debug("[DocumentPointers] GetRunDocumentOrderIndex found match at index={Index}", index);
                return index;
            }

            index++;
        }

        Log.Warning("[DocumentPointers] GetRunDocumentOrderIndex run not found, returning int.MaxValue");
        return int.MaxValue;
    }

    private static FlowDocument FindOwningDocument(TextElement element)
    {
        Log.Debug("[DocumentPointers] FindOwningDocument called with element={Element}", element);
        if (TryFindOwningDocument(element, out var document))
        {
            Log.Debug("[DocumentPointers] FindOwningDocument found document={Document}", document);
            return document;
        }

        Log.Error("[DocumentPointers] FindOwningDocument failed - TextPointer target is not attached to a FlowDocument");
        throw new InvalidOperationException("TextPointer target is not attached to a FlowDocument.");
    }

    private static bool TryFindOwningDocument(TextElement? element, out FlowDocument document)
    {
        Log.Debug("[DocumentPointers] TryFindOwningDocument called with element={Element}", element);
        if (element is null)
        {
            Log.Debug("[DocumentPointers] TryFindOwningDocument early return - element is null");
            document = null!;
            return false;
        }

        var current = element.Parent;
        while (current != null)
        {
            Log.Debug("[DocumentPointers] TryFindOwningDocument traversing up to parent={Parent}", current);
            if (current is FlowDocument owningDocument)
            {
                document = owningDocument;
                Log.Debug("[DocumentPointers] TryFindOwningDocument found FlowDocument={Document}", document);
                return true;
            }
            current = current.Parent;
        }

        Log.Debug("[DocumentPointers] TryFindOwningDocument reached root without finding document");
        document = null!;
        return false;
    }

    private static Run EnsureTrailingRun(FlowDocument document)
    {
        Log.Debug("[DocumentPointers] EnsureTrailingRun called with document={Document}", document);
        foreach (var run in EnumerateRuns(document))
        {
            Log.Debug("[DocumentPointers] EnsureTrailingRun found existing run={Run}", run);
            return run;
        }

        Log.Information("[DocumentPointers] EnsureTrailingRun no runs exist, creating new Paragraph with empty Run");
        var paragraph = new Paragraph();
        var seed = new Run(string.Empty);
        paragraph.Inlines.Add(seed);
        document.Blocks.Add(paragraph);
        Log.Information("[DocumentPointers] EnsureTrailingRun created new Paragraph and added to document.Blocks");
        return seed;
    }

    private static IEnumerable<Run> EnumerateRuns(FlowDocument document)
    {
        Log.Debug("[DocumentPointers] EnumerateRuns(FlowDocument) called with document={Document}", document);
        var count = 0;
        foreach (var paragraph in FlowDocumentPlainText.EnumerateParagraphs(document))
        {
            Log.Debug("[DocumentPointers] EnumerateRuns processing paragraph={Paragraph}", paragraph);
            foreach (var run in EnumerateRuns(paragraph.Inlines))
            {
                count++;
                yield return run;
            }
        }
        Log.Debug("[DocumentPointers] EnumerateRuns(FlowDocument) completed, yielded {Count} runs", count);
    }

    private static IEnumerable<Run> EnumerateRuns(IEnumerable<Inline> inlines)
    {
        Log.Debug("[DocumentPointers] EnumerateRuns(IEnumerable<Inline>) called");
        var count = 0;
        foreach (var inline in inlines)
        {
            Log.Debug("[DocumentPointers] EnumerateRuns(IEnumerable<Inline>) processing inline type={InlineType}", inline.GetType().Name);
            switch (inline)
            {
                case Run run:
                    count++;
                    Log.Debug("[DocumentPointers] EnumerateRuns(IEnumerable<Inline>) yielding Run={Run}", run);
                    yield return run;
                    break;
                case Span span:
                    Log.Debug("[DocumentPointers] EnumerateRuns(IEnumerable<Inline>) recursing into Span={Span} with {InlineCount} inlines",
                        span, span.Inlines.Count);
                    foreach (var nested in EnumerateRuns(span.Inlines))
                    {
                        count++;
                        yield return nested;
                    }
                    break;
            }
        }
        Log.Debug("[DocumentPointers] EnumerateRuns(IEnumerable<Inline>) completed, yielded {Count} runs", count);
    }
}
