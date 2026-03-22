using System;
using System.Collections.Generic;
using System.Diagnostics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public partial class RichTextBox
{
    private bool CanApplyInlineFormat()
    {
        Log.Debug("[RichTextBox] CanApplyInlineFormat entering: IsReadOnly={IsReadOnly} SelectionLength={SelectionLength}", IsReadOnly, SelectionLength);
        var result = !IsReadOnly && SelectionLength > 0;
        Log.Debug("[RichTextBox] CanApplyInlineFormat exiting: result={Result}", result);
        return result;
    }

    private void ExecuteToggleBold()
    {
        Log.Information("[RichTextBox] ExecuteToggleBold entered");
        if (SelectionLength <= 0)
        {
            Log.Debug("[RichTextBox] ExecuteToggleBold: no selection, toggling typing mode: _typingBoldActive={OldValue}", _typingBoldActive);
            _typingBoldActive = !_typingBoldActive;
            Log.Debug("[RichTextBox] ExecuteToggleBold: typing mode toggled to: _typingBoldActive={NewValue}", _typingBoldActive);
            return;
        }

        Log.Debug("[RichTextBox] ExecuteToggleBold: selection exists, applying inline format");
        ApplyInlineFormatToSelection<Bold>(static () => new Bold(), "ToggleBold");
    }

    private void ExecuteToggleItalic()
    {
        Log.Information("[RichTextBox] ExecuteToggleItalic entered");
        if (SelectionLength <= 0)
        {
            Log.Debug("[RichTextBox] ExecuteToggleItalic: no selection, toggling typing mode: _typingItalicActive={OldValue}", _typingItalicActive);
            _typingItalicActive = !_typingItalicActive;
            Log.Debug("[RichTextBox] ExecuteToggleItalic: typing mode toggled to: _typingItalicActive={NewValue}", _typingItalicActive);
            return;
        }

        Log.Debug("[RichTextBox] ExecuteToggleItalic: selection exists, applying inline format");
        ApplyInlineFormatToSelection<Italic>(static () => new Italic(), "ToggleItalic");
    }

    private void ExecuteToggleUnderline()
    {
        Log.Information("[RichTextBox] ExecuteToggleUnderline entered");
        if (SelectionLength <= 0)
        {
            Log.Debug("[RichTextBox] ExecuteToggleUnderline: no selection, toggling typing mode: _typingUnderlineActive={OldValue}", _typingUnderlineActive);
            _typingUnderlineActive = !_typingUnderlineActive;
            Log.Debug("[RichTextBox] ExecuteToggleUnderline: typing mode toggled to: _typingUnderlineActive={NewValue}", _typingUnderlineActive);
            return;
        }

        Log.Debug("[RichTextBox] ExecuteToggleUnderline: selection exists, applying inline format");
        ApplyInlineFormatToSelection<Underline>(static () => new Underline(), "ToggleUnderline");
    }

    private void ApplyInlineFormatToSelection<TSpan>(Func<Span> spanFactory, string commandType)
        where TSpan : Span
    {
        Log.Information("[RichTextBox] ApplyInlineFormatToSelection entered: commandType={CommandType}", commandType);
        if (!CanApplyInlineFormat())
        {
            Log.Warning("[RichTextBox] ApplyInlineFormatToSelection: cannot apply format, returning early");
            return;
        }

        var editStart = Stopwatch.GetTimestamp();
        var undoDepthBefore = _undoManager.UndoDepth;
        var redoDepthBefore = _undoManager.RedoDepth;
        var textLengthBefore = GetText().Length;
        var start = SelectionStart;
        var length = SelectionLength;
        var originalAnchor = _selectionAnchor;
        var originalCaret = _caretIndex;
        Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: edit metrics before change: undoDepth={UndoDepthBefore} redoDepth={RedoDepthBefore} textLength={TextLengthBefore}", undoDepthBefore, redoDepthBefore, textLengthBefore);
        Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: selection start={Start} length={Length} originalAnchor={OriginalAnchor} originalCaret={OriginalCaret}", start, length, originalAnchor, originalCaret);

        var beforeDoc = DocumentEditing.CloneDocument(Document);
        var beforeText = GetText();
        var fragmentXml = FlowDocumentSerializer.SerializeRange(Document, start, start + length);
        var formattedFragment = FlowDocumentSerializer.DeserializeFragment(fragmentXml);
        var removeExistingFormat = SelectionIsFullyStyledBy<TSpan>(formattedFragment);
        Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: formatted fragment created, removeExistingFormat={RemoveExistingFormat}", removeExistingFormat);

        FlowDocument afterDocument;
        if (start == 0 &&
            length == GetText().Length &&
            TryBuildDocumentWithWholeDocumentInlineFormat<TSpan>(
                Document,
                removeExistingFormat,
                spanFactory,
                out afterDocument))
        {
            Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: WholeDocumentStructuredPath taken");
        }
        else if (TryBuildDocumentWithWholeParagraphInlineFormat<TSpan>(
                Document,
                start,
                length,
                removeExistingFormat,
                spanFactory,
                out afterDocument))
        {
            Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: WholeParagraphPath taken");
        }
        else if (TryBuildDocumentWithInlineFormatWithinParagraph<TSpan>(
                     Document,
                     start,
                     length,
                     removeExistingFormat,
                     spanFactory,
                     out afterDocument))
        {
            Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: SingleParagraphStructuredPath taken");
        }
        else if (TryBuildDocumentWithInlineFormatAcrossParagraphs<TSpan>(
                     Document,
                     start,
                     length,
                     removeExistingFormat,
                     spanFactory,
                     out afterDocument))
        {
            Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: MultiParagraphStructuredPath taken");
        }
        else if (DocumentContainsRichInlineFormatting(Document) &&
                 TryBuildDocumentWithSelectedParagraphStructuredFallback<TSpan>(
                     Document,
                     start,
                     length,
                     removeExistingFormat,
                     spanFactory,
                     out afterDocument))
        {
            Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: RichDocumentParagraphFallbackPath taken");
        }
        else if (removeExistingFormat)
        {
            Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: FragmentRemovePath taken");
            RemoveInlineSpanFromParagraphs<TSpan>(formattedFragment);
            afterDocument = BuildDocumentWithFragment(Document, formattedFragment, start, length);
        }
        else
        {
            Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: FragmentApplyPath taken");
            ApplyInlineSpanToParagraphs(formattedFragment, spanFactory);
            afterDocument = BuildDocumentWithFragment(Document, formattedFragment, start, length);
        }

        var afterText = DocumentEditing.GetText(afterDocument);
        Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: afterDocument text length={AfterTextLength}", afterText.Length);

        var session = new DocumentEditSession(Document, _undoManager);
        session.BeginTransaction(
            commandType,
            GroupingPolicy.FormatBurst,
            new DocumentEditContext(
                _caretIndex,
                _caretIndex,
                start,
                length,
                start,
                length,
                commandType));

        ExecuteDocumentChangeBatch(() =>
        {
            session.ApplyOperation(new ReplaceDocumentOperation("Document", beforeText, afterText, beforeDoc, afterDocument));
            session.CommitTransaction();
        });

        var maxCaret = GetText().Length;
        _selectionAnchor = Math.Clamp(originalAnchor, 0, maxCaret);
        _caretIndex = Math.Clamp(originalCaret, 0, maxCaret);
        Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: caret clamped: _selectionAnchor={SelectionAnchor} _caretIndex={CaretIndex}", _selectionAnchor, _caretIndex);

        var elapsedMs = Stopwatch.GetElapsedTime(editStart).TotalMilliseconds;
        _perfTracker.RecordEdit(elapsedMs);
        Log.Debug("[RichTextBox] ApplyInlineFormatToSelection: edit completed in {ElapsedMs}ms", elapsedMs);

        TraceInvariants(commandType);
        EnsureCaretVisible();
        InvalidateMeasure();
        InvalidateVisualWithReason($"Edit:{commandType}");
        Log.Information("[RichTextBox] ApplyInlineFormatToSelection exiting: commandType={CommandType}", commandType);
    }

    private static bool TryBuildDocumentWithWholeDocumentInlineFormat<TSpan>(
        FlowDocument source,
        bool removeExistingFormat,
        Func<Span> spanFactory,
        out FlowDocument afterDocument)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] TryBuildDocumentWithWholeDocumentInlineFormat entered: removeExistingFormat={RemoveExistingFormat}", removeExistingFormat);

        afterDocument = DocumentEditing.CloneDocument(source);
        if (afterDocument.Blocks.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithWholeDocumentInlineFormat: cloned document has no blocks, returning false");
            return false;
        }

        for (var i = 0; i < afterDocument.Blocks.Count; i++)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithWholeDocumentInlineFormat: processing block {BlockIndex}", i);
            if (removeExistingFormat)
            {
                RemoveInlineSpanFromBlock<TSpan>(afterDocument.Blocks[i]);
            }
            else
            {
                ApplyInlineSpanToBlock(afterDocument.Blocks[i], spanFactory);
            }
        }

        Log.Debug("[RichTextBox] TryBuildDocumentWithWholeDocumentInlineFormat: processed {BlockCount} blocks, returning true", afterDocument.Blocks.Count);
        return true;
    }

    private static bool TryBuildDocumentWithSelectedParagraphStructuredFallback<TSpan>(
        FlowDocument source,
        int selectionStart,
        int selectionLength,
        bool removeExistingFormat,
        Func<Span> spanFactory,
        out FlowDocument afterDocument)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback entered: selectionStart={SelectionStart} selectionLength={SelectionLength} removeExistingFormat={RemoveExistingFormat}", selectionStart, selectionLength, removeExistingFormat);

        afterDocument = null!;
        if (selectionLength <= 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: selectionLength <= 0, returning false");
            return false;
        }

        var selected = ResolveSelectedParagraphs(source, selectionStart, selectionLength, selectionStart + selectionLength);
        Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: resolved {SelectedCount} selected paragraphs", selected.Count);

        if (selected.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: no paragraphs selected, returning false");
            return false;
        }

        var entries = CollectParagraphEntries(source);
        if (entries.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: no paragraph entries, returning false");
            return false;
        }

        var selectedStarts = new HashSet<int>();
        for (var i = 0; i < selected.Count; i++)
        {
            selectedStarts.Add(selected[i].StartOffset);
        }

        afterDocument = DocumentEditing.CloneDocument(source);
        var cloneEntries = CollectParagraphEntries(afterDocument);
        Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: cloned document with {CloneEntriesCount} paragraph entries", cloneEntries.Count);

        if (cloneEntries.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: clone has no entries, returning false");
            return false;
        }

        for (var i = 0; i < cloneEntries.Count; i++)
        {
            if (!selectedStarts.Contains(cloneEntries[i].StartOffset))
            {
                continue;
            }

            var paragraph = cloneEntries[i].Paragraph;
            Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: processing selected paragraph at index {Index} startOffset={StartOffset}", i, cloneEntries[i].StartOffset);

            if (removeExistingFormat)
            {
                RemoveInlineSpanFromCollection<TSpan>(paragraph.Inlines);
            }
            else
            {
                WrapParagraphInlines(paragraph, spanFactory);
            }

            if (paragraph.Inlines.Count == 0)
            {
                Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: paragraph has no inlines, adding empty Run");
                paragraph.Inlines.Add(new Run(string.Empty));
            }
        }

        Log.Debug("[RichTextBox] TryBuildDocumentWithSelectedParagraphStructuredFallback: returning true");
        return true;
    }

    private static bool TryBuildDocumentWithInlineFormatAcrossParagraphs<TSpan>(
        FlowDocument source,
        int selectionStart,
        int selectionLength,
        bool removeExistingFormat,
        Func<Span> spanFactory,
        out FlowDocument afterDocument)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs entered: selectionStart={SelectionStart} selectionLength={SelectionLength} removeExistingFormat={RemoveExistingFormat}", selectionStart, selectionLength, removeExistingFormat);

        afterDocument = null!;
        if (selectionLength <= 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: selectionLength <= 0, returning false");
            return false;
        }

        var entries = CollectParagraphEntries(source);
        if (entries.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: no paragraph entries, returning false");
            return false;
        }

        var selectionEnd = selectionStart + selectionLength;
        var first = -1;
        var last = -1;
        for (var i = 0; i < entries.Count; i++)
        {
            if (entries[i].EndOffset <= selectionStart || entries[i].StartOffset >= selectionEnd)
            {
                continue;
            }

            first = first < 0 ? i : first;
            last = i;
        }

        Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: first={First} last={Last}", first, last);

        if (first < 0 || last < 0 || first == last)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: invalid paragraph range, returning false");
            return false;
        }

        afterDocument = DocumentEditing.CloneDocument(source);
        var paragraphs = new List<Paragraph>(FlowDocumentPlainText.EnumerateParagraphs(afterDocument));
        if (last >= paragraphs.Count)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: last >= paragraph count, returning false");
            return false;
        }

        for (var index = first; index <= last; index++)
        {
            var paragraph = paragraphs[index];
            var paragraphText = FlowDocumentPlainText.GetInlineText(paragraph.Inlines);
            var localStart = Math.Clamp(selectionStart - entries[index].StartOffset, 0, paragraphText.Length);
            var localEnd = Math.Clamp(selectionEnd - entries[index].StartOffset, 0, paragraphText.Length);
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: processing paragraph {Index}: paragraphTextLength={ParagraphTextLength} localStart={LocalStart} localEnd={LocalEnd}", index, paragraphText.Length, localStart, localEnd);

            if (localEnd < localStart)
            {
                Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: localEnd < localStart, skipping");
                continue;
            }

            var formatLength = localEnd - localStart;
            if (formatLength <= 0)
            {
                Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: formatLength <= 0, skipping");
                continue;
            }

            var before = paragraphText[..localStart];
            var middle = paragraphText.Substring(localStart, formatLength);
            var after = paragraphText[localEnd..];
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: before length={BeforeLen} middle length={MiddleLen} after length={AfterLen}", before.Length, middle.Length, after.Length);

            paragraph.Inlines.Clear();

            if (before.Length > 0)
            {
                paragraph.Inlines.Add(new Run(before));
            }

            if (middle.Length > 0)
            {
                if (removeExistingFormat)
                {
                    paragraph.Inlines.Add(new Run(middle));
                }
                else
                {
                    var span = spanFactory();
                    span.Inlines.Add(new Run(middle));
                    paragraph.Inlines.Add(span);
                }
            }

            if (after.Length > 0)
            {
                paragraph.Inlines.Add(new Run(after));
            }

            if (paragraph.Inlines.Count == 0)
            {
                Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: paragraph has no inlines after processing, adding empty Run");
                paragraph.Inlines.Add(new Run(string.Empty));
            }
        }

        Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatAcrossParagraphs: processed paragraphs from {First} to {Last}, returning true", first, last);
        return true;
    }

    private static bool TryBuildDocumentWithInlineFormatWithinParagraph<TSpan>(
        FlowDocument source,
        int selectionStart,
        int selectionLength,
        bool removeExistingFormat,
        Func<Span> spanFactory,
        out FlowDocument afterDocument)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph entered: selectionStart={SelectionStart} selectionLength={SelectionLength} removeExistingFormat={RemoveExistingFormat}", selectionStart, selectionLength, removeExistingFormat);

        afterDocument = null!;
        if (selectionLength <= 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: selectionLength <= 0, returning false");
            return false;
        }

        var entries = CollectParagraphEntries(source);
        if (entries.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: no paragraph entries, returning false");
            return false;
        }

        var selectionEnd = selectionStart + selectionLength;
        var paragraphIndex = -1;
        for (var i = 0; i < entries.Count; i++)
        {
            if (selectionStart >= entries[i].StartOffset &&
                selectionEnd <= entries[i].EndOffset)
            {
                paragraphIndex = i;
                break;
            }
        }

        Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: paragraphIndex={ParagraphIndex}", paragraphIndex);

        if (paragraphIndex < 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: no paragraph found containing selection, returning false");
            return false;
        }

        var localStart = selectionStart - entries[paragraphIndex].StartOffset;
        var paragraphText = FlowDocumentPlainText.GetInlineText(entries[paragraphIndex].Paragraph.Inlines);
        if (localStart < 0 || localStart > paragraphText.Length)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: localStart out of range, returning false");
            return false;
        }

        var localLength = Math.Clamp(selectionLength, 0, paragraphText.Length - localStart);
        if (localLength <= 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: localLength <= 0, returning false");
            return false;
        }

        afterDocument = DocumentEditing.CloneDocument(source);
        var paragraphs = new List<Paragraph>(FlowDocumentPlainText.EnumerateParagraphs(afterDocument));
        if (paragraphIndex >= paragraphs.Count)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: paragraphIndex >= paragraphs.Count, returning false");
            return false;
        }

        var paragraph = paragraphs[paragraphIndex];
        var sourceParagraph = entries[paragraphIndex].Paragraph;
        var localEnd = localStart + localLength;
        var selectedText = paragraphText.Substring(localStart, localLength);
        Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: localStart={LocalStart} localEnd={LocalEnd} selectedText length={SelectedTextLen}", localStart, localEnd, selectedText.Length);

        paragraph.Inlines.Clear();
        AppendStyledInlineRangeFromParagraph(sourceParagraph, 0, localStart, paragraph);

        if (selectedText.Length > 0)
        {
            if (removeExistingFormat)
            {
                paragraph.Inlines.Add(new Run(selectedText));
            }
            else
            {
                var span = spanFactory();
                span.Inlines.Add(new Run(selectedText));
                paragraph.Inlines.Add(span);
            }
        }

        AppendStyledInlineRangeFromParagraph(sourceParagraph, localEnd, paragraphText.Length, paragraph);

        if (paragraph.Inlines.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: paragraph has no inlines after processing, adding empty Run");
            paragraph.Inlines.Add(new Run(string.Empty));
        }

        Log.Debug("[RichTextBox] TryBuildDocumentWithInlineFormatWithinParagraph: returning true");
        return true;
    }

    private static bool TryBuildDocumentWithWholeParagraphInlineFormat<TSpan>(
        FlowDocument source,
        int selectionStart,
        int selectionLength,
        bool removeExistingFormat,
        Func<Span> spanFactory,
        out FlowDocument afterDocument)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat entered: selectionStart={SelectionStart} selectionLength={SelectionLength} removeExistingFormat={RemoveExistingFormat}", selectionStart, selectionLength, removeExistingFormat);

        afterDocument = null!;
        if (selectionLength <= 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat: selectionLength <= 0, returning false");
            return false;
        }

        var entries = CollectParagraphEntries(source);
        if (entries.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat: no paragraph entries, returning false");
            return false;
        }

        var selectionEnd = selectionStart + selectionLength;
        var targetParagraphIndex = -1;
        for (var i = 0; i < entries.Count; i++)
        {
            if (selectionStart == entries[i].StartOffset &&
                selectionEnd == entries[i].EndOffset)
            {
                targetParagraphIndex = i;
                break;
            }
        }

        Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat: targetParagraphIndex={TargetParagraphIndex}", targetParagraphIndex);

        if (targetParagraphIndex < 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat: selection does not match paragraph boundaries exactly, returning false");
            return false;
        }

        afterDocument = DocumentEditing.CloneDocument(source);
        var paragraphs = new List<Paragraph>(FlowDocumentPlainText.EnumerateParagraphs(afterDocument));
        if (targetParagraphIndex >= paragraphs.Count)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat: targetParagraphIndex >= paragraphs.Count, returning false");
            return false;
        }

        var paragraph = paragraphs[targetParagraphIndex];
        Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat: removingExistingFormat={RemoveExistingFormat}", removeExistingFormat);

        if (removeExistingFormat)
        {
            RemoveInlineSpanFromCollection<TSpan>(paragraph.Inlines);
        }
        else
        {
            WrapParagraphInlines(paragraph, spanFactory);
        }

        if (paragraph.Inlines.Count == 0)
        {
            Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat: paragraph has no inlines after processing, adding empty Run");
            paragraph.Inlines.Add(new Run(string.Empty));
        }

        Log.Debug("[RichTextBox] TryBuildDocumentWithWholeParagraphInlineFormat: returning true");
        return true;
    }

    private static bool SelectionIsFullyStyledBy<TSpan>(FlowDocument document)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] SelectionIsFullyStyledBy entered: document.Blocks.Count={BlockCount}", document.Blocks.Count);

        var hasContent = false;
        var allStyled = true;
        for (var i = 0; i < document.Blocks.Count; i++)
        {
            EvaluateBlockStyleState<TSpan>(document.Blocks[i], inheritedStyled: false, ref hasContent, ref allStyled);
            if (!allStyled)
            {
                Log.Debug("[RichTextBox] SelectionIsFullyStyledBy: allStyled became false at block {BlockIndex}, returning false", i);
                return false;
            }
        }

        var result = hasContent && allStyled;
        Log.Debug("[RichTextBox] SelectionIsFullyStyledBy exiting: hasContent={HasContent} allStyled={AllStyled} result={Result}", hasContent, allStyled, result);
        return result;
    }

    private static void EvaluateBlockStyleState<TSpan>(Block block, bool inheritedStyled, ref bool hasContent, ref bool allStyled)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] EvaluateBlockStyleState entered: block type={BlockType} inheritedStyled={InheritedStyled}", block.GetType().Name, inheritedStyled);

        switch (block)
        {
            case Paragraph paragraph:
                Log.Debug("[RichTextBox] EvaluateBlockStyleState: processing Paragraph with {InlineCount} inlines", paragraph.Inlines.Count);
                for (var i = 0; i < paragraph.Inlines.Count; i++)
                {
                    EvaluateInlineStyleState<TSpan>(paragraph.Inlines[i], inheritedStyled, ref hasContent, ref allStyled);
                    if (!allStyled)
                    {
                        Log.Debug("[RichTextBox] EvaluateBlockStyleState: allStyled became false at inline {InlineIndex}, returning", i);
                        return;
                    }
                }

                break;
            case Section section:
                Log.Debug("[RichTextBox] EvaluateBlockStyleState: processing Section with {BlockCount} blocks", section.Blocks.Count);
                for (var i = 0; i < section.Blocks.Count; i++)
                {
                    EvaluateBlockStyleState<TSpan>(section.Blocks[i], inheritedStyled, ref hasContent, ref allStyled);
                    if (!allStyled)
                    {
                        Log.Debug("[RichTextBox] EvaluateBlockStyleState: allStyled became false in Section block {BlockIndex}, returning", i);
                        return;
                    }
                }

                break;
            case InkkSlinger.List list:
                Log.Debug("[RichTextBox] EvaluateBlockStyleState: processing List with {ItemCount} items", list.Items.Count);
                for (var i = 0; i < list.Items.Count; i++)
                {
                    var item = list.Items[i];
                    for (var j = 0; j < item.Blocks.Count; j++)
                    {
                        EvaluateBlockStyleState<TSpan>(item.Blocks[j], inheritedStyled, ref hasContent, ref allStyled);
                        if (!allStyled)
                        {
                            Log.Debug("[RichTextBox] EvaluateBlockStyleState: allStyled became false in List item {ItemIndex} block {BlockIndex}, returning", i, j);
                            return;
                        }
                    }
                }

                break;
            case Table table:
                Log.Debug("[RichTextBox] EvaluateBlockStyleState: processing Table with {RowGroupCount} row groups", table.RowGroups.Count);
                for (var i = 0; i < table.RowGroups.Count; i++)
                {
                    var group = table.RowGroups[i];
                    for (var j = 0; j < group.Rows.Count; j++)
                    {
                        var row = group.Rows[j];
                        for (var k = 0; k < row.Cells.Count; k++)
                        {
                            var cell = row.Cells[k];
                            for (var m = 0; m < cell.Blocks.Count; m++)
                            {
                                EvaluateBlockStyleState<TSpan>(cell.Blocks[m], inheritedStyled, ref hasContent, ref allStyled);
                                if (!allStyled)
                                {
                                    Log.Debug("[RichTextBox] EvaluateBlockStyleState: allStyled became false in Table rowGroup {RowGroupIndex} row {RowIndex} cell {CellIndex} block {BlockIndex}, returning", i, j, k, m);
                                    return;
                                }
                            }
                        }
                    }
                }

                break;
        }
    }

    private static void EvaluateInlineStyleState<TSpan>(Inline inline, bool inheritedStyled, ref bool hasContent, ref bool allStyled)
        where TSpan : Span
    {
        var styled = inheritedStyled || inline is TSpan;
        Log.Debug("[RichTextBox] EvaluateInlineStyleState: inline type={InlineType} inheritedStyled={InheritedStyled} styled={Styled}", inline.GetType().Name, inheritedStyled, styled);

        switch (inline)
        {
            case Run run when run.Text.Length > 0:
                hasContent = true;
                if (!styled)
                {
                    allStyled = false;
                    Log.Debug("[RichTextBox] EvaluateInlineStyleState: Run has content but not styled, allStyled set to false");
                }

                break;
            case LineBreak:
            case InlineUIContainer:
                hasContent = true;
                if (!styled)
                {
                    allStyled = false;
                    Log.Debug("[RichTextBox] EvaluateInlineStyleState: LineBreak or InlineUIContainer not styled, allStyled set to false");
                }

                break;
            case Span span:
                Log.Debug("[RichTextBox] EvaluateInlineStyleState: processing Span with {InlineCount} inlines", span.Inlines.Count);
                for (var i = 0; i < span.Inlines.Count; i++)
                {
                    EvaluateInlineStyleState<TSpan>(span.Inlines[i], styled, ref hasContent, ref allStyled);
                    if (!allStyled)
                    {
                        Log.Debug("[RichTextBox] EvaluateInlineStyleState: allStyled became false in Span inline {InlineIndex}, returning", i);
                        return;
                    }
                }

                break;
        }
    }

    private static void RemoveInlineSpanFromParagraphs<TSpan>(FlowDocument document)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] RemoveInlineSpanFromParagraphs entered: document.Blocks.Count={BlockCount}", document.Blocks.Count);

        for (var i = 0; i < document.Blocks.Count; i++)
        {
            RemoveInlineSpanFromBlock<TSpan>(document.Blocks[i]);
        }
    }

    private static void RemoveInlineSpanFromBlock<TSpan>(Block block)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] RemoveInlineSpanFromBlock entered: block type={BlockType}", block.GetType().Name);

        switch (block)
        {
            case Paragraph paragraph:
                Log.Debug("[RichTextBox] RemoveInlineSpanFromBlock: processing Paragraph");
                RemoveInlineSpanFromCollection<TSpan>(paragraph.Inlines);
                break;
            case Section section:
                Log.Debug("[RichTextBox] RemoveInlineSpanFromBlock: processing Section with {BlockCount} blocks", section.Blocks.Count);
                for (var i = 0; i < section.Blocks.Count; i++)
                {
                    RemoveInlineSpanFromBlock<TSpan>(section.Blocks[i]);
                }

                break;
            case InkkSlinger.List list:
                Log.Debug("[RichTextBox] RemoveInlineSpanFromBlock: processing List with {ItemCount} items", list.Items.Count);
                for (var i = 0; i < list.Items.Count; i++)
                {
                    var item = list.Items[i];
                    for (var j = 0; j < item.Blocks.Count; j++)
                    {
                        RemoveInlineSpanFromBlock<TSpan>(item.Blocks[j]);
                    }
                }

                break;
            case Table table:
                Log.Debug("[RichTextBox] RemoveInlineSpanFromBlock: processing Table with {RowGroupCount} row groups", table.RowGroups.Count);
                for (var i = 0; i < table.RowGroups.Count; i++)
                {
                    var group = table.RowGroups[i];
                    for (var j = 0; j < group.Rows.Count; j++)
                    {
                        var row = group.Rows[j];
                        for (var k = 0; k < row.Cells.Count; k++)
                        {
                            var cell = row.Cells[k];
                            for (var m = 0; m < cell.Blocks.Count; m++)
                            {
                                RemoveInlineSpanFromBlock<TSpan>(cell.Blocks[m]);
                            }
                        }
                    }
                }

                break;
        }
    }

    private static void RemoveInlineSpanFromCollection<TSpan>(IList<Inline> inlines)
        where TSpan : Span
    {
        Log.Debug("[RichTextBox] RemoveInlineSpanFromCollection entered: inlines.Count={InlineCount}", inlines.Count);

        for (var i = 0; i < inlines.Count;)
        {
            var inline = inlines[i];
            Log.Debug("[RichTextBox] RemoveInlineSpanFromCollection: examining inline at index {Index}: type={InlineType}", i, inline.GetType().Name);

            if (inline is TSpan target)
            {
                Log.Debug("[RichTextBox] RemoveInlineSpanFromCollection: found TSpan at index {Index}, removing and un nesting children", i);
                inlines.RemoveAt(i);
                var movedChildren = new List<Inline>();
                while (target.Inlines.Count > 0)
                {
                    var child = target.Inlines[0];
                    target.Inlines.RemoveAt(0);
                    movedChildren.Add(child);
                }

                RemoveInlineSpanFromCollection<TSpan>(movedChildren);
                for (var j = 0; j < movedChildren.Count; j++)
                {
                    inlines.Insert(i + j, movedChildren[j]);
                }

                i += movedChildren.Count;
                continue;
            }

            if (inline is Span span)
            {
                RemoveInlineSpanFromCollection<TSpan>(span.Inlines);
            }

            i++;
        }
    }

    private static void ApplyInlineSpanToParagraphs(FlowDocument document, Func<Span> spanFactory)
    {
        Log.Debug("[RichTextBox] ApplyInlineSpanToParagraphs entered: document.Blocks.Count={BlockCount}", document.Blocks.Count);

        for (var i = 0; i < document.Blocks.Count; i++)
        {
            ApplyInlineSpanToBlock(document.Blocks[i], spanFactory);
        }
    }

    private static void ApplyInlineSpanToBlock(Block block, Func<Span> spanFactory)
    {
        Log.Debug("[RichTextBox] ApplyInlineSpanToBlock entered: block type={BlockType}", block.GetType().Name);

        switch (block)
        {
            case Paragraph paragraph:
                Log.Debug("[RichTextBox] ApplyInlineSpanToBlock: processing Paragraph");
                WrapParagraphInlines(paragraph, spanFactory);
                break;
            case Section section:
                Log.Debug("[RichTextBox] ApplyInlineSpanToBlock: processing Section with {BlockCount} blocks", section.Blocks.Count);
                for (var i = 0; i < section.Blocks.Count; i++)
                {
                    ApplyInlineSpanToBlock(section.Blocks[i], spanFactory);
                }

                break;
            case InkkSlinger.List list:
                Log.Debug("[RichTextBox] ApplyInlineSpanToBlock: processing List with {ItemCount} items", list.Items.Count);
                for (var i = 0; i < list.Items.Count; i++)
                {
                    var item = list.Items[i];
                    for (var j = 0; j < item.Blocks.Count; j++)
                    {
                        ApplyInlineSpanToBlock(item.Blocks[j], spanFactory);
                    }
                }

                break;
            case Table table:
                Log.Debug("[RichTextBox] ApplyInlineSpanToBlock: processing Table with {RowGroupCount} row groups", table.RowGroups.Count);
                for (var i = 0; i < table.RowGroups.Count; i++)
                {
                    var group = table.RowGroups[i];
                    for (var j = 0; j < group.Rows.Count; j++)
                    {
                        var row = group.Rows[j];
                        for (var k = 0; k < row.Cells.Count; k++)
                        {
                            var cell = row.Cells[k];
                            for (var m = 0; m < cell.Blocks.Count; m++)
                            {
                                ApplyInlineSpanToBlock(cell.Blocks[m], spanFactory);
                            }
                        }
                    }
                }

                break;
        }
    }

    private static void WrapParagraphInlines(Paragraph paragraph, Func<Span> spanFactory)
    {
        Log.Debug("[RichTextBox] WrapParagraphInlines entered: paragraph.Inlines.Count={InlineCount}", paragraph.Inlines.Count);

        if (paragraph.Inlines.Count == 0)
        {
            Log.Debug("[RichTextBox] WrapParagraphInlines: paragraph has no inlines, returning early");
            return;
        }

        var span = spanFactory();
        while (paragraph.Inlines.Count > 0)
        {
            var inline = paragraph.Inlines[0];
            paragraph.Inlines.RemoveAt(0);
            span.Inlines.Add(inline);
        }

        paragraph.Inlines.Add(span);
        Log.Debug("[RichTextBox] WrapParagraphInlines: wrapped all inlines into span, paragraph now has 1 inline");
    }
}
