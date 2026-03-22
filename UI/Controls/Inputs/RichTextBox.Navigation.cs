using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public partial class RichTextBox
{
    private void ExecuteSelectAllCore()
    {
        Log.Debug("[RichTextBox] ExecuteSelectAllCore entered");
        var textLength = GetText().Length;
        UpdateSelectionState(0, textLength, ensureCaretVisible: true);
        Log.Debug("[RichTextBox] ExecuteSelectAllCore selected range 0-{TextLength}, invalidating visual", textLength);
        InvalidateVisual();
        Log.Debug("[RichTextBox] ExecuteSelectAllCore exiting");
    }

    private void ExecuteMoveLeftByCharacter()
    {
        Log.Debug("[RichTextBox] ExecuteMoveLeftByCharacter entered, extendSelection={ExtendSelection}", ExtendSelectionModifierActive());
        MoveCaret(-1, ExtendSelectionModifierActive());
        Log.Debug("[RichTextBox] ExecuteMoveLeftByCharacter exiting");
    }

    private void ExecuteMoveRightByCharacter()
    {
        Log.Debug("[RichTextBox] ExecuteMoveRightByCharacter entered, extendSelection={ExtendSelection}", ExtendSelectionModifierActive());
        MoveCaret(1, ExtendSelectionModifierActive());
        Log.Debug("[RichTextBox] ExecuteMoveRightByCharacter exiting");
    }

    private void ExecuteMoveLeftByWord()
    {
        Log.Debug("[RichTextBox] ExecuteMoveLeftByWord entered, extendSelection={ExtendSelection}", ExtendSelectionModifierActive());
        MoveCaretByWord(moveLeft: true, extendSelection: ExtendSelectionModifierActive());
        Log.Debug("[RichTextBox] ExecuteMoveLeftByWord exiting");
    }

    private void ExecuteMoveRightByWord()
    {
        Log.Debug("[RichTextBox] ExecuteMoveRightByWord entered, extendSelection={ExtendSelection}", ExtendSelectionModifierActive());
        MoveCaretByWord(moveLeft: false, extendSelection: ExtendSelectionModifierActive());
        Log.Debug("[RichTextBox] ExecuteMoveRightByWord exiting");
    }

    private void ExecuteSelectLeftByCharacter()
    {
        Log.Debug("[RichTextBox] ExecuteSelectLeftByCharacter entered");
        MoveCaret(-1, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectLeftByCharacter exiting");
    }

    private void ExecuteSelectRightByCharacter()
    {
        Log.Debug("[RichTextBox] ExecuteSelectRightByCharacter entered");
        MoveCaret(1, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectRightByCharacter exiting");
    }

    private void ExecuteSelectLeftByWord()
    {
        Log.Debug("[RichTextBox] ExecuteSelectLeftByWord entered");
        MoveCaretByWord(moveLeft: true, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectLeftByWord exiting");
    }

    private void ExecuteSelectRightByWord()
    {
        Log.Debug("[RichTextBox] ExecuteSelectRightByWord entered");
        MoveCaretByWord(moveLeft: false, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectRightByWord exiting");
    }

    private void ExecuteDeletePreviousWord()
    {
        Log.Debug("[RichTextBox] ExecuteDeletePreviousWord entered, SelectionStart={SelectionStart}, SelectionLength={SelectionLength}, _caretIndex={CaretIndex}", SelectionStart, SelectionLength, _caretIndex);
        if (SelectionLength > 0)
        {
            Log.Debug("[RichTextBox] ExecuteDeletePreviousWord branch: non-zero selection, deleting range {Start}-{End}", SelectionStart, SelectionStart + SelectionLength);
            ExecuteDeleteRange(SelectionStart, SelectionStart + SelectionLength, "DeletePreviousWord");
            Log.Debug("[RichTextBox] ExecuteDeletePreviousWord early exit: had selection");
            return;
        }

        if (_caretIndex <= 0)
        {
            Log.Debug("[RichTextBox] ExecuteDeletePreviousWord early exit: _caretIndex={CaretIndex} <= 0", _caretIndex);
            return;
        }

        var text = GetText();
        var start = GetDeletePreviousWordBoundary(text, _caretIndex);
        Log.Debug("[RichTextBox] ExecuteDeletePreviousWord computed boundary start={Start}, _caretIndex={CaretIndex}", start, _caretIndex);
        ExecuteDeleteRange(start, _caretIndex, "DeletePreviousWord");
        Log.Debug("[RichTextBox] ExecuteDeletePreviousWord exiting");
    }

    private void ExecuteDeleteNextWord()
    {
        Log.Debug("[RichTextBox] ExecuteDeleteNextWord entered, SelectionStart={SelectionStart}, SelectionLength={SelectionLength}, _caretIndex={CaretIndex}", SelectionStart, SelectionLength, _caretIndex);
        if (SelectionLength > 0)
        {
            Log.Debug("[RichTextBox] ExecuteDeleteNextWord branch: non-zero selection, deleting range {Start}-{End}", SelectionStart, SelectionStart + SelectionLength);
            ExecuteDeleteRange(SelectionStart, SelectionStart + SelectionLength, "DeleteNextWord");
            Log.Debug("[RichTextBox] ExecuteDeleteNextWord early exit: had selection");
            return;
        }

        var text = GetText();
        if (_caretIndex >= text.Length)
        {
            Log.Debug("[RichTextBox] ExecuteDeleteNextWord early exit: _caretIndex={CaretIndex} >= text.Length={TextLength}", _caretIndex, text.Length);
            return;
        }

        var end = GetDeleteNextWordBoundary(text, _caretIndex);
        Log.Debug("[RichTextBox] ExecuteDeleteNextWord computed boundary _caretIndex={CaretIndex} -> end={End}", _caretIndex, end);
        ExecuteDeleteRange(_caretIndex, end, "DeleteNextWord");
        Log.Debug("[RichTextBox] ExecuteDeleteNextWord exiting");
    }

    private void ExecuteMoveUpByLine()
    {
        Log.Debug("[RichTextBox] ExecuteMoveUpByLine entered, extendSelection=false");
        MoveCaretByLine(moveUp: true, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveUpByLine exiting");
    }

    private void ExecuteMoveDownByLine()
    {
        Log.Debug("[RichTextBox] ExecuteMoveDownByLine entered, extendSelection=false");
        MoveCaretByLine(moveUp: false, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveDownByLine exiting");
    }

    private void ExecuteMoveUpByPage()
    {
        Log.Debug("[RichTextBox] ExecuteMoveUpByPage entered, extendSelection=false");
        MoveCaretByPage(moveUp: true, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveUpByPage exiting");
    }

    private void ExecuteMoveDownByPage()
    {
        Log.Debug("[RichTextBox] ExecuteMoveDownByPage entered, extendSelection=false");
        MoveCaretByPage(moveUp: false, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveDownByPage exiting");
    }

    private void ExecuteMoveUpByParagraph()
    {
        Log.Debug("[RichTextBox] ExecuteMoveUpByParagraph entered, extendSelection=false");
        MoveCaretByParagraph(moveUp: true, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveUpByParagraph exiting");
    }

    private void ExecuteMoveDownByParagraph()
    {
        Log.Debug("[RichTextBox] ExecuteMoveDownByParagraph entered, extendSelection=false");
        MoveCaretByParagraph(moveUp: false, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveDownByParagraph exiting");
    }

    private void ExecuteMoveToLineStart()
    {
        Log.Debug("[RichTextBox] ExecuteMoveToLineStart entered, extendSelection=false");
        MoveCaretToLineBoundary(moveToLineStart: true, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveToLineStart exiting");
    }

    private void ExecuteMoveToLineEnd()
    {
        Log.Debug("[RichTextBox] ExecuteMoveToLineEnd entered, extendSelection=false");
        MoveCaretToLineBoundary(moveToLineStart: false, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveToLineEnd exiting");
    }

    private void ExecuteMoveToParagraphStart()
    {
        Log.Debug("[RichTextBox] ExecuteMoveToParagraphStart entered, extendSelection=false");
        MoveCaretToParagraphBoundary(moveToParagraphStart: true, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveToParagraphStart exiting");
    }

    private void ExecuteMoveToParagraphEnd()
    {
        Log.Debug("[RichTextBox] ExecuteMoveToParagraphEnd entered, extendSelection=false");
        MoveCaretToParagraphBoundary(moveToParagraphStart: false, extendSelection: false);
        Log.Debug("[RichTextBox] ExecuteMoveToParagraphEnd exiting");
    }

    private void ExecuteMoveToDocumentStart()
    {
        Log.Debug("[RichTextBox] ExecuteMoveToDocumentStart entered");
        SetCaret(0, extendSelection: false);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        Log.Debug("[RichTextBox] ExecuteMoveToDocumentStart set caret to 0, resetting blink and visibility");
        InvalidateVisual();
        Log.Debug("[RichTextBox] ExecuteMoveToDocumentStart exiting");
    }

    private void ExecuteMoveToDocumentEnd()
    {
        Log.Debug("[RichTextBox] ExecuteMoveToDocumentEnd entered");
        var textLength = GetText().Length;
        SetCaret(textLength, extendSelection: false);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        Log.Debug("[RichTextBox] ExecuteMoveToDocumentEnd set caret to {TextLength}, resetting blink and visibility", textLength);
        InvalidateVisual();
        Log.Debug("[RichTextBox] ExecuteMoveToDocumentEnd exiting");
    }

    private void ExecuteSelectUpByLine()
    {
        Log.Debug("[RichTextBox] ExecuteSelectUpByLine entered, extendSelection=true");
        MoveCaretByLine(moveUp: true, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectUpByLine exiting");
    }

    private void ExecuteSelectDownByLine()
    {
        Log.Debug("[RichTextBox] ExecuteSelectDownByLine entered, extendSelection=true");
        MoveCaretByLine(moveUp: false, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectDownByLine exiting");
    }

    private void ExecuteSelectUpByPage()
    {
        Log.Debug("[RichTextBox] ExecuteSelectUpByPage entered, extendSelection=true");
        MoveCaretByPage(moveUp: true, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectUpByPage exiting");
    }

    private void ExecuteSelectDownByPage()
    {
        Log.Debug("[RichTextBox] ExecuteSelectDownByPage entered, extendSelection=true");
        MoveCaretByPage(moveUp: false, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectDownByPage exiting");
    }

    private void ExecuteSelectUpByParagraph()
    {
        Log.Debug("[RichTextBox] ExecuteSelectUpByParagraph entered, extendSelection=true");
        MoveCaretByParagraph(moveUp: true, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectUpByParagraph exiting");
    }

    private void ExecuteSelectDownByParagraph()
    {
        Log.Debug("[RichTextBox] ExecuteSelectDownByParagraph entered, extendSelection=true");
        MoveCaretByParagraph(moveUp: false, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectDownByParagraph exiting");
    }

    private void ExecuteSelectToLineStart()
    {
        Log.Debug("[RichTextBox] ExecuteSelectToLineStart entered, extendSelection=true");
        MoveCaretToLineBoundary(moveToLineStart: true, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectToLineStart exiting");
    }

    private void ExecuteSelectToLineEnd()
    {
        Log.Debug("[RichTextBox] ExecuteSelectToLineEnd entered, extendSelection=true");
        MoveCaretToLineBoundary(moveToLineStart: false, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectToLineEnd exiting");
    }

    private void ExecuteSelectToParagraphStart()
    {
        Log.Debug("[RichTextBox] ExecuteSelectToParagraphStart entered, extendSelection=true");
        MoveCaretToParagraphBoundary(moveToParagraphStart: true, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectToParagraphStart exiting");
    }

    private void ExecuteSelectToParagraphEnd()
    {
        Log.Debug("[RichTextBox] ExecuteSelectToParagraphEnd entered, extendSelection=true");
        MoveCaretToParagraphBoundary(moveToParagraphStart: false, extendSelection: true);
        Log.Debug("[RichTextBox] ExecuteSelectToParagraphEnd exiting");
    }

    private void ExecuteSelectToDocumentStart()
    {
        Log.Debug("[RichTextBox] ExecuteSelectToDocumentStart entered");
        SetCaret(0, extendSelection: true);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        Log.Debug("[RichTextBox] ExecuteSelectToDocumentStart set caret to 0 with extendSelection=true, resetting blink and visibility");
        InvalidateVisual();
        Log.Debug("[RichTextBox] ExecuteSelectToDocumentStart exiting");
    }

    private void ExecuteSelectToDocumentEnd()
    {
        Log.Debug("[RichTextBox] ExecuteSelectToDocumentEnd entered");
        var textLength = GetText().Length;
        SetCaret(textLength, extendSelection: true);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        Log.Debug("[RichTextBox] ExecuteSelectToDocumentEnd set caret to {TextLength} with extendSelection=true, resetting blink and visibility", textLength);
        InvalidateVisual();
        Log.Debug("[RichTextBox] ExecuteSelectToDocumentEnd exiting");
    }

    private void SetCaret(int index, bool extendSelection)
    {
        Log.Debug("[RichTextBox] SetCaret entered with index={Index}, extendSelection={ExtendSelection}", index, extendSelection);
        var textLength = GetText().Length;
        var nextCaret = Math.Clamp(index, 0, textLength);
        if (nextCaret != index)
        {
            Log.Debug("[RichTextBox] SetCaret clamped index {Index} to {NextCaret}, textLength={TextLength}", index, nextCaret, textLength);
        }
        var nextAnchor = extendSelection ? _selectionAnchor : nextCaret;
        Log.Debug("[RichTextBox] SetCaret nextAnchor={NextAnchor}, nextCaret={NextCaret}", nextAnchor, nextCaret);
        UpdateSelectionState(nextAnchor, nextCaret, ensureCaretVisible: true);
        Log.Debug("[RichTextBox] SetCaret exiting");
    }

    private void MoveCaret(int delta, bool extendSelection)
    {
        Log.Debug("[RichTextBox] MoveCaret entered with delta={Delta}, extendSelection={ExtendSelection}, _caretIndex={CaretIndex}", delta, extendSelection, _caretIndex);
        var textLength = GetText().Length;
        var targetIndex = Math.Clamp(_caretIndex + delta, 0, textLength);
        Log.Debug("[RichTextBox] MoveCaret target index={TargetIndex}, clamped from _caretIndex={CaretIndex} + delta={Delta}, textLength={TextLength}", targetIndex, _caretIndex, delta, textLength);
        SetCaret(targetIndex, extendSelection);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        Log.Debug("[RichTextBox] MoveCaret resetting blink and visibility");
        InvalidateVisual();
        Log.Debug("[RichTextBox] MoveCaret exiting");
    }

    private void ClampSelectionToTextLength()
    {
        Log.Debug("[RichTextBox] ClampSelectionToTextLength entered");
        var length = GetText().Length;
        var clampedAnchor = Math.Clamp(_selectionAnchor, 0, length);
        var clampedCaret = Math.Clamp(_caretIndex, 0, length);
        Log.Debug("[RichTextBox] ClampSelectionToTextLength textLength={Length}, clamped anchor {_SelectionAnchor}->{ClampedAnchor}, clamped caret {_CaretIndex}->{ClampedCaret}", length, _selectionAnchor, clampedAnchor, _caretIndex, clampedCaret);
        UpdateSelectionState(clampedAnchor, clampedCaret, ensureCaretVisible: true);
        Log.Debug("[RichTextBox] ClampSelectionToTextLength exiting");
    }

    private void MoveCaretByWord(bool moveLeft, bool extendSelection)
    {
        Log.Debug("[RichTextBox] MoveCaretByWord entered with moveLeft={MoveLeft}, extendSelection={ExtendSelection}, _caretIndex={CaretIndex}", moveLeft, extendSelection, _caretIndex);
        var text = GetText();
        var target = GetWordBoundary(text, _caretIndex, moveLeft);
        Log.Debug("[RichTextBox] MoveCaretByWord word boundary target={Target}", target);
        SetCaret(target, extendSelection);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        Log.Debug("[RichTextBox] MoveCaretByWord resetting blink and visibility");
        InvalidateVisual();
        Log.Debug("[RichTextBox] MoveCaretByWord exiting");
    }

    private void ExecuteDeleteRange(int start, int end, string commandType)
    {
        Log.Debug("[RichTextBox] ExecuteDeleteRange entered with start={Start}, end={End}, commandType={CommandType}", start, end, commandType);
        var textLength = GetText().Length;
        var clampedStart = Math.Clamp(start, 0, textLength);
        var clampedEnd = Math.Clamp(end, clampedStart, textLength);
        Log.Debug("[RichTextBox] ExecuteDeleteRange clamped: start {Start}->{ClampedStart}, end {End}->{ClampedEnd}, textLength={TextLength}", start, clampedStart, end, clampedEnd, textLength);
        if (clampedEnd <= clampedStart)
        {
            Log.Debug("[RichTextBox] ExecuteDeleteRange early exit: clampedEnd={ClampedEnd} <= clampedStart={ClampedStart}", clampedEnd, clampedStart);
            return;
        }

        RecordOperation("Command", commandType);
        _selectionAnchor = clampedStart;
        _caretIndex = clampedEnd;
        Log.Debug("[RichTextBox] ExecuteDeleteRange set _selectionAnchor={SelectionAnchor}, _caretIndex={CaretIndex}", _selectionAnchor, _caretIndex);
        if (TryDeleteSelectionPreservingStructure(commandType, GroupingPolicy.DeletionBurst))
        {
            Log.Debug("[RichTextBox] ExecuteDeleteRange branch: TryDeleteSelectionPreservingStructure succeeded, returning early");
            RecordOperation("Branch", $"{commandType}->DeleteSelectionStructured");
            return;
        }

        Log.Debug("[RichTextBox] ExecuteDeleteRange branch: TryDeleteSelectionPreservingStructure failed, using ReplaceSelection");
        RecordOperation("Branch", $"{commandType}->DeleteSelection");
        ReplaceSelection(string.Empty, commandType, GroupingPolicy.DeletionBurst);
        Log.Debug("[RichTextBox] ExecuteDeleteRange exiting");
    }

    private void MoveCaretToLineBoundary(bool moveToLineStart, bool extendSelection)
    {
        Log.Debug("[RichTextBox] MoveCaretToLineBoundary entered with moveToLineStart={MoveToLineStart}, extendSelection={ExtendSelection}, _caretIndex={CaretIndex}", moveToLineStart, extendSelection, _caretIndex);
        var textRect = GetTextRect();
        Log.Debug("[RichTextBox] MoveCaretToLineBoundary textRect: Width={Width}, Height={Height}", textRect.Width, textRect.Height);
        var layout = BuildOrGetLayout(textRect.Width);
        var line = ResolveLineForOffset(layout, _caretIndex);
        var target = moveToLineStart ? line.StartOffset : line.StartOffset + line.Length;
        Log.Debug("[RichTextBox] MoveCaretToLineBoundary resolved line index={LineIndex}, line.StartOffset={StartOffset}, line.Length={Length}, target={Target}", line.Index, line.StartOffset, line.Length, target);
        SetCaret(target, extendSelection);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        Log.Debug("[RichTextBox] MoveCaretToLineBoundary resetting blink and visibility");
        InvalidateVisual();
        Log.Debug("[RichTextBox] MoveCaretToLineBoundary exiting");
    }

    private void MoveCaretByLine(bool moveUp, bool extendSelection)
    {
        Log.Debug("[RichTextBox] MoveCaretByLine entered with moveUp={MoveUp}, extendSelection={ExtendSelection}, _caretIndex={CaretIndex}", moveUp, extendSelection, _caretIndex);
        var textRect = GetTextRect();
        var layout = BuildOrGetLayout(textRect.Width);
        Log.Debug("[RichTextBox] MoveCaretByLine textRect: Width={Width}, Height={Height}, layout.Lines.Count={LineCount}", textRect.Width, textRect.Height, layout.Lines.Count);
        if (layout.Lines.Count == 0)
        {
            Log.Debug("[RichTextBox] MoveCaretByLine early exit: layout.Lines.Count={Count} == 0", layout.Lines.Count);
            return;
        }

        var currentLine = ResolveLineForOffset(layout, _caretIndex);
        var targetLineIndex = moveUp
            ? Math.Max(0, currentLine.Index - 1)
            : Math.Min(layout.Lines.Count - 1, currentLine.Index + 1);
        Log.Debug("[RichTextBox] MoveCaretByLine currentLine.Index={CurrentIndex}, targetLineIndex={TargetIndex}, Lines.Count={LineCount}", currentLine.Index, targetLineIndex, layout.Lines.Count);
        if (targetLineIndex == currentLine.Index)
        {
            Log.Debug("[RichTextBox] MoveCaretByLine early exit: targetLineIndex={TargetIndex} == currentLine.Index={CurrentIndex}", targetLineIndex, currentLine.Index);
            return;
        }

        var currentColumn = Math.Clamp(_caretIndex - currentLine.StartOffset, 0, currentLine.PrefixWidths.Length - 1);
        var desiredX = currentLine.TextStartX + currentLine.PrefixWidths[currentColumn];
        Log.Debug("[RichTextBox] MoveCaretByLine currentColumn={CurrentColumn}, desiredX={DesiredX}", currentColumn, desiredX);
        var targetLine = layout.Lines[targetLineIndex];
        var targetColumn = ResolveClosestColumnForX(targetLine, desiredX);
        var targetOffset = Math.Clamp(targetLine.StartOffset + targetColumn, 0, GetText().Length);
        Log.Debug("[RichTextBox] MoveCaretByLine targetLineIndex={TargetLineIndex}, targetColumn={TargetColumn}, targetOffset={TargetOffset}", targetLineIndex, targetColumn, targetOffset);
        SetCaret(targetOffset, extendSelection);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        EnsureCaretVisible();
        InvalidateVisual();
        Log.Debug("[RichTextBox] MoveCaretByLine exiting");
    }

    private void MoveCaretByPage(bool moveUp, bool extendSelection)
    {
        Log.Debug("[RichTextBox] MoveCaretByPage entered with moveUp={MoveUp}, extendSelection={ExtendSelection}, _caretIndex={CaretIndex}", moveUp, extendSelection, _caretIndex);
        var textRect = GetTextRect();
        Log.Debug("[RichTextBox] MoveCaretByPage textRect: Width={Width}, Height={Height}", textRect.Width, textRect.Height);
        if (textRect.Width <= 0f || textRect.Height <= 0f)
        {
            Log.Debug("[RichTextBox] MoveCaretByPage early exit: textRect.Width={Width} <= 0 or textRect.Height={Height} <= 0", textRect.Width, textRect.Height);
            return;
        }

        var layout = BuildOrGetLayout(textRect.Width);
        if (layout.Lines.Count == 0 || !layout.TryGetCaretPosition(_caretIndex, out var caret))
        {
            Log.Debug("[RichTextBox] MoveCaretByPage early exit: layout.Lines.Count={LineCount} == 0 or TryGetCaretPosition failed for _caretIndex={CaretIndex}", layout.Lines.Count, _caretIndex);
            return;
        }

        Log.Debug("[RichTextBox] MoveCaretByPage caret position: X={X}, Y={Y}", caret.X, caret.Y);
        var lineHeight = Math.Max(1f, UiTextRenderer.GetLineHeight(this, FontSize));
        var pageDelta = Math.Max(lineHeight, textRect.Height - lineHeight);
        Log.Debug("[RichTextBox] MoveCaretByPage lineHeight={LineHeight}, pageDelta={PageDelta}", lineHeight, pageDelta);
        var targetY = moveUp
            ? Math.Max(0f, caret.Y - pageDelta)
            : Math.Min(Math.Max(0f, layout.ContentHeight), caret.Y + pageDelta);
        Log.Debug("[RichTextBox] MoveCaretByPage targetY={TargetY}, moveUp={MoveUp}, layout.ContentHeight={ContentHeight}", targetY, moveUp, layout.ContentHeight);
        var target = layout.HitTestOffset(new Vector2(caret.X, targetY));
        Log.Debug("[RichTextBox] MoveCaretByPage hit-tested target offset={Target}", target);
        SetCaret(target, extendSelection);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        EnsureCaretVisible();
        InvalidateVisual();
        Log.Debug("[RichTextBox] MoveCaretByPage exiting");
    }

    private void MoveCaretByParagraph(bool moveUp, bool extendSelection)
    {
        Log.Debug("[RichTextBox] MoveCaretByParagraph entered with moveUp={MoveUp}, extendSelection={ExtendSelection}, _caretIndex={CaretIndex}", moveUp, extendSelection, _caretIndex);
        var entries = CollectParagraphEntries(Document);
        Log.Debug("[RichTextBox] MoveCaretByParagraph paragraph entries count={Count}", entries.Count);
        if (entries.Count == 0)
        {
            Log.Debug("[RichTextBox] MoveCaretByParagraph early exit: entries.Count={Count} == 0", entries.Count);
            return;
        }

        var currentIndex = ResolveParagraphIndexForOffset(entries, _caretIndex);
        var targetIndex = moveUp
            ? Math.Max(0, currentIndex - 1)
            : Math.Min(entries.Count - 1, currentIndex + 1);
        Log.Debug("[RichTextBox] MoveCaretByParagraph currentIndex={CurrentIndex}, targetIndex={TargetIndex}, entries.Count={Count}", currentIndex, targetIndex, entries.Count);
        if (targetIndex == currentIndex)
        {
            Log.Debug("[RichTextBox] MoveCaretByParagraph early exit: targetIndex={TargetIndex} == currentIndex={CurrentIndex}", targetIndex, currentIndex);
            return;
        }

        Log.Debug("[RichTextBox] MoveCaretByParagraph setting caret to paragraph {TargetIndex} StartOffset={StartOffset}", targetIndex, entries[targetIndex].StartOffset);
        SetCaret(entries[targetIndex].StartOffset, extendSelection);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        EnsureCaretVisible();
        InvalidateVisual();
        Log.Debug("[RichTextBox] MoveCaretByParagraph exiting");
    }

    private void MoveCaretToParagraphBoundary(bool moveToParagraphStart, bool extendSelection)
    {
        Log.Debug("[RichTextBox] MoveCaretToParagraphBoundary entered with moveToParagraphStart={MoveToParagraphStart}, extendSelection={ExtendSelection}, _caretIndex={CaretIndex}", moveToParagraphStart, extendSelection, _caretIndex);
        var entries = CollectParagraphEntries(Document);
        Log.Debug("[RichTextBox] MoveCaretToParagraphBoundary paragraph entries count={Count}", entries.Count);
        if (entries.Count == 0)
        {
            Log.Debug("[RichTextBox] MoveCaretToParagraphBoundary branch: entries.Count={Count} == 0, setting caret to 0", entries.Count);
            SetCaret(0, extendSelection);
            _caretBlinkSeconds = 0f;
            _isCaretVisible = true;
            InvalidateVisual();
            Log.Debug("[RichTextBox] MoveCaretToParagraphBoundary early exit: no paragraphs");
            return;
        }

        var entry = entries[ResolveParagraphIndexForOffset(entries, _caretIndex)];
        var target = moveToParagraphStart ? entry.StartOffset : entry.EndOffset;
        Log.Debug("[RichTextBox] MoveCaretToParagraphBoundary target offset={Target}, moveToParagraphStart={MoveToParagraphStart}, entry.StartOffset={StartOffset}, entry.EndOffset={EndOffset}", target, moveToParagraphStart, entry.StartOffset, entry.EndOffset);
        SetCaret(target, extendSelection);
        _caretBlinkSeconds = 0f;
        _isCaretVisible = true;
        EnsureCaretVisible();
        InvalidateVisual();
        Log.Debug("[RichTextBox] MoveCaretToParagraphBoundary exiting");
    }

    private static int ResolveParagraphIndexForOffset(IReadOnlyList<ParagraphSelectionEntry> entries, int offset)
    {
        Log.Debug("[RichTextBox] ResolveParagraphIndexForOffset entered with offset={Offset}, entries.Count={Count}", offset, entries.Count);
        for (var i = 0; i < entries.Count; i++)
        {
            Log.Debug("[RichTextBox] ResolveParagraphIndexForOffset loop i={I}: StartOffset={StartOffset}, EndOffset={EndOffset}", i, entries[i].StartOffset, entries[i].EndOffset);
            if (offset >= entries[i].StartOffset && offset <= entries[i].EndOffset)
            {
                Log.Debug("[RichTextBox] ResolveParagraphIndexForOffset found matching entry at i={I}", i);
                return i;
            }
        }

        var result = entries.Count - 1;
        Log.Debug("[RichTextBox] ResolveParagraphIndexForOffset no match found, returning entries.Count-1={Result}", result);
        return result;
    }

    private static int ResolveClosestColumnForX(DocumentLayoutLine line, float desiredX)
    {
        Log.Debug("[RichTextBox] ResolveClosestColumnForX entered with desiredX={DesiredX}, line.PrefixWidths.Length={Length}", desiredX, line.PrefixWidths.Length);
        if (line.PrefixWidths.Length == 0)
        {
            Log.Debug("[RichTextBox] ResolveClosestColumnForX early exit: line.PrefixWidths.Length={Length} == 0", line.PrefixWidths.Length);
            return 0;
        }

        var bestColumn = 0;
        var bestDistance = float.MaxValue;
        for (var i = 0; i < line.PrefixWidths.Length; i++)
        {
            var x = line.TextStartX + line.PrefixWidths[i];
            var distance = MathF.Abs(desiredX - x);
            Log.Debug("[RichTextBox] ResolveClosestColumnForX loop i={I}: x={X}, distance={Distance}, bestDistance={BestDistance}", i, x, distance, bestDistance);
            if (distance < bestDistance)
            {
                bestDistance = distance;
                bestColumn = i;
                Log.Debug("[RichTextBox] ResolveClosestColumnForX loop i={I}: new bestColumn={BestColumn}, bestDistance={BestDistance}", i, bestColumn, bestDistance);
            }
        }

        Log.Debug("[RichTextBox] ResolveClosestColumnForX exiting with bestColumn={BestColumn}", bestColumn);
        return bestColumn;
    }

    private static int GetWordBoundary(string text, int index, bool moveLeft)
    {
        Log.Debug("[RichTextBox] GetWordBoundary entered with index={Index}, moveLeft={MoveLeft}, text.Length={Length}", index, moveLeft, text.Length);
        var length = text.Length;
        var clamped = Math.Clamp(index, 0, length);
        if (clamped != index)
        {
            Log.Debug("[RichTextBox] GetWordBoundary clamped index {Index}->{Clamped}", index, clamped);
        }
        if (moveLeft)
        {
            if (clamped <= 0)
            {
                Log.Debug("[RichTextBox] GetWordBoundary moveLeft branch: clamped={Clamped} <= 0, returning 0", clamped);
                return 0;
            }

            var i = clamped;
            if (char.IsWhiteSpace(text[i - 1]))
            {
                Log.Debug("[RichTextBox] GetWordBoundary moveLeft: char at {Index} is whitespace, scanning left", i - 1);
                while (i > 0 && char.IsWhiteSpace(text[i - 1]))
                {
                    i--;
                }
            }
            else if (IsWordChar(text[i - 1]))
            {
                Log.Debug("[RichTextBox] GetWordBoundary moveLeft: char at {Index} is word char, scanning left", i - 1);
                while (i > 0 && IsWordChar(text[i - 1]))
                {
                    i--;
                }
            }
            else
            {
                Log.Debug("[RichTextBox] GetWordBoundary moveLeft: char at {Index} is punctuation, scanning punctuation then word chars", i - 1);
                while (i > 0 && IsPunctuationChar(text[i - 1]))
                {
                    i--;
                }

                while (i > 0 && IsWordChar(text[i - 1]))
                {
                    i--;
                }
            }

            Log.Debug("[RichTextBox] GetWordBoundary moveLeft result i={I}", i);
            return i;
        }

        if (clamped >= length)
        {
            Log.Debug("[RichTextBox] GetWordBoundary !moveLeft branch: clamped={Clamped} >= length={Length}, returning length", clamped, length);
            return length;
        }

        var j = clamped;
        if (char.IsWhiteSpace(text[j]))
        {
            Log.Debug("[RichTextBox] GetWordBoundary !moveLeft: char at {Index} is whitespace, scanning right", j);
            while (j < length && char.IsWhiteSpace(text[j]))
            {
                j++;
            }
        }
        else if (IsWordChar(text[j]))
        {
            Log.Debug("[RichTextBox] GetWordBoundary !moveLeft: char at {Index} is word char, scanning right then punctuation", j);
            while (j < length && IsWordChar(text[j]))
            {
                j++;
            }

            while (j < length && IsPunctuationChar(text[j]))
            {
                j++;
            }
        }
        else
        {
            Log.Debug("[RichTextBox] GetWordBoundary !moveLeft: char at {Index} is punctuation, scanning right", j);
            while (j < length && IsPunctuationChar(text[j]))
            {
                j++;
            }
        }

        Log.Debug("[RichTextBox] GetWordBoundary !moveLeft result j={J}", j);
        return j;
    }

    private static bool IsWordChar(char c)
    {
        var result = char.IsLetterOrDigit(c) || c == '_';
        Log.Debug("[RichTextBox] IsWordChar c={C} -> {Result}", c, result);
        return result;
    }

    private static bool IsPunctuationChar(char c)
    {
        var result = !char.IsWhiteSpace(c) && !IsWordChar(c);
        Log.Debug("[RichTextBox] IsPunctuationChar c={C} -> {Result}", c, result);
        return result;
    }

    private static int GetDeletePreviousWordBoundary(string text, int index)
    {
        Log.Debug("[RichTextBox] GetDeletePreviousWordBoundary entered with index={Index}, text.Length={Length}", index, text.Length);
        var i = Math.Clamp(index, 0, text.Length);
        Log.Debug("[RichTextBox] GetDeletePreviousWordBoundary clamped index {Index}->{I}", index, i);
        while (i > 0 && char.IsWhiteSpace(text[i - 1]))
        {
            i--;
        }

        while (i > 0 && IsWordChar(text[i - 1]))
        {
            i--;
        }

        Log.Debug("[RichTextBox] GetDeletePreviousWordBoundary exiting with i={I}", i);
        return i;
    }

    private static int GetDeleteNextWordBoundary(string text, int index)
    {
        Log.Debug("[RichTextBox] GetDeleteNextWordBoundary entered with index={Index}, text.Length={Length}", index, text.Length);
        var i = Math.Clamp(index, 0, text.Length);
        Log.Debug("[RichTextBox] GetDeleteNextWordBoundary clamped index {Index}->{I}", index, i);
        while (i < text.Length && char.IsWhiteSpace(text[i]))
        {
            i++;
        }

        while (i < text.Length && IsWordChar(text[i]))
        {
            i++;
        }

        Log.Debug("[RichTextBox] GetDeleteNextWordBoundary exiting with i={I}", i);
        return i;
    }

    private DocumentLayoutLine ResolveLineForOffset(DocumentLayoutResult layout, int offset)
    {
        Log.Debug("[RichTextBox] ResolveLineForOffset entered with offset={Offset}, layout.Lines.Count={Count}, layout.TextLength={TextLength}", offset, layout.Lines.Count, layout.TextLength);
        if (layout.Lines.Count == 0)
        {
            Log.Debug("[RichTextBox] ResolveLineForOffset early exit: layout.Lines.Count={Count} == 0, returning empty line", layout.Lines.Count);
            return new DocumentLayoutLine
            {
                Index = 0,
                StartOffset = 0,
                Length = 0,
                Text = string.Empty,
                TextStartX = 0f,
                Bounds = new LayoutRect(0f, 0f, 0f, UiTextRenderer.GetLineHeight(this, FontSize)),
                Runs = Array.Empty<DocumentLayoutRun>(),
                PrefixWidths = [0f]
            };
        }

        var clamped = Math.Clamp(offset, 0, layout.TextLength);
        if (clamped != offset)
        {
            Log.Debug("[RichTextBox] ResolveLineForOffset clamped offset {Offset}->{Clamped}, layout.TextLength={TextLength}", offset, clamped, layout.TextLength);
        }
        for (var i = 0; i < layout.Lines.Count; i++)
        {
            var line = layout.Lines[i];
            var end = line.StartOffset + line.Length;
            Log.Debug("[RichTextBox] ResolveLineForOffset loop i={I}: line.StartOffset={StartOffset}, line.Length={Length}, end={End}", i, line.StartOffset, line.Length, end);
            if (clamped <= end)
            {
                Log.Debug("[RichTextBox] ResolveLineForOffset found line at i={I}, clamped={Clamped} <= end={End}", i, clamped, end);
                return line;
            }
        }

        var result = layout.Lines[layout.Lines.Count - 1];
        Log.Debug("[RichTextBox] ResolveLineForOffset no line matched, returning last line index={Index}", result.Index);
        return result;
    }

    private void EnsureCaretVisible()
    {
        Log.Debug("[RichTextBox] EnsureCaretVisible entered, _caretIndex={CaretIndex}, _horizontalOffset={HOffset}, _verticalOffset={VOffset}", _caretIndex, _horizontalOffset, _verticalOffset);
        var textRect = GetTextRect();
        Log.Debug("[RichTextBox] EnsureCaretVisible textRect: X={X}, Y={Y}, Width={Width}, Height={Height}", textRect.X, textRect.Y, textRect.Width, textRect.Height);
        if (textRect.Width <= 0f || textRect.Height <= 0f)
        {
            Log.Debug("[RichTextBox] EnsureCaretVisible early exit: textRect.Width={Width} <= 0 or textRect.Height={Height} <= 0", textRect.Width, textRect.Height);
            return;
        }

        var layout = BuildOrGetLayout(textRect.Width);
        if (!layout.TryGetCaretPosition(_caretIndex, out var caret))
        {
            Log.Debug("[RichTextBox] EnsureCaretVisible early exit: TryGetCaretPosition failed for _caretIndex={CaretIndex}", _caretIndex);
            return;
        }

        Log.Debug("[RichTextBox] EnsureCaretVisible caret position: X={X}, Y={Y}", caret.X, caret.Y);
        var lineHeight = Math.Max(1f, UiTextRenderer.GetLineHeight(this, FontSize));
        var changed = false;
        var visibleX = caret.X - _horizontalOffset;
        Log.Debug("[RichTextBox] EnsureCaretVisible visibleX={VisibleX} = caret.X({X}) - _horizontalOffset({Offset})", visibleX, caret.X, _horizontalOffset);
        if (visibleX < 0f)
        {
            _horizontalOffset = caret.X;
            changed = true;
            Log.Debug("[RichTextBox] EnsureCaretVisible horizontal adjust: visibleX={VisibleX} < 0, _horizontalOffset -> {Offset}", visibleX, _horizontalOffset);
        }
        else if (visibleX > Math.Max(0f, textRect.Width - 2f))
        {
            _horizontalOffset = Math.Max(0f, caret.X - textRect.Width + 2f);
            changed = true;
            Log.Debug("[RichTextBox] EnsureCaretVisible horizontal adjust: visibleX={VisibleX} > textRect.Width-2={MaxX}, _horizontalOffset -> {Offset}", visibleX, Math.Max(0f, textRect.Width - 2f), _horizontalOffset);
        }

        var visibleY = caret.Y - _verticalOffset;
        Log.Debug("[RichTextBox] EnsureCaretVisible visibleY={VisibleY} = caret.Y({Y}) - _verticalOffset({Offset})", visibleY, caret.Y, _verticalOffset);
        if (visibleY < 0f)
        {
            _verticalOffset = caret.Y;
            changed = true;
            Log.Debug("[RichTextBox] EnsureCaretVisible vertical adjust: visibleY={VisibleY} < 0, _verticalOffset -> {Offset}", visibleY, _verticalOffset);
        }
        else if (visibleY + lineHeight > textRect.Height)
        {
            _verticalOffset = Math.Max(0f, caret.Y + lineHeight - textRect.Height);
            changed = true;
            Log.Debug("[RichTextBox] EnsureCaretVisible vertical adjust: visibleY({VisibleY}) + lineHeight({LineHeight}) > textRect.Height({Height}), _verticalOffset -> {Offset}", visibleY, lineHeight, textRect.Height, _verticalOffset);
        }

        ClampScrollOffsets(layout, textRect);
        if (changed)
        {
            Log.Debug("[RichTextBox] EnsureCaretVisible scroll changed, invalidating with reason CaretBlink");
            InvalidateVisualWithReason("CaretBlink");
        }
        else
        {
            Log.Debug("[RichTextBox] EnsureCaretVisible no scroll change");
        }
        Log.Debug("[RichTextBox] EnsureCaretVisible exiting, changed={Changed}, _horizontalOffset={HOffset}, _verticalOffset={VOffset}", changed, _horizontalOffset, _verticalOffset);
    }

    private void ClampScrollOffsets(DocumentLayoutResult layout, LayoutRect textRect)
    {
        Log.Debug("[RichTextBox] ClampScrollOffsets entered, _horizontalOffset={HOffset}, _verticalOffset={VOffset}, layout.ContentWidth={ContentWidth}, layout.ContentHeight={ContentHeight}, textRect.Width={RectWidth}, textRect.Height={RectHeight}", _horizontalOffset, _verticalOffset, layout.ContentWidth, layout.ContentHeight, textRect.Width, textRect.Height);
        var maxX = Math.Max(0f, layout.ContentWidth - textRect.Width);
        var maxY = Math.Max(0f, layout.ContentHeight - textRect.Height);
        var prevH = _horizontalOffset;
        var prevV = _verticalOffset;
        _horizontalOffset = Math.Clamp(_horizontalOffset, 0f, maxX);
        _verticalOffset = Math.Clamp(_verticalOffset, 0f, maxY);
        Log.Debug("[RichTextBox] ClampScrollOffsets maxX={MaxX}, maxY={MaxY}, _horizontalOffset {PrevH}->{HOffset}, _verticalOffset {PrevV}->{VOffset}", maxX, maxY, prevH, _horizontalOffset, prevV, _verticalOffset);
        Log.Debug("[RichTextBox] ClampScrollOffsets exiting");
    }

    private void SelectWordAt(int index)
    {
        Log.Debug("[RichTextBox] SelectWordAt entered with index={Index}", index);
        var text = GetText();
        Log.Debug("[RichTextBox] SelectWordAt text.Length={Length}", text.Length);
        if (text.Length == 0)
        {
            Log.Debug("[RichTextBox] SelectWordAt early exit: text.Length={Length} == 0", text.Length);
            UpdateSelectionState(0, 0, ensureCaretVisible: false);
            return;
        }

        var clamped = Math.Clamp(index, 0, Math.Max(0, text.Length - 1));
        if (clamped != index)
        {
            Log.Debug("[RichTextBox] SelectWordAt clamped index {Index}->{Clamped}, text.Length={Length}", index, clamped, text.Length);
        }
        if (char.IsWhiteSpace(text[clamped]))
        {
            if (text[clamped] == '\n')
            {
                Log.Debug("[RichTextBox] SelectWordAt branch: char at clamped={Clamped} is newline, selecting empty range", clamped);
                UpdateSelectionState(clamped, clamped, ensureCaretVisible: false);
                Log.Debug("[RichTextBox] SelectWordAt early exit: newline character");
                return;
            }

            Log.Debug("[RichTextBox] SelectWordAt branch: char at clamped={Clamped} is whitespace, selecting single char range {Clamped}-{End}", clamped, Math.Min(text.Length, clamped + 1));
            UpdateSelectionState(clamped, Math.Min(text.Length, clamped + 1), ensureCaretVisible: false);
            Log.Debug("[RichTextBox] SelectWordAt early exit: whitespace character");
            return;
        }

        var start = clamped;
        while (start > 0 && !char.IsWhiteSpace(text[start - 1]))
        {
            start--;
        }
        Log.Debug("[RichTextBox] SelectWordAt word start={Start} (scanning left from clamped={Clamped})", start, clamped);

        var end = clamped;
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }
        Log.Debug("[RichTextBox] SelectWordAt word end={End} (scanning right from clamped={Clamped}), selecting {Start}-{End}", end, clamped, start, end);

        UpdateSelectionState(start, end, ensureCaretVisible: true);
        Log.Debug("[RichTextBox] SelectWordAt exiting");
    }

    private void SelectParagraphAt(int index)
    {
        Log.Debug("[RichTextBox] SelectParagraphAt entered with index={Index}", index);
        var entries = CollectParagraphEntries(Document);
        Log.Debug("[RichTextBox] SelectParagraphAt paragraph entries count={Count}", entries.Count);
        if (entries.Count == 0)
        {
            Log.Debug("[RichTextBox] SelectParagraphAt early exit: entries.Count={Count} == 0", entries.Count);
            UpdateSelectionState(0, 0, ensureCaretVisible: false);
            return;
        }

        var maxOffset = Math.Max(0, entries[entries.Count - 1].EndOffset);
        var clamped = Math.Clamp(index, 0, maxOffset);
        if (clamped != index)
        {
            Log.Debug("[RichTextBox] SelectParagraphAt clamped index {Index}->{Clamped}, maxOffset={MaxOffset}", index, clamped, maxOffset);
        }
        for (var i = 0; i < entries.Count; i++)
        {
            Log.Debug("[RichTextBox] SelectParagraphAt loop i={I}: StartOffset={StartOffset}, EndOffset={EndOffset}", i, entries[i].StartOffset, entries[i].EndOffset);
            if (clamped < entries[i].StartOffset || clamped > entries[i].EndOffset)
            {
                Log.Debug("[RichTextBox] SelectParagraphAt loop i={I}: clamped={Clamped} outside [{StartOffset}, {EndOffset}], continuing", i, clamped, entries[i].StartOffset, entries[i].EndOffset);
                continue;
            }

            Log.Debug("[RichTextBox] SelectParagraphAt found matching paragraph at i={I}, selecting {StartOffset}-{EndOffset}", i, entries[i].StartOffset, entries[i].EndOffset);
            UpdateSelectionState(entries[i].StartOffset, entries[i].EndOffset, ensureCaretVisible: true);
            Log.Debug("[RichTextBox] SelectParagraphAt early exit: found paragraph at i={I}", i);
            return;
        }

        var lastEntry = entries[entries.Count - 1];
        Log.Debug("[RichTextBox] SelectParagraphAt no paragraph matched, selecting last entry {StartOffset}-{EndOffset}", lastEntry.StartOffset, lastEntry.EndOffset);
        UpdateSelectionState(lastEntry.StartOffset, lastEntry.EndOffset, ensureCaretVisible: true);
        Log.Debug("[RichTextBox] SelectParagraphAt exiting");
    }

    private void UpdatePointerClickCount(Vector2 pointerPosition)
    {
        Log.Debug("[RichTextBox] UpdatePointerClickCount entered with pointerPosition={X},{Y}", pointerPosition.X, pointerPosition.Y);
        var now = DateTime.UtcNow;
        var index = GetTextIndexFromPoint(pointerPosition);
        var withinWindow = (now - _lastPointerDownUtc).TotalMilliseconds <= MultiClickWindowMs;
        Log.Debug("[RichTextBox] UpdatePointerClickCount index={Index}, withinWindow={WithinWindow}, elapsedMs={ElapsedMs}, MultiClickWindowMs={WindowMs}", index, withinWindow, (now - _lastPointerDownUtc).TotalMilliseconds, MultiClickWindowMs);
        if (withinWindow && Math.Abs(index - _lastPointerDownIndex) <= 1)
        {
            _pointerClickCount = Math.Min(3, _pointerClickCount + 1);
            Log.Debug("[RichTextBox] UpdatePointerClickCount branch: incrementing click count to {Count}", _pointerClickCount);
        }
        else
        {
            _pointerClickCount = 1;
            Log.Debug("[RichTextBox] UpdatePointerClickCount branch: resetting click count to 1 (outside window or index diff > 1)");
        }

        _lastPointerDownUtc = now;
        _lastPointerDownIndex = index;
        Log.Debug("[RichTextBox] UpdatePointerClickCount exiting, _pointerClickCount={Count}, _lastPointerDownIndex={Index}", _pointerClickCount, _lastPointerDownIndex);
    }

    private void AutoScrollForPointer(ref Vector2 pointer)
    {
        Log.Debug("[RichTextBox] AutoScrollForPointer entered with pointer={X},{Y}", pointer.X, pointer.Y);
        var textRect = GetTextRect();
        var layout = BuildOrGetLayout(textRect.Width);
        var changed = false;
        Log.Debug("[RichTextBox] AutoScrollForPointer textRect: X={X}, Y={Y}, Width={Width}, Height={Height}", textRect.X, textRect.Y, textRect.Width, textRect.Height);
        if (pointer.Y < textRect.Y)
        {
            _verticalOffset = Math.Max(0f, _verticalOffset - PointerAutoScrollStep);
            changed = true;
            Log.Debug("[RichTextBox] AutoScrollForPointer branch: pointer.Y({PY}) < textRect.Y({Y}), scrolling up, _verticalOffset -> {VOffset}", pointer.Y, textRect.Y, _verticalOffset);
        }
        else if (pointer.Y > textRect.Y + textRect.Height)
        {
            _verticalOffset += PointerAutoScrollStep;
            changed = true;
            Log.Debug("[RichTextBox] AutoScrollForPointer branch: pointer.Y({PY}) > textRect.Y({Y}) + textRect.Height({H}), scrolling down, _verticalOffset -> {VOffset}", pointer.Y, textRect.Y, textRect.Height, _verticalOffset);
        }
        else
        {
            Log.Debug("[RichTextBox] AutoScrollForPointer: pointer.Y within vertical bounds, no vertical scroll");
        }

        if (pointer.X < textRect.X)
        {
            _horizontalOffset = Math.Max(0f, _horizontalOffset - PointerAutoScrollStep);
            changed = true;
            Log.Debug("[RichTextBox] AutoScrollForPointer branch: pointer.X({PX}) < textRect.X({X}), scrolling left, _horizontalOffset -> {HOffset}", pointer.X, textRect.X, _horizontalOffset);
        }
        else if (pointer.X > textRect.X + textRect.Width)
        {
            _horizontalOffset += PointerAutoScrollStep;
            changed = true;
            Log.Debug("[RichTextBox] AutoScrollForPointer branch: pointer.X({PX}) > textRect.X({X}) + textRect.Width({W}), scrolling right, _horizontalOffset -> {HOffset}", pointer.X, textRect.X, textRect.Width, _horizontalOffset);
        }
        else
        {
            Log.Debug("[RichTextBox] AutoScrollForPointer: pointer.X within horizontal bounds, no horizontal scroll");
        }

        ClampScrollOffsets(layout, textRect);
        pointer = new Vector2(
            Math.Clamp(pointer.X, textRect.X, textRect.X + textRect.Width),
            Math.Clamp(pointer.Y, textRect.Y, textRect.Y + textRect.Height));
        Log.Debug("[RichTextBox] AutoScrollForPointer clamped pointer -> {X},{Y}", pointer.X, pointer.Y);
        if (changed)
        {
            Log.Debug("[RichTextBox] AutoScrollForPointer scroll changed, invalidating visual");
            InvalidateVisual();
        }
        else
        {
            Log.Debug("[RichTextBox] AutoScrollForPointer: no scroll change");
        }
        Log.Debug("[RichTextBox] AutoScrollForPointer exiting");
    }
}
