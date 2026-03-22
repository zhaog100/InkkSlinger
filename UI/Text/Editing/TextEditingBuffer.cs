using System;
using System.Collections.Generic;
using System.Text;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class TextEditingBuffer
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TextEditingBuffer>();

    private string _originalText = string.Empty;
    private readonly StringBuilder _addBuffer = new();
    private readonly List<Piece> _pieces = [];
    private int _length;
    private int _lineBreakCount;
    private int _caretIndex;
    private int _selectionAnchor;
    private string? _textCache;
    private TextEditDelta _lastEditDelta = TextEditDelta.None;
    private int _textMaterializationCount;

    public string Text
    {
        get
        {
            Log.Debug("[TextEditingBuffer] Text property getter accessed, _textCache={HasCache}", _textCache != null);

            if (_textCache != null)
            {
                Log.Debug("[TextEditingBuffer] Text property returning cached value");
                return _textCache;
            }

            if (_length == 0)
            {
                _textCache = string.Empty;
                Log.Debug("[TextEditingBuffer] Text property returning empty string (length=0)");
                return _textCache;
            }

            _textMaterializationCount++;
            Log.Debug("[TextEditingBuffer] Text materializing, materializationCount={Count}, pieceCount={PieceCount}",
                _textMaterializationCount, _pieces.Count);

            var builder = new StringBuilder(_length);
            foreach (var piece in _pieces)
            {
                Log.Debug("[TextEditingBuffer] Text getter iterating piece: source={Source}, start={Start}, length={Length}",
                    piece.Source, piece.Start, piece.Length);

                if (piece.Length <= 0)
                {
                    Log.Debug("[TextEditingBuffer] Skipping piece with length <= 0");
                    continue;
                }

                var source = piece.Source == PieceSource.Original ? _originalText : null;
                if (source != null)
                {
                    Log.Debug("[TextEditingBuffer] Appending from original text, piece.Start={Start}, piece.Length={Length}",
                        piece.Start, piece.Length);
                    builder.Append(source, piece.Start, piece.Length);
                    continue;
                }

                for (var i = 0; i < piece.Length; i++)
                {
                    builder.Append(_addBuffer[piece.Start + i]);
                }
            }

            _textCache = builder.ToString();
            Log.Debug("[TextEditingBuffer] Text property returning built string, length={Length}", _textCache.Length);
            return _textCache;
        }
    }

    public int CaretIndex => _caretIndex;

    public int Length => _length;

    public int LogicalLineCount => _length == 0 ? 0 : _lineBreakCount + 1;

    public TextSelection Selection => new(_selectionAnchor, _caretIndex);

    public bool HasSelection => _selectionAnchor != _caretIndex;

    public TextEditDelta LastEditDelta => _lastEditDelta;

    public int PieceCount => _pieces.Count;

    public string GetSelectedText()
    {
        Log.Debug("[TextEditingBuffer] GetSelectedText called, HasSelection={HasSelection}", HasSelection);

        if (!HasSelection)
        {
            Log.Debug("[TextEditingBuffer] GetSelectedText early return - no selection");
            return string.Empty;
        }

        var selection = Selection;
        Log.Debug("[TextEditingBuffer] GetSelectedText selection: start={Start}, length={Length}",
            selection.Start, selection.Length);

        var result = BuildRangeText(selection.Start, selection.Length);
        Log.Debug("[TextEditingBuffer] GetSelectedText returning text of length {Length}", result.Length);
        return result;
    }

    public void SetText(string? text, bool preserveCaret = true)
    {
        Log.Information("[TextEditingBuffer] SetText called, textLength={TextLength}, preserveCaret={PreserveCaret}",
            text?.Length ?? 0, preserveCaret);

        var oldLength = _length;
        _originalText = text ?? string.Empty;
        Log.Debug("[TextEditingBuffer] SetText _originalText assigned, length={Length}", _originalText.Length);

        Log.Debug("[TextEditingBuffer] SetText clearing _addBuffer and _pieces");
        _addBuffer.Clear();
        _pieces.Clear();

        if (_originalText.Length > 0)
        {
            Log.Debug("[TextEditingBuffer] SetText adding original piece: start=0, length={Length}", _originalText.Length);
            _pieces.Add(new Piece(PieceSource.Original, 0, _originalText.Length));
        }

        _length = _originalText.Length;
        _lineBreakCount = CountLineBreaks(_originalText.AsSpan());
        Log.Debug("[TextEditingBuffer] SetText new state: length={Length}, lineBreakCount={LineBreaks}",
            _length, _lineBreakCount);

        InvalidateTextCache();
        _lastEditDelta = new TextEditDelta(0, oldLength, _length, _originalText, _originalText, IsValid: true);
        Log.Debug("[TextEditingBuffer] SetText edit delta created: oldLength={OldLength}, newLength={NewLength}",
            oldLength, _length);

        if (!preserveCaret)
        {
            _caretIndex = _length;
            _selectionAnchor = _caretIndex;
            Log.Debug("[TextEditingBuffer] SetText caret reset to end: index={Index}", _caretIndex);
            return;
        }

        _caretIndex = ClampIndex(_caretIndex);
        _selectionAnchor = ClampIndex(_selectionAnchor);
        Log.Debug("[TextEditingBuffer] SetText caret preserved and clamped: caretIndex={CaretIndex}, anchor={Anchor}",
            _caretIndex, _selectionAnchor);
    }

    public void SetCaret(int index, bool extendSelection)
    {
        Log.Debug("[TextEditingBuffer] SetCaret called, index={Index}, extendSelection={ExtendSelection}",
            index, extendSelection);

        var clampedIndex = ClampIndex(index);
        Log.Debug("[TextEditingBuffer] SetCaret clamped index: original={Original}, clamped={Clamped}",
            index, clampedIndex);

        _caretIndex = clampedIndex;

        if (!extendSelection)
        {
            _selectionAnchor = clampedIndex;
            Log.Debug("[TextEditingBuffer] SetCaret selection anchor reset to {Anchor}", _selectionAnchor);
        }
    }

    public void SelectAll()
    {
        Log.Debug("[TextEditingBuffer] SelectAll called, currentLength={Length}", _length);

        _selectionAnchor = 0;
        _caretIndex = _length;
        Log.Information("[TextEditingBuffer] SelectAll completed, selection: anchor=0, caret={CaretIndex}", _caretIndex);
    }

    public bool MoveCaretLeft(bool extendSelection, bool byWord)
    {
        Log.Debug("[TextEditingBuffer] MoveCaretLeft called, caretIndex={CaretIndex}, extendSelection={ExtendSelection}, byWord={ByWord}",
            _caretIndex, extendSelection, byWord);

        if (_caretIndex == 0 && (!HasSelection || extendSelection))
        {
            Log.Debug("[TextEditingBuffer] MoveCaretLeft early return - at beginning");
            return false;
        }

        var next = byWord
            ? FindPreviousWordBoundary(_caretIndex)
            : _caretIndex - 1;

        Log.Debug("[TextEditingBuffer] MoveCaretLeft initial next position: {Next}, byWord={ByWord}", next, byWord);

        if (!extendSelection && HasSelection)
        {
            next = Selection.Start;
            Log.Debug("[TextEditingBuffer] MoveCaretLeft clearing selection, next={Next}", next);
        }

        SetCaret(next, extendSelection);
        Log.Information("[TextEditingBuffer] MoveCaretLeft completed, newPosition={Next}", next);
        return true;
    }

    public bool MoveCaretRight(bool extendSelection, bool byWord)
    {
        Log.Debug("[TextEditingBuffer] MoveCaretRight called, caretIndex={CaretIndex}, extendSelection={ExtendSelection}, byWord={ByWord}",
            _caretIndex, extendSelection, byWord);

        if (_caretIndex == _length && (!HasSelection || extendSelection))
        {
            Log.Debug("[TextEditingBuffer] MoveCaretRight early return - at end");
            return false;
        }

        var next = byWord
            ? FindNextWordBoundary(_caretIndex)
            : _caretIndex + 1;

        Log.Debug("[TextEditingBuffer] MoveCaretRight initial next position: {Next}, byWord={ByWord}", next, byWord);

        if (!extendSelection && HasSelection)
        {
            next = Selection.End;
            Log.Debug("[TextEditingBuffer] MoveCaretRight clearing selection, next={Next}", next);
        }

        SetCaret(next, extendSelection);
        Log.Information("[TextEditingBuffer] MoveCaretRight completed, newPosition={Next}", next);
        return true;
    }

    public bool MoveCaretHome(bool extendSelection)
    {
        Log.Debug("[TextEditingBuffer] MoveCaretHome called, caretIndex={CaretIndex}, extendSelection={ExtendSelection}",
            _caretIndex, extendSelection);

        if (_caretIndex == 0 && (!HasSelection || extendSelection))
        {
            Log.Debug("[TextEditingBuffer] MoveCaretHome early return - already at home");
            return false;
        }

        SetCaret(0, extendSelection);
        Log.Information("[TextEditingBuffer] MoveCaretHome completed, newPosition=0");
        return true;
    }

    public bool MoveCaretEnd(bool extendSelection)
    {
        Log.Debug("[TextEditingBuffer] MoveCaretEnd called, caretIndex={CaretIndex}, extendSelection={ExtendSelection}",
            _caretIndex, extendSelection);

        if (_caretIndex == _length && (!HasSelection || extendSelection))
        {
            Log.Debug("[TextEditingBuffer] MoveCaretEnd early return - already at end");
            return false;
        }

        SetCaret(_length, extendSelection);
        Log.Information("[TextEditingBuffer] MoveCaretEnd completed, newPosition={Length}", _length);
        return true;
    }

    public bool InsertText(string text)
    {
        Log.Debug("[TextEditingBuffer] InsertText called, textLength={TextLength}, caretIndex={CaretIndex}",
            text?.Length ?? 0, _caretIndex);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[TextEditingBuffer] InsertText early return - text is null or empty");
            return false;
        }

        var selection = Selection;
        var insertAt = _caretIndex;
        var replacedLength = 0;
        var removedText = string.Empty;

        if (!selection.IsEmpty)
        {
            replacedLength = selection.Length;
            removedText = BuildRangeText(selection.Start, selection.Length);
            Log.Debug("[TextEditingBuffer] InsertText replacing selection: start={Start}, length={Length}",
                selection.Start, selection.Length);

            DeleteRange(selection.Start, selection.Length);
            insertAt = selection.Start;
        }

        Log.Debug("[TextEditingBuffer] InsertText inserting at index={Index}, textLength={Length}",
            insertAt, text.Length);

        InsertRange(insertAt, text);
        _caretIndex = insertAt + text.Length;
        _selectionAnchor = _caretIndex;
        _lastEditDelta = new TextEditDelta(insertAt, replacedLength, text.Length, text, removedText, IsValid: true);

        Log.Information("[TextEditingBuffer] InsertText completed, newCaretIndex={CaretIndex}, replacedLength={ReplacedLength}",
            _caretIndex, replacedLength);
        return true;
    }

    public bool Backspace(bool byWord)
    {
        Log.Debug("[TextEditingBuffer] Backspace called, byWord={ByWord}, caretIndex={CaretIndex}",
            byWord, _caretIndex);

        if (DeleteSelectionIfPresent())
        {
            Log.Debug("[TextEditingBuffer] Backspace deleted selection");
            return true;
        }

        if (_caretIndex == 0)
        {
            Log.Debug("[TextEditingBuffer] Backspace early return - at beginning");
            return false;
        }

        var start = byWord
            ? FindPreviousWordBoundary(_caretIndex)
            : _caretIndex - 1;

        var length = _caretIndex - start;
        Log.Debug("[TextEditingBuffer] Backspace deleting range: start={Start}, length={Length}", start, length);

        var removedText = BuildRangeText(start, length);
        DeleteRange(start, length);
        _caretIndex = start;
        _selectionAnchor = _caretIndex;
        _lastEditDelta = new TextEditDelta(start, length, 0, string.Empty, removedText, IsValid: true);

        Log.Information("[TextEditingBuffer] Backspace completed, newCaretIndex={CaretIndex}", _caretIndex);
        return true;
    }

    public bool Delete(bool byWord)
    {
        Log.Debug("[TextEditingBuffer] Delete called, byWord={ByWord}, caretIndex={CaretIndex}",
            byWord, _caretIndex);

        if (DeleteSelectionIfPresent())
        {
            Log.Debug("[TextEditingBuffer] Delete deleted selection");
            return true;
        }

        if (_caretIndex >= _length)
        {
            Log.Debug("[TextEditingBuffer] Delete early return - at end");
            return false;
        }

        var end = byWord
            ? FindNextWordBoundary(_caretIndex)
            : _caretIndex + 1;

        var removed = end - _caretIndex;
        Log.Debug("[TextEditingBuffer] Delete deleting range: start={Start}, length={Length}", _caretIndex, removed);

        var removedText = BuildRangeText(_caretIndex, removed);
        DeleteRange(_caretIndex, removed);
        _selectionAnchor = _caretIndex;
        _lastEditDelta = new TextEditDelta(_caretIndex, removed, 0, string.Empty, removedText, IsValid: true);

        Log.Information("[TextEditingBuffer] Delete completed");
        return true;
    }

    public bool DeleteSelectionIfPresent()
    {
        Log.Debug("[TextEditingBuffer] DeleteSelectionIfPresent called, HasSelection={HasSelection}", HasSelection);

        if (!HasSelection)
        {
            Log.Debug("[TextEditingBuffer] DeleteSelectionIfPresent early return - no selection");
            return false;
        }

        var selection = Selection;
        Log.Debug("[TextEditingBuffer] DeleteSelectionIfPresent deleting range: start={Start}, length={Length}",
            selection.Start, selection.Length);

        var removedText = BuildRangeText(selection.Start, selection.Length);
        DeleteRange(selection.Start, selection.Length);
        _caretIndex = selection.Start;
        _selectionAnchor = _caretIndex;
        _lastEditDelta = new TextEditDelta(selection.Start, selection.Length, 0, string.Empty, removedText, IsValid: true);

        Log.Information("[TextEditingBuffer] DeleteSelectionIfPresent completed, newCaretIndex={CaretIndex}",
            _caretIndex);
        return true;
    }

    public TextEditDelta ConsumeLastEditDelta()
    {
        Log.Debug("[TextEditingBuffer] ConsumeLastEditDelta called");

        var delta = _lastEditDelta;
        _lastEditDelta = TextEditDelta.None;

        Log.Debug("[TextEditingBuffer] ConsumeLastEditDelta returning delta: start={Start}, oldLength={OldLength}, newLength={NewLength}",
            delta.Start, delta.OldLength, delta.NewLength);
        return delta;
    }

    public TextEditingBufferMetrics GetMetrics()
    {
        Log.Debug("[TextEditingBuffer] GetMetrics called, materializationCount={Count}", _textMaterializationCount);

        var metrics = new TextEditingBufferMetrics(
            _textMaterializationCount,
            _pieces.Count,
            _length,
            LogicalLineCount);

        Log.Debug("[TextEditingBuffer] GetMetrics returning: materializationCount={MaterializationCount}, pieceCount={PieceCount}, length={Length}, logicalLineCount={LogicalLineCount}",
            metrics.TextMaterializationCount, metrics.PieceCount, metrics.Length, metrics.LogicalLineCount);
        return metrics;
    }

    public void ResetMetrics()
    {
        Log.Debug("[TextEditingBuffer] ResetMetrics called");

        _textMaterializationCount = 0;
        Log.Information("[TextEditingBuffer] ResetMetrics completed, materializationCount=0");
    }

    private int ClampIndex(int index)
    {
        Log.Debug("[TextEditingBuffer] ClampIndex called, index={Index}, length={Length}", index, _length);

        if (index < 0)
        {
            Log.Debug("[TextEditingBuffer] ClampIndex returning 0 (index < 0)");
            return 0;
        }

        if (index > _length)
        {
            Log.Debug("[TextEditingBuffer] ClampIndex returning {Length} (index > length)", _length);
            return _length;
        }

        Log.Debug("[TextEditingBuffer] ClampIndex returning {Index} (in bounds)", index);
        return index;
    }

    private int FindPreviousWordBoundary(int index)
    {
        Log.Debug("[TextEditingBuffer] FindPreviousWordBoundary called, index={Index}", index);

        if (index <= 0)
        {
            Log.Debug("[TextEditingBuffer] FindPreviousWordBoundary returning 0 (index <= 0)");
            return 0;
        }

        var i = index;
        Log.Debug("[TextEditingBuffer] FindPreviousWordBoundary skipping whitespace, starting i={I}", i);

        while (i > 0 && char.IsWhiteSpace(GetCharAt(i - 1)))
        {
            Log.Debug("[TextEditingBuffer] FindPreviousWordBoundary whitespace skip, i={I}, char={Char}", i, GetCharAt(i - 1));
            i--;
        }

        Log.Debug("[TextEditingBuffer] FindPreviousWordBoundary skipping word chars, starting i={I}", i);

        while (i > 0 && IsWordCharacter(GetCharAt(i - 1)))
        {
            Log.Debug("[TextEditingBuffer] FindPreviousWordBoundary word char skip, i={I}, char={Char}", i, GetCharAt(i - 1));
            i--;
        }

        Log.Debug("[TextEditingBuffer] FindPreviousWordBoundary returning {I}", i);
        return i;
    }

    private int FindNextWordBoundary(int index)
    {
        Log.Debug("[TextEditingBuffer] FindNextWordBoundary called, index={Index}, length={Length}", index, _length);

        if (index >= _length)
        {
            Log.Debug("[TextEditingBuffer] FindNextWordBoundary returning {Length} (index >= length)", _length);
            return _length;
        }

        var i = index;
        Log.Debug("[TextEditingBuffer] FindNextWordBoundary skipping whitespace, starting i={I}", i);

        while (i < _length && char.IsWhiteSpace(GetCharAt(i)))
        {
            Log.Debug("[TextEditingBuffer] FindNextWordBoundary whitespace skip, i={I}, char={Char}", i, GetCharAt(i));
            i++;
        }

        Log.Debug("[TextEditingBuffer] FindNextWordBoundary skipping word chars, starting i={I}", i);

        while (i < _length && IsWordCharacter(GetCharAt(i)))
        {
            Log.Debug("[TextEditingBuffer] FindNextWordBoundary word char skip, i={I}, char={Char}", i, GetCharAt(i));
            i++;
        }

        Log.Debug("[TextEditingBuffer] FindNextWordBoundary returning {I}", i);
        return i;
    }

    private static bool IsWordCharacter(char value)
    {
        var result = char.IsLetterOrDigit(value) || value == '_';
        Log.Debug("[TextEditingBuffer] IsWordCharacter value={Value}, result={Result}", value, result);
        return result;
    }

    private void InsertRange(int index, string text)
    {
        Log.Debug("[TextEditingBuffer] InsertRange called, index={Index}, textLength={TextLength}, currentLength={Length}",
            index, text?.Length ?? 0, _length);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[TextEditingBuffer] InsertRange early return - text is null or empty");
            return;
        }

        var clampedIndex = Math.Clamp(index, 0, _length);
        Log.Debug("[TextEditingBuffer] InsertRange clamped index: original={Original}, clamped={Clamped}",
            index, clampedIndex);

        index = clampedIndex;
        SplitAt(index);

        var insertPieceIndex = GetPieceIndexAtBoundary(index);
        var addStart = _addBuffer.Length;
        Log.Debug("[TextEditingBuffer] InsertRange adding to buffer: addStart={AddStart}", addStart);

        _addBuffer.Append(text);
        _pieces.Insert(insertPieceIndex, new Piece(PieceSource.Add, addStart, text.Length));
        Log.Debug("[TextEditingBuffer] InsertRange inserted piece at index={Index}, pieceCount={PieceCount}",
            insertPieceIndex, _pieces.Count);

        CoalesceAround(insertPieceIndex);
        _length += text.Length;
        var newLineBreaks = CountLineBreaks(text.AsSpan());
        _lineBreakCount += newLineBreaks;
        Log.Debug("[TextEditingBuffer] InsertRange updated state: length={Length}, lineBreakCount={LineBreaks}, newLineBreaks={NewLineBreaks}",
            _length, _lineBreakCount, newLineBreaks);

        InvalidateTextCache();
    }

    private void DeleteRange(int start, int length)
    {
        Log.Debug("[TextEditingBuffer] DeleteRange called, start={Start}, length={Length}, currentLength={CurrentLength}",
            start, length, _length);

        if (length <= 0 || _length == 0)
        {
            Log.Debug("[TextEditingBuffer] DeleteRange early return - length <= 0 or empty");
            return;
        }

        start = Math.Clamp(start, 0, _length);
        var end = Math.Clamp(start + length, 0, _length);
        Log.Debug("[TextEditingBuffer] DeleteRange clamped: start={Start}, end={End}", start, end);

        if (end <= start)
        {
            Log.Debug("[TextEditingBuffer] DeleteRange early return - end <= start");
            return;
        }

        var removedLineBreaks = CountLineBreaksInRange(start, end - start);
        Log.Debug("[TextEditingBuffer] DeleteRange removedLineBreaks={RemovedLineBreaks}", removedLineBreaks);

        SplitAt(end);
        SplitAt(start);

        var startPieceIndex = GetPieceIndexAtBoundary(start);
        var endPieceIndex = GetPieceIndexAtBoundary(end);
        Log.Debug("[TextEditingBuffer] DeleteRange piece indices: startPieceIndex={StartPiece}, endPieceIndex={EndPiece}",
            startPieceIndex, endPieceIndex);

        if (endPieceIndex > startPieceIndex)
        {
            var removedCount = endPieceIndex - startPieceIndex;
            Log.Debug("[TextEditingBuffer] DeleteRange removing {Count} pieces", removedCount);

            _pieces.RemoveRange(startPieceIndex, endPieceIndex - startPieceIndex);
        }

        CoalesceAround(startPieceIndex - 1);

        var deletedLength = end - start;
        _length -= deletedLength;
        _lineBreakCount = Math.Max(0, _lineBreakCount - removedLineBreaks);
        Log.Debug("[TextEditingBuffer] DeleteRange updated state: length={Length}, lineBreakCount={LineBreaks}",
            _length, _lineBreakCount);

        InvalidateTextCache();
    }

    private void CoalesceAround(int index)
    {
        Log.Debug("[TextEditingBuffer] CoalesceAround called, index={Index}, pieceCount={PieceCount}",
            index, _pieces.Count);

        if (_pieces.Count < 2)
        {
            Log.Debug("[TextEditingBuffer] CoalesceAround early return - fewer than 2 pieces");
            return;
        }

        var i = Math.Clamp(index, 0, _pieces.Count - 2);
        Log.Debug("[TextEditingBuffer] CoalesceAround starting index={I}", i);

        while (i < _pieces.Count - 1)
        {
            var left = _pieces[i];
            var right = _pieces[i + 1];
            var canMerge = left.Source == right.Source &&
                           left.Length > 0 &&
                           right.Length > 0 &&
                           (left.Start + left.Length) == right.Start;

            Log.Debug("[TextEditingBuffer] CoalesceAround checking merge: i={I}, left.Source={LeftSource}, left.Length={LeftLen}, right.Source={RightSource}, right.Length={RightLen}, canMerge={CanMerge}",
                i, left.Source, left.Length, right.Source, right.Length, canMerge);

            if (!canMerge)
            {
                i++;
                Log.Debug("[TextEditingBuffer] CoalesceAround cannot merge, incrementing i to {I}", i);
                continue;
            }

            Log.Debug("[TextEditingBuffer] CoalesceAround merging pieces at i={I}", i);

            _pieces[i] = new Piece(left.Source, left.Start, left.Length + right.Length);
            _pieces.RemoveAt(i + 1);
            Log.Debug("[TextEditingBuffer] CoalesceAround merged piece removed at i+1={Removed}, new piece length={NewLen}",
                i + 1, _pieces[i].Length);

            if (i > 0)
            {
                i--;
                Log.Debug("[TextEditingBuffer] CoalesceAround decremented i to {I}", i);
            }
        }
    }

    private void SplitAt(int index)
    {
        Log.Debug("[TextEditingBuffer] SplitAt called, index={Index}, length={Length}, pieceCount={PieceCount}",
            index, _length, _pieces.Count);

        if (index <= 0 || index >= _length)
        {
            Log.Debug("[TextEditingBuffer] SplitAt early return - index out of bounds");
            return;
        }

        var cumulative = 0;
        for (var i = 0; i < _pieces.Count; i++)
        {
            var piece = _pieces[i];
            var next = cumulative + piece.Length;
            Log.Debug("[TextEditingBuffer] SplitAt iterating piece i={I}: pieceLength={PieceLength}, cumulative={Cumulative}, next={Next}",
                i, piece.Length, cumulative, next);

            if (index == cumulative || index == next)
            {
                Log.Debug("[TextEditingBuffer] SplitAt early return - index matches boundary");
                return;
            }

            if (index > cumulative && index < next)
            {
                var leftLength = index - cumulative;
                var rightLength = piece.Length - leftLength;
                Log.Debug("[TextEditingBuffer] SplitAt splitting piece: leftLength={LeftLen}, rightLength={RightLen}",
                    leftLength, rightLength);

                var leftPiece = new Piece(piece.Source, piece.Start, leftLength);
                var rightPiece = new Piece(piece.Source, piece.Start + leftLength, rightLength);
                _pieces[i] = leftPiece;
                _pieces.Insert(i + 1, rightPiece);
                Log.Debug("[TextEditingBuffer] SplitAt completed, pieces now at i={I} and i+1", i);

                return;
            }

            cumulative = next;
        }
    }

    private int GetPieceIndexAtBoundary(int index)
    {
        Log.Debug("[TextEditingBuffer] GetPieceIndexAtBoundary called, index={Index}, length={Length}, pieceCount={PieceCount}",
            index, _length, _pieces.Count);

        if (index <= 0)
        {
            Log.Debug("[TextEditingBuffer] GetPieceIndexAtBoundary returning 0 (index <= 0)");
            return 0;
        }

        if (index >= _length)
        {
            Log.Debug("[TextEditingBuffer] GetPieceIndexAtBoundary returning {Count} (index >= length)", _pieces.Count);
            return _pieces.Count;
        }

        var cumulative = 0;
        for (var i = 0; i < _pieces.Count; i++)
        {
            Log.Debug("[TextEditingBuffer] GetPieceIndexAtBoundary checking piece i={I}: cumulative={Cumulative}, pieceLength={PieceLength}",
                i, cumulative, _pieces[i].Length);

            if (cumulative == index)
            {
                Log.Debug("[TextEditingBuffer] GetPieceIndexAtBoundary returning {I} (cumulative == index)", i);
                return i;
            }

            cumulative += _pieces[i].Length;
            Log.Debug("[TextEditingBuffer] GetPieceIndexAtBoundary updated cumulative={Cumulative}", cumulative);

            if (cumulative == index)
            {
                Log.Debug("[TextEditingBuffer] GetPieceIndexAtBoundary returning {I} (after piece, cumulative == index)", i + 1);
                return i + 1;
            }
        }

        Log.Debug("[TextEditingBuffer] GetPieceIndexAtBoundary returning {Count} (fallback)", _pieces.Count);
        return _pieces.Count;
    }

    private char GetCharAt(int index)
    {
        Log.Debug("[TextEditingBuffer] GetCharAt called, index={Index}, length={Length}", index, _length);

        if (index < 0 || index >= _length)
        {
            Log.Debug("[TextEditingBuffer] GetCharAt returning null char (index out of bounds)");
            return '\0';
        }

        var cumulative = 0;
        for (var i = 0; i < _pieces.Count; i++)
        {
            var piece = _pieces[i];
            var next = cumulative + piece.Length;
            Log.Debug("[TextEditingBuffer] GetCharAt checking piece i={I}: cumulative={Cumulative}, next={Next}", i, cumulative, next);

            if (index < next)
            {
                var pieceOffset = index - cumulative;
                var result = piece.Source == PieceSource.Original
                    ? _originalText[piece.Start + pieceOffset]
                    : _addBuffer[piece.Start + pieceOffset];

                Log.Debug("[TextEditingBuffer] GetCharAt returning char '{Char}' from piece i={I}, pieceOffset={Offset}, source={Source}",
                    result, i, pieceOffset, piece.Source);
                return result;
            }

            cumulative = next;
        }

        Log.Debug("[TextEditingBuffer] GetCharAt returning null char (fallback)");
        return '\0';
    }

    private string BuildRangeText(int start, int length)
    {
        Log.Debug("[TextEditingBuffer] BuildRangeText called, start={Start}, length={Length}, currentLength={CurrentLength}",
            start, length, _length);

        if (length <= 0 || _length == 0)
        {
            Log.Debug("[TextEditingBuffer] BuildRangeText returning empty string (length <= 0 or empty)");
            return string.Empty;
        }

        var clampedStart = Math.Clamp(start, 0, _length);
        var end = Math.Clamp(start + length, 0, _length);
        Log.Debug("[TextEditingBuffer] BuildRangeText clamped: start={Start}, end={End}", clampedStart, end);

        start = clampedStart;
        if (end <= start)
        {
            Log.Debug("[TextEditingBuffer] BuildRangeText returning empty string (end <= start)");
            return string.Empty;
        }

        var builder = new StringBuilder(end - start);
        var cumulative = 0;

        for (var i = 0; i < _pieces.Count; i++)
        {
            var piece = _pieces[i];
            var pieceStart = cumulative;
            var pieceEnd = cumulative + piece.Length;
            Log.Debug("[TextEditingBuffer] BuildRangeText piece i={I}: pieceStart={PieceStart}, pieceEnd={PieceEnd}",
                i, pieceStart, pieceEnd);

            if (pieceEnd <= start)
            {
                cumulative = pieceEnd;
                Log.Debug("[TextEditingBuffer] BuildRangeText skipping piece (before range)");
                continue;
            }

            if (pieceStart >= end)
            {
                Log.Debug("[TextEditingBuffer] BuildRangeText breaking (after range)");
                break;
            }

            var localStart = Math.Max(start, pieceStart) - pieceStart;
            var localEnd = Math.Min(end, pieceEnd) - pieceStart;
            var localLength = localEnd - localStart;

            Log.Debug("[TextEditingBuffer] BuildRangeText local range: localStart={LocalStart}, localEnd={LocalEnd}, localLength={LocalLength}",
                localStart, localEnd, localLength);

            if (localLength > 0)
            {
                if (piece.Source == PieceSource.Original)
                {
                    Log.Debug("[TextEditingBuffer] BuildRangeText appending from original: piece.Start={PieceStart}, localStart={LocalStart}, localLength={LocalLength}",
                        piece.Start, localStart, localLength);
                    builder.Append(_originalText, piece.Start + localStart, localLength);
                }
                else
                {
                    Log.Debug("[TextEditingBuffer] BuildRangeText appending from addBuffer: piece.Start={PieceStart}, localStart={LocalStart}, localLength={LocalLength}",
                        piece.Start, localStart, localLength);

                    for (var j = 0; j < localLength; j++)
                    {
                        builder.Append(_addBuffer[piece.Start + localStart + j]);
                    }
                }
            }

            cumulative = pieceEnd;
        }

        var result = builder.ToString();
        Log.Debug("[TextEditingBuffer] BuildRangeText returning string of length {Length}", result.Length);
        return result;
    }

    private int CountLineBreaksInRange(int start, int length)
    {
        Log.Debug("[TextEditingBuffer] CountLineBreaksInRange called, start={Start}, length={Length}, currentLength={CurrentLength}",
            start, length, _length);

        if (length <= 0 || _length == 0)
        {
            Log.Debug("[TextEditingBuffer] CountLineBreaksInRange returning 0 (length <= 0 or empty)");
            return 0;
        }

        var clampedStart = Math.Clamp(start, 0, _length);
        var end = Math.Clamp(start + length, 0, _length);
        Log.Debug("[TextEditingBuffer] CountLineBreaksInRange clamped: start={Start}, end={End}", clampedStart, end);

        start = clampedStart;
        if (end <= start)
        {
            Log.Debug("[TextEditingBuffer] CountLineBreaksInRange returning 0 (end <= start)");
            return 0;
        }

        var count = 0;
        var cumulative = 0;

        for (var i = 0; i < _pieces.Count; i++)
        {
            var piece = _pieces[i];
            var pieceStart = cumulative;
            var pieceEnd = cumulative + piece.Length;
            Log.Debug("[TextEditingBuffer] CountLineBreaksInRange piece i={I}: pieceStart={PieceStart}, pieceEnd={PieceEnd}",
                i, pieceStart, pieceEnd);

            if (pieceEnd <= start)
            {
                cumulative = pieceEnd;
                Log.Debug("[TextEditingBuffer] CountLineBreaksInRange skipping piece (before range)");
                continue;
            }

            if (pieceStart >= end)
            {
                Log.Debug("[TextEditingBuffer] CountLineBreaksInRange breaking (after range)");
                break;
            }

            var localStart = Math.Max(start, pieceStart) - pieceStart;
            var localEnd = Math.Min(end, pieceEnd) - pieceStart;
            var localLength = localEnd - localStart;

            Log.Debug("[TextEditingBuffer] CountLineBreaksInRange local range: localStart={LocalStart}, localEnd={LocalEnd}, localLength={LocalLength}",
                localStart, localEnd, localLength);

            if (localLength > 0)
            {
                if (piece.Source == PieceSource.Original)
                {
                    var subCount = CountLineBreaks(_originalText.AsSpan(piece.Start + localStart, localLength));
                    Log.Debug("[TextEditingBuffer] CountLineBreaksInRange original subcount={SubCount}", subCount);
                    count += subCount;
                }
                else
                {
                    var originalCount = count;
                    for (var j = 0; j < localLength; j++)
                    {
                        if (_addBuffer[piece.Start + localStart + j] == '\n')
                        {
                            count++;
                        }
                    }
                    Log.Debug("[TextEditingBuffer] CountLineBreaksInRange addBuffer checked, added {Added} line breaks",
                        count - originalCount);
                }
            }

            cumulative = pieceEnd;
        }

        Log.Debug("[TextEditingBuffer] CountLineBreaksInRange returning {Count}", count);
        return count;
    }

    private static int CountLineBreaks(ReadOnlySpan<char> text)
    {
        Log.Debug("[TextEditingBuffer] CountLineBreaks called, textLength={TextLength}", text.Length);

        var count = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] == '\n')
            {
                count++;
            }
        }

        Log.Debug("[TextEditingBuffer] CountLineBreaks returning {Count}", count);
        return count;
    }

    private void InvalidateTextCache()
    {
        Log.Debug("[TextEditingBuffer] InvalidateTextCache called, setting _textCache to null");
        _textCache = null;
    }

    private enum PieceSource
    {
        Original,
        Add
    }

    private readonly record struct Piece(PieceSource Source, int Start, int Length);
}

public readonly record struct TextEditDelta(
    int Start,
    int OldLength,
    int NewLength,
    string InsertedText,
    string RemovedText,
    bool IsValid = true)
{
    public static TextEditDelta None => new(0, 0, 0, string.Empty, string.Empty, IsValid: false);

    public int DeltaLength => NewLength - OldLength;
}

public readonly record struct TextEditingBufferMetrics(
    int TextMaterializationCount,
    int PieceCount,
    int Length,
    int LogicalLineCount);
