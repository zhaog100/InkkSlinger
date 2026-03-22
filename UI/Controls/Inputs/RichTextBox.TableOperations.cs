using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public partial class RichTextBox
{
    private void ExecuteInsertTable()
    {
        Log.Debug("[RichTextBox] ExecuteInsertTable entry");
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] ExecuteInsertTable early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return;
        }

        ApplyStructuralEdit(
            "InsertTable",
            GroupingPolicy.StructuralAtomic,
            static (doc, start, length, _) =>
            {
                Log.Debug("[RichTextBox] ExecuteInsertTable structural edit callback: start={Start}, length={Length}", start, length);
                var table = CreateDefaultTable();
                Log.Debug("[RichTextBox] ExecuteInsertTable created default table");
                var merged = BuildDocumentWithFragment(doc, table, start, length);
                Log.Debug("[RichTextBox] ExecuteInsertTable merged document with fragment");
                DocumentEditing.ReplaceDocumentContent(doc, merged);
                Log.Information("[RichTextBox] ExecuteInsertTable replaced document content");
                return true;
            },
            postApply: (_, start, _, _) =>
            {
                Log.Debug("[RichTextBox] ExecuteInsertTable postApply callback: start={Start}", start);
                if (TryGetTableCellStartOffsetAtOrAfter(Document, start, out var offset))
                {
                    Log.Debug("[RichTextBox] ExecuteInsertTable postApply set caret to offset={Offset}", offset);
                    SetCaret(offset, extendSelection: false);
                }
                else
                {
                    Log.Warning("[RichTextBox] ExecuteInsertTable postApply could not find table cell start offset at or after start={Start}", start);
                }
            });
        Log.Information("[RichTextBox] ExecuteInsertTable completed");
    }

    private void ExecuteSplitCell()
    {
        Log.Debug("[RichTextBox] ExecuteSplitCell entry");
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] ExecuteSplitCell early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return;
        }

        ApplyStructuralEdit(
            "SplitCell",
            GroupingPolicy.StructuralAtomic,
            static (doc, _, _, caret) =>
            {
                Log.Debug("[RichTextBox] ExecuteSplitCell structural edit callback: caret={Caret}", caret);
                if (!TryGetActiveTableCell(doc, caret, out var active))
                {
                    Log.Debug("[RichTextBox] ExecuteSplitCell early return: no active table cell at caret={Caret}", caret);
                    return false;
                }

                Log.Debug("[RichTextBox] ExecuteSplitCell active cell found: CellIndex={CellIndex}, ColumnSpan={ColumnSpan}", active.CellIndex, active.Cell.ColumnSpan);
                var next = new TableCell();
                next.Blocks.Add(CreateParagraph(string.Empty));
                Log.Debug("[RichTextBox] ExecuteSplitCell created new cell with empty paragraph");
                if (active.Cell.ColumnSpan > 1)
                {
                    active.Cell.ColumnSpan -= 1;
                    Log.Debug("[RichTextBox] ExecuteSplitCell decremented ColumnSpan to {ColumnSpan}", active.Cell.ColumnSpan);
                }

                active.Row.Cells.Insert(active.CellIndex + 1, next);
                Log.Information("[RichTextBox] ExecuteSplitCell inserted new cell at index {CellIndex}", active.CellIndex + 1);
                return true;
            });
    }

    private void ExecuteMergeCells()
    {
        Log.Debug("[RichTextBox] ExecuteMergeCells entry");
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] ExecuteMergeCells early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return;
        }

        ApplyStructuralEdit(
            "MergeCells",
            GroupingPolicy.StructuralAtomic,
            static (doc, _, _, caret) =>
            {
                Log.Debug("[RichTextBox] ExecuteMergeCells structural edit callback: caret={Caret}", caret);
                if (!TryGetActiveTableCell(doc, caret, out var active))
                {
                    Log.Debug("[RichTextBox] ExecuteMergeCells early return: no active table cell at caret={Caret}", caret);
                    return false;
                }

                Log.Debug("[RichTextBox] ExecuteMergeCells active cell found: CellIndex={CellIndex}", active.CellIndex);
                var nextIndex = active.CellIndex + 1;
                if (nextIndex >= active.Row.Cells.Count)
                {
                    Log.Debug("[RichTextBox] ExecuteMergeCells early return: nextIndex={NextIndex} >= Row.Cells.Count={CellsCount}", nextIndex, active.Row.Cells.Count);
                    return false;
                }

                var next = active.Row.Cells[nextIndex];
                Log.Debug("[RichTextBox] ExecuteMergeCells merging with next cell at index={NextIndex}, ColumnSpan={ColumnSpan}", nextIndex, next.ColumnSpan);
                active.Cell.ColumnSpan += Math.Max(1, next.ColumnSpan);
                Log.Debug("[RichTextBox] ExecuteMergeCells combined ColumnSpan={ColumnSpan}", active.Cell.ColumnSpan);

                var blocksMoved = 0;
                while (next.Blocks.Count > 0)
                {
                    var block = next.Blocks[0];
                    next.Blocks.RemoveAt(0);
                    active.Cell.Blocks.Add(block);
                    blocksMoved++;
                }
                Log.Debug("[RichTextBox] ExecuteMergeCells moved {BlocksMoved} blocks from next cell to active cell", blocksMoved);

                active.Row.Cells.RemoveAt(nextIndex);
                Log.Information("[RichTextBox] ExecuteMergeCells removed next cell at index={NextIndex}, remaining cells={RemainingCells}", nextIndex, active.Row.Cells.Count);
                return true;
            });
    }

    private bool CanMergeActiveCell()
    {
        Log.Debug("[RichTextBox] CanMergeActiveCell entry: _caretIndex={CaretIndex}", _caretIndex);
        if (!TryGetActiveTableCell(Document, _caretIndex, out var active))
        {
            Log.Debug("[RichTextBox] CanMergeActiveCell early return: no active table cell");
            return false;
        }

        var canMerge = active.CellIndex + 1 < active.Row.Cells.Count;
        Log.Debug("[RichTextBox] CanMergeActiveCell result: CellIndex={CellIndex}, Row.Cells.Count={CellsCount}, canMerge={CanMerge}", active.CellIndex, active.Row.Cells.Count, canMerge);
        return canMerge;
    }

    private static Table CreateDefaultTable()
    {
        Log.Debug("[RichTextBox] CreateDefaultTable entry");
        var table = new Table();
        var group = new TableRowGroup();
        Log.Debug("[RichTextBox] CreateDefaultTable created table and row group");

        for (var rowIndex = 0; rowIndex < 2; rowIndex++)
        {
            Log.Debug("[RichTextBox] CreateDefaultTable creating row at index={RowIndex}", rowIndex);
            var row = new TableRow();
            for (var cellIndex = 0; cellIndex < 2; cellIndex++)
            {
                Log.Debug("[RichTextBox] CreateDefaultTable creating cell at row={RowIndex}, cell={CellIndex}", rowIndex, cellIndex);
                var cell = new TableCell();
                cell.Blocks.Add(CreateParagraph(string.Empty));
                row.Cells.Add(cell);
                Log.Debug("[RichTextBox] CreateDefaultTable added cell to row, Cells.Count={CellsCount}", row.Cells.Count);
            }

            group.Rows.Add(row);
            Log.Debug("[RichTextBox] CreateDefaultTable added row to group, Rows.Count={RowsCount}", group.Rows.Count);
        }

        table.RowGroups.Add(group);
        Log.Information("[RichTextBox] CreateDefaultTable completed: 2x2 table created");
        return table;
    }

    private bool TryMoveCaretToAdjacentTableCell(bool forward)
    {
        Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell entry: forward={Forward}, _caretIndex={CaretIndex}, SelectionLength={SelectionLength}", forward, _caretIndex, SelectionLength);
        if (SelectionLength > 0)
        {
            Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell early return: SelectionLength={SelectionLength} > 0", SelectionLength);
            return false;
        }

        if (!TryGetActiveTableCell(Document, _caretIndex, out var active))
        {
            Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell early return: no active table cell");
            return false;
        }

        Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell found active cell: CellIndex={CellIndex}", active.CellIndex);
        var cells = CollectTableCells(Document);
        Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell collected {CellCount} table cells", cells.Count);

        var currentIndex = -1;
        for (var i = 0; i < cells.Count; i++)
        {
            Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell checking cell i={Index}: Cell={CellRefEquals}, Row={RowRefEquals}", i, ReferenceEquals(cells[i].Cell, active.Cell), ReferenceEquals(cells[i].Row, active.Row));
            if (ReferenceEquals(cells[i].Cell, active.Cell) && ReferenceEquals(cells[i].Row, active.Row))
            {
                currentIndex = i;
                Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell found current index={CurrentIndex}", currentIndex);
                break;
            }
        }

        if (currentIndex < 0)
        {
            Log.Warning("[RichTextBox] TryMoveCaretToAdjacentTableCell early return: currentIndex={CurrentIndex} < 0 (cell not found in collection)", currentIndex);
            return false;
        }

        var targetIndex = forward ? currentIndex + 1 : currentIndex - 1;
        Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell targetIndex={TargetIndex} (forward={Forward}, currentIndex={CurrentIndex})", targetIndex, forward, currentIndex);

        if (targetIndex < 0 || targetIndex >= cells.Count)
        {
            Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell early return: targetIndex={TargetIndex} out of bounds [0, {CellCount})", targetIndex, cells.Count);
            return false;
        }

        var targetOffset = cells[targetIndex].StartOffset;
        Log.Debug("[RichTextBox] TryMoveCaretToAdjacentTableCell moving caret to offset={TargetOffset}", targetOffset);
        SetCaret(targetOffset, extendSelection: false);
        InvalidateVisual();
        Log.Information("[RichTextBox] TryMoveCaretToAdjacentTableCell completed: moved to cell index={TargetIndex}, offset={TargetOffset}", targetIndex, targetOffset);
        return true;
    }

    private bool TryHandleTableBoundaryDeletion(bool backspace)
    {
        Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion entry: backspace={Backspace}, _caretIndex={CaretIndex}, SelectionLength={SelectionLength}, IsReadOnly={IsReadOnly}", backspace, _caretIndex, SelectionLength, IsReadOnly);
        if (IsReadOnly || SelectionLength > 0)
        {
            Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion early return: IsReadOnly={IsReadOnly}, SelectionLength={SelectionLength}", IsReadOnly, SelectionLength);
            return false;
        }

        var cells = CollectTableCells(Document);
        Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion collected {CellCount} table cells", cells.Count);

        var currentIndex = -1;
        for (var i = 0; i < cells.Count; i++)
        {
            Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion checking cell i={Index}: caret in [{StartOffset}, {EndOffset}]", i, cells[i].StartOffset, cells[i].EndOffset);
            if (_caretIndex >= cells[i].StartOffset && _caretIndex <= cells[i].EndOffset)
            {
                currentIndex = i;
                Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion found current cell index={CurrentIndex}", currentIndex);
                break;
            }
        }

        if (currentIndex < 0)
        {
            Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion early return: currentIndex={CurrentIndex} < 0", currentIndex);
            return false;
        }

        if (backspace && _caretIndex <= cells[currentIndex].StartOffset)
        {
            Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion backspace at cell start: currentIndex={CurrentIndex}, cellStartOffset={StartOffset}", currentIndex, cells[currentIndex].StartOffset);
            if (currentIndex == 0)
            {
                Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion backspace at first cell, treating as handled");
                return true;
            }

            var targetOffset = cells[currentIndex - 1].EndOffset;
            Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion backspace moving caret to previous cell end offset={TargetOffset}", targetOffset);
            SetCaret(targetOffset, extendSelection: false);
            InvalidateVisual();
            Log.Information("[RichTextBox] TryHandleTableBoundaryDeletion backspace moved to previous cell, offset={TargetOffset}", targetOffset);
            return true;
        }

        if (!backspace && _caretIndex >= cells[currentIndex].EndOffset)
        {
            Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion delete at cell end: currentIndex={CurrentIndex}, cellEndOffset={EndOffset}, cells.Count={CellCount}", currentIndex, cells[currentIndex].EndOffset, cells.Count);
            if (currentIndex >= cells.Count - 1)
            {
                Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion delete at last cell, treating as handled");
                return true;
            }

            var targetOffset = cells[currentIndex + 1].StartOffset;
            Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion delete moving caret to next cell start offset={TargetOffset}", targetOffset);
            SetCaret(targetOffset, extendSelection: false);
            InvalidateVisual();
            Log.Information("[RichTextBox] TryHandleTableBoundaryDeletion delete moved to next cell, offset={TargetOffset}", targetOffset);
            return true;
        }

        Log.Debug("[RichTextBox] TryHandleTableBoundaryDeletion no boundary action taken, returning false");
        return false;
    }

    private static bool TryGetTableCellStartOffsetAtOrAfter(FlowDocument document, int minOffset, out int offset)
    {
        Log.Debug("[RichTextBox] TryGetTableCellStartOffsetAtOrAfter entry: minOffset={MinOffset}", minOffset);
        var cells = CollectTableCells(document);
        Log.Debug("[RichTextBox] TryGetTableCellStartOffsetAtOrAfter collected {CellCount} table cells", cells.Count);

        if (cells.Count == 0)
        {
            offset = 0;
            Log.Warning("[RichTextBox] TryGetTableCellStartOffsetAtOrAfter early return: no cells found");
            return false;
        }

        var best = cells[0].StartOffset;
        Log.Debug("[RichTextBox] TryGetTableCellStartOffsetAtOrAfter initial best={Best} from first cell", best);

        for (var i = 0; i < cells.Count; i++)
        {
            Log.Debug("[RichTextBox] TryGetTableCellStartOffsetAtOrAfter checking cell i={Index}: StartOffset={StartOffset}", i, cells[i].StartOffset);
            if (cells[i].StartOffset >= minOffset)
            {
                best = cells[i].StartOffset;
                Log.Debug("[RichTextBox] TryGetTableCellStartOffsetAtOrAfter found cell at or after minOffset: i={Index}, best={Best}", i, best);
                break;
            }
        }

        offset = best;
        Log.Debug("[RichTextBox] TryGetTableCellStartOffsetAtOrAfter returning offset={Offset}", offset);
        return true;
    }

    private static bool TryGetActiveTableCell(FlowDocument document, int caretOffset, out TableCellSelectionInfo info)
    {
        Log.Debug("[RichTextBox] TryGetActiveTableCell entry: caretOffset={CaretOffset}", caretOffset);
        var cells = CollectTableCells(document);
        Log.Debug("[RichTextBox] TryGetActiveTableCell collected {CellCount} table cells", cells.Count);

        for (var i = 0; i < cells.Count; i++)
        {
            Log.Debug("[RichTextBox] TryGetActiveTableCell checking cell i={Index}: [{StartOffset}, {EndOffset}]", i, cells[i].StartOffset, cells[i].EndOffset);
            if (caretOffset >= cells[i].StartOffset && caretOffset <= cells[i].EndOffset)
            {
                info = cells[i];
                Log.Information("[RichTextBox] TryGetActiveTableCell found active cell: index={Index}, CellIndex={CellIndex}", i, info.CellIndex);
                return true;
            }
        }

        info = default;
        Log.Debug("[RichTextBox] TryGetActiveTableCell no active cell found for caretOffset={CaretOffset}", caretOffset);
        return false;
    }

    private static List<TableCellSelectionInfo> CollectTableCells(FlowDocument document)
    {
        Log.Debug("[RichTextBox] CollectTableCells entry");
        var paragraphs = CollectParagraphEntries(document);
        Log.Debug("[RichTextBox] CollectTableCells collected {ParagraphCount} paragraphs", paragraphs.Count);

        var result = new List<TableCellSelectionInfo>();
        Log.Debug("[RichTextBox] CollectTableCells initialized result list");

        for (var i = 0; i < paragraphs.Count; i++)
        {
            Log.Debug("[RichTextBox] CollectTableCells processing paragraph i={Index}: StartOffset={StartOffset}, EndOffset={EndOffset}", i, paragraphs[i].StartOffset, paragraphs[i].EndOffset);
            if (TryGetAncestor<TableCell>(paragraphs[i].Paragraph, out var cell) &&
                TryGetAncestor<TableRow>(paragraphs[i].Paragraph, out var row))
            {
                Log.Debug("[RichTextBox] CollectTableCells found ancestors: cell={CellRef}, row={RowRef}", cell != null, row != null);
                var found = false;
                for (var j = 0; j < result.Count; j++)
                {
                    Log.Debug("[RichTextBox] CollectTableCells checking existing result j={Index}: Cell={CellRefEquals}", j, ReferenceEquals(result[j].Cell, cell));
                    if (ReferenceEquals(result[j].Cell, cell))
                    {
                        var current = result[j];
                        var updated = current with
                        {
                            StartOffset = Math.Min(current.StartOffset, paragraphs[i].StartOffset),
                            EndOffset = Math.Max(current.EndOffset, paragraphs[i].EndOffset)
                        };
                        result[j] = updated;
                        found = true;
                        Log.Debug("[RichTextBox] CollectTableCells merged paragraph i={Index} into existing cell j={Index}: new range [{NewStart}, {NewEnd}]", i, j, updated.StartOffset, updated.EndOffset);
                        break;
                    }
                }

                if (found)
                {
                    Log.Debug("[RichTextBox] CollectTableCells skipping paragraph i={Index}: already found in result", i);
                    continue;
                }

                var cellIndex = row.Cells.IndexOf(cell);
                result.Add(
                    new TableCellSelectionInfo(
                        row,
                        cell,
                        cellIndex,
                        paragraphs[i].StartOffset,
                        paragraphs[i].EndOffset));
                Log.Debug("[RichTextBox] CollectTableCells added new cell entry: cellIndex={CellIndex}, range [{StartOffset}, {EndOffset}]", cellIndex, paragraphs[i].StartOffset, paragraphs[i].EndOffset);
            }
            else
            {
                Log.Debug("[RichTextBox] CollectTableCells paragraph i={Index} has no table ancestors", i);
            }
        }

        Log.Debug("[RichTextBox] CollectTableCells sorting {Count} entries by StartOffset", result.Count);
        result.Sort(static (left, right) => left.StartOffset.CompareTo(right.StartOffset));
        Log.Information("[RichTextBox] CollectTableCells completed: {Count} table cell entries", result.Count);
        return result;
    }

    private void DrawTableBorders(SpriteBatch spriteBatch, LayoutRect textRect, DocumentLayoutResult layout)
    {
        Log.Debug("[RichTextBox] DrawTableBorders entry: TableCellBounds.Count={Count}", layout.TableCellBounds.Count);
        if (layout.TableCellBounds.Count == 0)
        {
            Log.Debug("[RichTextBox] DrawTableBorders early return: no table cell bounds");
            return;
        }

        var stroke = 1f;
        var color = new Color(95, 95, 95) * Opacity;
        Log.Debug("[RichTextBox] DrawTableBorders stroke={Stroke}, color={Color}, Opacity={Opacity}", stroke, color, Opacity);

        for (var i = 0; i < layout.TableCellBounds.Count; i++)
        {
            var cell = layout.TableCellBounds[i];
            Log.Debug("[RichTextBox] DrawTableBorders drawing cell i={Index}: X={X}, Y={Y}, Width={Width}, Height={Height}", i, cell.X, cell.Y, cell.Width, cell.Height);
            UiDrawing.DrawRectStroke(
                spriteBatch,
                new LayoutRect(textRect.X + cell.X - _horizontalOffset, textRect.Y + cell.Y - _verticalOffset, cell.Width, cell.Height),
                stroke,
                color);
        }
        Log.Debug("[RichTextBox] DrawTableBorders completed: drew {Count} cell borders", layout.TableCellBounds.Count);
    }

    private readonly record struct TableCellSelectionInfo(
        TableRow Row,
        TableCell Cell,
        int CellIndex,
        int StartOffset,
        int EndOffset);
}
