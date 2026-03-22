using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public partial class RichTextBox
{
    private bool CanTabBackward()
    {
        Log.Debug("[RichTextBox] CanTabBackward entry");
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] CanTabBackward early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return false;
        }

        if (TryGetActiveTableCell(Document, _caretIndex, out TableCellSelectionInfo _))
        {
            Log.Debug("[RichTextBox] CanTabBackward returning true: found active table cell");
            return true;
        }

        if (CanExecuteListLevelChange(increase: false))
        {
            Log.Debug("[RichTextBox] CanTabBackward returning true: can decrease list level");
            return true;
        }

        // Keep Shift+Tab handled as a no-op outside list/table contexts to avoid focus traversal.
        Log.Debug("[RichTextBox] CanTabBackward returning true (default): no list/table context");
        return true;
    }

    private bool CanExecuteListLevelChange(bool increase)
    {
        Log.Debug("[RichTextBox] CanExecuteListLevelChange entry: increase={Increase}", increase);
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] CanExecuteListLevelChange early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return false;
        }

        var selection = ResolveSelectedParagraphs(Document, SelectionStart, SelectionLength, _caretIndex);
        Log.Debug("[RichTextBox] CanExecuteListLevelChange: resolved {Count} selected paragraphs", selection.Count);
        if (selection.Count == 0)
        {
            Log.Debug("[RichTextBox] CanExecuteListLevelChange early return: no paragraphs selected");
            return false;
        }

        if (increase)
        {
            Log.Debug("[RichTextBox] CanExecuteListLevelChange returning true: increase requested");
            return true;
        }

        for (var i = 0; i < selection.Count; i++)
        {
            if (selection[i].Paragraph.Parent is ListItem)
            {
                Log.Debug("[RichTextBox] CanExecuteListLevelChange returning true: found paragraph in ListItem at index {Index}", i);
                return true;
            }
        }

        Log.Debug("[RichTextBox] CanExecuteListLevelChange returning false: no paragraphs in ListItem");
        return false;
    }

    private bool CanExecuteListStyleToggle()
    {
        Log.Debug("[RichTextBox] CanExecuteListStyleToggle entry");
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] CanExecuteListStyleToggle early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return false;
        }

        var count = ResolveSelectedParagraphs(Document, SelectionStart, SelectionLength, _caretIndex).Count;
        Log.Debug("[RichTextBox] CanExecuteListStyleToggle returning {Result}: selected paragraph count={Count}", count > 0, count);
        return count > 0;
    }

    private static bool ListItemHasVisibleContent(ListItem item)
    {
        Log.Debug("[RichTextBox] ListItemHasVisibleContent entry: item.Blocks.Count={BlockCount}", item.Blocks.Count);
        for (var i = 0; i < item.Blocks.Count; i++)
        {
            Log.Debug("[RichTextBox] ListItemHasVisibleContent loop: index={Index}, blockType={BlockType}", i, item.Blocks[i].GetType().Name);
            if (item.Blocks[i] is not Paragraph paragraph)
            {
                Log.Debug("[RichTextBox] ListItemHasVisibleContent: skipping non-Paragraph block at index {Index}", i);
                continue;
            }

            var inlineText = FlowDocumentPlainText.GetInlineText(paragraph.Inlines);
            if (!string.IsNullOrWhiteSpace(inlineText))
            {
                Log.Debug("[RichTextBox] ListItemHasVisibleContent returning true: found visible text at index {Index}", i);
                return true;
            }
        }

        Log.Debug("[RichTextBox] ListItemHasVisibleContent returning false: no visible content found");
        return false;
    }

    private static bool TryApplyListEnterBehavior(
        Paragraph paragraph,
        ListItem listItem,
        InkkSlinger.List list,
        string leftText,
        string rightText,
        out FlowDocument afterDocument,
        out int caretAfter)
    {
        Log.Debug("[RichTextBox] TryApplyListEnterBehavior entry: leftText=\"{LeftText}\", rightText=\"{RightText}\"", leftText, rightText);
        afterDocument = null!;
        caretAfter = 0;
        var isCurrentEmpty = string.IsNullOrEmpty(leftText) && string.IsNullOrEmpty(rightText);
        Log.Debug("[RichTextBox] TryApplyListEnterBehavior: isCurrentEmpty={IsCurrentEmpty}", isCurrentEmpty);
        if (isCurrentEmpty)
        {
            Log.Debug("[RichTextBox] TryApplyListEnterBehavior branch: empty item handling");
            var listBlock = (Block)list;
            if (!RemoveListItem(listItem))
            {
                Log.Warning("[RichTextBox] TryApplyListEnterBehavior early return: failed to remove list item");
                return false;
            }
            Log.Debug("[RichTextBox] TryApplyListEnterBehavior: list item removed successfully");

            if (!InsertParagraphAfterBlock(listBlock, CreateParagraph(string.Empty)))
            {
                Log.Warning("[RichTextBox] TryApplyListEnterBehavior early return: failed to insert paragraph after block");
                return false;
            }
            Log.Debug("[RichTextBox] TryApplyListEnterBehavior: paragraph inserted after block");

            if (list.Items.Count == 0)
            {
                Log.Debug("[RichTextBox] TryApplyListEnterBehavior: list is empty, removing block from parent");
                RemoveBlockFromParent(listBlock);
            }

            var documentAfterListExit = GetDocumentFromElement(listBlock);
            if (documentAfterListExit is null)
            {
                Log.Warning("[RichTextBox] TryApplyListEnterBehavior early return: document is null after list exit");
                return false;
            }
            Log.Debug("[RichTextBox] TryApplyListEnterBehavior: retrieved document after list exit");

            afterDocument = documentAfterListExit;

            var inserted = TryFindParagraphAfterBlock(listBlock);
            if (inserted is null)
            {
                Log.Warning("[RichTextBox] TryApplyListEnterBehavior early return: failed to find paragraph after block");
                return false;
            }
            Log.Debug("[RichTextBox] TryApplyListEnterBehavior: found inserted paragraph");

            caretAfter = FindParagraphStartOffset(afterDocument, inserted);
            Log.Debug("[RichTextBox] TryApplyListEnterBehavior: computed caretAfter={CaretAfter}", caretAfter);
            return caretAfter >= 0;
        }

        Log.Debug("[RichTextBox] TryApplyListEnterBehavior branch: non-empty item handling");
        ReplaceParagraphTextPreservingSimpleWrappers(paragraph, leftText);
        var newItem = new ListItem();
        var insertedParagraph = CreateParagraph(rightText);
        newItem.Blocks.Add(insertedParagraph);
        Log.Debug("[RichTextBox] TryApplyListEnterBehavior: created new ListItem with paragraph");

        var itemIndex = list.Items.IndexOf(listItem);
        Log.Debug("[RichTextBox] TryApplyListEnterBehavior: listItem index={ItemIndex}", itemIndex);
        if (itemIndex < 0)
        {
            Log.Warning("[RichTextBox] TryApplyListEnterBehavior early return: listItem not found in list (index={ItemIndex})", itemIndex);
            return false;
        }

        list.Items.Insert(itemIndex + 1, newItem);
        Log.Information("[RichTextBox] TryApplyListEnterBehavior: inserted new ListItem at index {Index}", itemIndex + 1);

        var documentAfterInsert = GetDocumentFromElement(list);
        if (documentAfterInsert is null)
        {
            Log.Warning("[RichTextBox] TryApplyListEnterBehavior early return: document is null after insert");
            return false;
        }
        Log.Debug("[RichTextBox] TryApplyListEnterBehavior: retrieved document after insert");

        afterDocument = documentAfterInsert;

        caretAfter = FindParagraphStartOffset(afterDocument, insertedParagraph);
        Log.Debug("[RichTextBox] TryApplyListEnterBehavior: computed caretAfter={CaretAfter}, returning {Result}", caretAfter, caretAfter >= 0);
        return caretAfter >= 0;
    }

    private static bool RemoveListItem(ListItem item)
    {
        Log.Debug("[RichTextBox] RemoveListItem entry");
        var removed = false;
        if (item.Parent is InkkSlinger.List list)
        {
            removed = list.Items.Remove(item);
        }
        Log.Debug("[RichTextBox] RemoveListItem: removed={Removed}", removed);
        return removed;
    }

    private void ExecuteToggleBullets()
    {
        Log.Information("[RichTextBox] ExecuteToggleBullets entry");
        ExecuteToggleListStyle(ordered: false, "ToggleBullets");
        Log.Information("[RichTextBox] ExecuteToggleBullets exit");
    }

    private void ExecuteToggleNumbering()
    {
        Log.Information("[RichTextBox] ExecuteToggleNumbering entry");
        ExecuteToggleListStyle(ordered: true, "ToggleNumbering");
        Log.Information("[RichTextBox] ExecuteToggleNumbering exit");
    }

    private void ExecuteToggleListStyle(bool ordered, string commandType)
    {
        Log.Debug("[RichTextBox] ExecuteToggleListStyle entry: ordered={Ordered}, commandType={CommandType}", ordered, commandType);
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] ExecuteToggleListStyle early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return;
        }

        ApplyStructuralEdit(
            commandType,
            GroupingPolicy.StructuralAtomic,
            (doc, start, length, caret) => ToggleSelectedListStyle(doc, start, length, caret, ordered));
        Log.Information("[RichTextBox] ExecuteToggleListStyle: applied structural edit for {CommandType}", commandType);
    }

    private void ExecuteIncreaseListLevel()
    {
        Log.Information("[RichTextBox] ExecuteIncreaseListLevel entry");
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] ExecuteIncreaseListLevel early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return;
        }

        ApplyStructuralEdit(
            "IncreaseListLevel",
            GroupingPolicy.StructuralAtomic,
            static (doc, start, length, caret) =>
            {
                var selected = ResolveSelectedParagraphs(doc, start, length, caret);
                Log.Debug("[RichTextBox] ExecuteIncreaseListLevel lambda: resolved {Count} selected paragraphs", selected.Count);
                if (selected.Count == 0)
                {
                    Log.Debug("[RichTextBox] ExecuteIncreaseListLevel lambda early return: no paragraphs selected");
                    return false;
                }

                var changed = false;
                var paragraphsToListify = new List<Paragraph>();
                for (var i = 0; i < selected.Count; i++)
                {
                    var paragraph = selected[i].Paragraph;
                    Log.Debug("[RichTextBox] ExecuteIncreaseListLevel lambda loop: index={Index}", i);
                    if (paragraph.Parent is ListItem item &&
                        item.Parent is InkkSlinger.List parentList)
                    {
                        var index = parentList.Items.IndexOf(item);
                        Log.Debug("[RichTextBox] ExecuteIncreaseListLevel lambda: item index={Index} in parentList", index);
                        if (index <= 0)
                        {
                            Log.Debug("[RichTextBox] ExecuteIncreaseListLevel lambda: skipping item at index {Index} (cannot increase at first position)", index);
                            continue;
                        }

                        var previous = parentList.Items[index - 1];
                        var nested = GetOrCreateNestedList(previous, parentList.IsOrdered);
                        parentList.Items.Remove(item);
                        nested.Items.Add(item);
                        Log.Information("[RichTextBox] ExecuteIncreaseListLevel lambda: moved item from index {FromIndex} to nested list", index);
                        changed = true;
                        continue;
                    }

                    paragraphsToListify.Add(paragraph);
                    Log.Debug("[RichTextBox] ExecuteIncreaseListLevel lambda: added paragraph to paragraphsToListify");
                }

                if (paragraphsToListify.Count > 0 &&
                    ConvertParagraphsToLists(paragraphsToListify, ordered: false))
                {
                    Log.Information("[RichTextBox] ExecuteIncreaseListLevel lambda: converted {Count} paragraphs to lists", paragraphsToListify.Count);
                    changed = true;
                }

                Log.Debug("[RichTextBox] ExecuteIncreaseListLevel lambda returning: changed={Changed}", changed);
                return changed;
            });
        Log.Information("[RichTextBox] ExecuteIncreaseListLevel exit");
    }

    private void ExecuteDecreaseListLevel()
    {
        Log.Information("[RichTextBox] ExecuteDecreaseListLevel entry");
        if (IsReadOnly)
        {
            Log.Debug("[RichTextBox] ExecuteDecreaseListLevel early return: IsReadOnly={IsReadOnly}", IsReadOnly);
            return;
        }

        ApplyStructuralEdit(
            "DecreaseListLevel",
            GroupingPolicy.StructuralAtomic,
            static (doc, start, length, caret) =>
            {
                var selected = ResolveSelectedParagraphs(doc, start, length, caret);
                Log.Debug("[RichTextBox] ExecuteDecreaseListLevel lambda: resolved {Count} selected paragraphs", selected.Count);
                if (selected.Count == 0)
                {
                    Log.Debug("[RichTextBox] ExecuteDecreaseListLevel lambda early return: no paragraphs selected");
                    return false;
                }

                var changed = false;
                for (var i = 0; i < selected.Count; i++)
                {
                    Log.Debug("[RichTextBox] ExecuteDecreaseListLevel lambda loop: index={Index}", i);
                    if (TryOutdentParagraph(selected[i].Paragraph))
                    {
                        Log.Information("[RichTextBox] ExecuteDecreaseListLevel lambda: outdented paragraph at index {Index}", i);
                        changed = true;
                    }
                }

                Log.Debug("[RichTextBox] ExecuteDecreaseListLevel lambda returning: changed={Changed}", changed);
                return changed;
            });
        Log.Information("[RichTextBox] ExecuteDecreaseListLevel exit");
    }

    private bool TryInsertSpaceAtListTableBoundary()
    {
        Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary entry: SelectionLength={SelectionLength}, _lastSelectionHitTestOffset={LastHitTestOffset}", SelectionLength, _lastSelectionHitTestOffset);
        if (SelectionLength != 0 || _lastSelectionHitTestOffset >= 0)
        {
            Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary early return: SelectionLength={SelectionLength}, _lastSelectionHitTestOffset={LastHitTestOffset}", SelectionLength, _lastSelectionHitTestOffset);
            return false;
        }

        var handled = false;
        var caretAfter = -1;
        ApplyStructuralEdit(
            "InsertSpaceListBoundary",
            GroupingPolicy.StructuralAtomic,
            (doc, start, length, _) =>
            {
                Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda entry: length={Length}", length);
                if (length != 0)
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: length != 0");
                    return false;
                }

                var entries = CollectParagraphEntries(doc);
                Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda: collected {Count} paragraph entries", entries.Count);
                if (entries.Count == 0)
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: no paragraph entries");
                    return false;
                }

                var paragraphIndex = -1;
                for (var i = 0; i < entries.Count; i++)
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda: checking entry {Index}: start={Start}, end={End}, target={Target}", i, entries[i].StartOffset, entries[i].EndOffset, start);
                    if (start >= entries[i].StartOffset && start <= entries[i].EndOffset)
                    {
                        paragraphIndex = i;
                        Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda: found matching paragraph at index {Index}", paragraphIndex);
                        break;
                    }
                }

                if (paragraphIndex < 0)
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: no matching paragraph found");
                    return false;
                }

                var paragraph = entries[paragraphIndex].Paragraph;
                var inlineText = FlowDocumentPlainText.GetInlineText(paragraph.Inlines);
                if (!string.IsNullOrEmpty(inlineText))
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: paragraph has non-empty text");
                    return false;
                }

                if (paragraph.Parent is not ListItem currentItem || currentItem.Parent is not InkkSlinger.List list)
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: paragraph not in ListItem or List");
                    return false;
                }

                var itemIndex = list.Items.IndexOf(currentItem);
                Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda: currentItem index={ItemIndex}, list.Items.Count={Count}", itemIndex, list.Items.Count);
                if (itemIndex <= 0 || itemIndex != list.Items.Count - 1)
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: itemIndex={ItemIndex}, isLastItem={IsLast}", itemIndex, itemIndex == list.Items.Count - 1);
                    return false;
                }

                if (!HasFollowingSiblingBlockOfType<Table>(list))
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: no following Table sibling");
                    return false;
                }

                if (currentItem.Blocks.Count != 1 || !ReferenceEquals(currentItem.Blocks[0], paragraph))
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: currentItem.Blocks.Count={Count}, isFirstBlock={IsFirst}", currentItem.Blocks.Count, currentItem.Blocks.Count > 0 && ReferenceEquals(currentItem.Blocks[0], paragraph));
                    return false;
                }

                var previousItem = list.Items[itemIndex - 1];
                Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda: moving paragraph from currentItem to previousItem");
                currentItem.Blocks.Remove(paragraph);
                previousItem.Blocks.Add(paragraph);
                if (currentItem.Blocks.Count == 0)
                {
                    Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda: currentItem is now empty, removing from list");
                    list.Items.RemoveAt(itemIndex);
                }

                ReplaceParagraphTextPreservingSimpleWrappers(paragraph, " ");
                var startOffset = FindParagraphStartOffset(doc, paragraph);
                if (startOffset < 0)
                {
                    Log.Warning("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda early return: startOffset={StartOffset}", startOffset);
                    return false;
                }

                caretAfter = startOffset + 1;
                handled = true;
                Log.Information("[RichTextBox] TryInsertSpaceAtListTableBoundary lambda: handled=true, caretAfter={CaretAfter}", caretAfter);
                return true;
            },
            postApply: (_, _, _, _) =>
            {
                _caretIndex = Math.Max(0, caretAfter);
                Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary postApply: _caretIndex set to {CaretIndex}", _caretIndex);
            });
        Log.Debug("[RichTextBox] TryInsertSpaceAtListTableBoundary exit: handled={Handled}", handled);
        return handled;
    }

    private static bool ConvertParagraphsToLists(IReadOnlyList<Paragraph> paragraphs, bool ordered)
    {
        Log.Debug("[RichTextBox] ConvertParagraphsToLists entry: paragraphCount={Count}, ordered={Ordered}", paragraphs.Count, ordered);
        if (paragraphs.Count == 0)
        {
            Log.Debug("[RichTextBox] ConvertParagraphsToLists early return: no paragraphs");
            return false;
        }

        var changed = false;
        var groups = new Dictionary<TextElement, List<Paragraph>>();
        for (var i = 0; i < paragraphs.Count; i++)
        {
            Log.Debug("[RichTextBox] ConvertParagraphsToLists grouping loop: index={Index}", i);
            if (paragraphs[i].Parent is not TextElement owner)
            {
                Log.Debug("[RichTextBox] ConvertParagraphsToLists: skipping paragraph {Index} (no parent TextElement)", i);
                continue;
            }

            if (!groups.TryGetValue(owner, out var group))
            {
                group = [];
                groups[owner] = group;
                Log.Debug("[RichTextBox] ConvertParagraphsToLists: created new group for owner {OwnerType}", owner.GetType().Name);
            }

            group.Add(paragraphs[i]);
        }

        Log.Debug("[RichTextBox] ConvertParagraphsToLists: created {GroupCount} groups", groups.Count);
        foreach (var pair in groups)
        {
            Log.Debug("[RichTextBox] ConvertParagraphsToLists group iteration: owner={OwnerType}, paragraphCount={Count}", pair.Key.GetType().Name, pair.Value.Count);
            if (!TryGetParagraphBlockCollection(pair.Key, out var blocks))
            {
                Log.Debug("[RichTextBox] ConvertParagraphsToLists: skipping group (failed to get block collection)");
                continue;
            }

            var indexed = new List<(int Index, Paragraph Paragraph)>();
            for (var i = 0; i < pair.Value.Count; i++)
            {
                var index = blocks.IndexOf(pair.Value[i]);
                if (index >= 0)
                {
                    indexed.Add((index, pair.Value[i]));
                    Log.Debug("[RichTextBox] ConvertParagraphsToLists: indexed paragraph at block index {Index}", index);
                }
            }

            if (indexed.Count == 0)
            {
                Log.Debug("[RichTextBox] ConvertParagraphsToLists: skipping group (no indexed paragraphs)");
                continue;
            }

            indexed.Sort(static (left, right) => left.Index.CompareTo(right.Index));
            var cursor = 0;
            while (cursor < indexed.Count)
            {
                var startIndex = indexed[cursor].Index;
                var endCursor = cursor + 1;
                Log.Debug("[RichTextBox] ConvertParagraphsToLists: processing sequence at cursor={Cursor}, startIndex={StartIndex}", cursor, startIndex);
                while (endCursor < indexed.Count && indexed[endCursor].Index == indexed[endCursor - 1].Index + 1)
                {
                    Log.Debug("[RichTextBox] ConvertParagraphsToLists: extending sequence: endCursor={EndCursor}, nextIndex={NextIndex}", endCursor, indexed[endCursor].Index);
                    endCursor++;
                }

                var list = new InkkSlinger.List
                {
                    IsOrdered = ordered
                };
                Log.Debug("[RichTextBox] ConvertParagraphsToLists: created new List, IsOrdered={IsOrdered}", ordered);

                for (var i = endCursor - 1; i >= cursor; i--)
                {
                    Log.Debug("[RichTextBox] ConvertParagraphsToLists: removing paragraph at index {Index}", indexed[i].Index);
                    blocks.RemoveAt(indexed[i].Index);
                }

                for (var i = cursor; i < endCursor; i++)
                {
                    var item = new ListItem();
                    item.Blocks.Add(indexed[i].Paragraph);
                    list.Items.Add(item);
                    Log.Debug("[RichTextBox] ConvertParagraphsToLists: added paragraph to list item at index {Index}", indexed[i].Index);
                }

                blocks.Insert(startIndex, list);
                Log.Information("[RichTextBox] ConvertParagraphsToLists: inserted list at startIndex={StartIndex}, list.Items.Count={ItemCount}", startIndex, list.Items.Count);
                changed = true;
                cursor = endCursor;
            }
        }

        Log.Debug("[RichTextBox] ConvertParagraphsToLists exit: changed={Changed}", changed);
        return changed;
    }

    private static bool ToggleSelectedListStyle(FlowDocument document, int selectionStart, int selectionLength, int caretOffset, bool ordered)
    {
        Log.Debug("[RichTextBox] ToggleSelectedListStyle entry: selectionStart={Start}, selectionLength={Length}, caretOffset={Caret}, ordered={Ordered}", selectionStart, selectionLength, caretOffset, ordered);
        var selected = ResolveSelectedParagraphs(document, selectionStart, selectionLength, caretOffset);
        Log.Debug("[RichTextBox] ToggleSelectedListStyle: resolved {Count} selected paragraphs", selected.Count);
        if (selected.Count == 0)
        {
            Log.Debug("[RichTextBox] ToggleSelectedListStyle early return: no paragraphs selected");
            return false;
        }

        var allSelectedInTargetStyle = true;
        var paragraphsToConvert = new List<Paragraph>();
        var listsToRetarget = new HashSet<InkkSlinger.List>();
        for (var i = 0; i < selected.Count; i++)
        {
            Log.Debug("[RichTextBox] ToggleSelectedListStyle loop: index={Index}", i);
            var paragraph = selected[i].Paragraph;
            if (paragraph.Parent is ListItem item && item.Parent is InkkSlinger.List list)
            {
                if (list.IsOrdered != ordered)
                {
                    Log.Debug("[RichTextBox] ToggleSelectedListStyle: paragraph {Index} in list with different IsOrdered, marking for retarget", i);
                    allSelectedInTargetStyle = false;
                    listsToRetarget.Add(list);
                }
                else
                {
                    Log.Debug("[RichTextBox] ToggleSelectedListStyle: paragraph {Index} already in target style", i);
                }

                continue;
            }

            Log.Debug("[RichTextBox] ToggleSelectedListStyle: paragraph {Index} not in list, marking for conversion", i);
            allSelectedInTargetStyle = false;
            paragraphsToConvert.Add(paragraph);
        }

        if (allSelectedInTargetStyle)
        {
            Log.Debug("[RichTextBox] ToggleSelectedListStyle: all paragraphs in target style, attempting outdent");
            var changed = false;
            for (var i = 0; i < selected.Count; i++)
            {
                if (TryOutdentParagraph(selected[i].Paragraph))
                {
                    Log.Information("[RichTextBox] ToggleSelectedListStyle: outdented paragraph at index {Index}", i);
                    changed = true;
                }
            }

            Log.Debug("[RichTextBox] ToggleSelectedListStyle returning: changed={Changed}", changed);
            return changed;
        }

        Log.Debug("[RichTextBox] ToggleSelectedListStyle: converting paragraphs, retargeting lists");
        var styleChanged = false;
        foreach (var list in listsToRetarget)
        {
            Log.Debug("[RichTextBox] ToggleSelectedListStyle: checking list, current IsOrdered={IsOrdered}, target={Target}", list.IsOrdered, ordered);
            if (list.IsOrdered == ordered)
            {
                continue;
            }

            list.IsOrdered = ordered;
            Log.Information("[RichTextBox] ToggleSelectedListStyle: changed list IsOrdered to {IsOrdered}", ordered);
            styleChanged = true;
        }

        var conversionResult = ConvertParagraphsToLists(paragraphsToConvert, ordered);
        Log.Debug("[RichTextBox] ToggleSelectedListStyle returning: conversionResult={ConversionResult}, styleChanged={StyleChanged}", conversionResult, styleChanged);
        return conversionResult || styleChanged;
    }

    private static bool TryGetParagraphBlockCollection(TextElement owner, out IList<Block> blocks)
    {
        Log.Debug("[RichTextBox] TryGetParagraphBlockCollection entry: owner={OwnerType}", owner.GetType().Name);
        switch (owner)
        {
            case FlowDocument document:
                blocks = document.Blocks;
                Log.Debug("[RichTextBox] TryGetParagraphBlockCollection: matched FlowDocument, Blocks.Count={Count}", document.Blocks.Count);
                return true;
            case Section section:
                blocks = section.Blocks;
                Log.Debug("[RichTextBox] TryGetParagraphBlockCollection: matched Section, Blocks.Count={Count}", section.Blocks.Count);
                return true;
            case ListItem item:
                blocks = item.Blocks;
                Log.Debug("[RichTextBox] TryGetParagraphBlockCollection: matched ListItem, Blocks.Count={Count}", item.Blocks.Count);
                return true;
            case TableCell cell:
                blocks = cell.Blocks;
                Log.Debug("[RichTextBox] TryGetParagraphBlockCollection: matched TableCell, Blocks.Count={Count}", cell.Blocks.Count);
                return true;
            default:
                blocks = Array.Empty<Block>();
                Log.Warning("[RichTextBox] TryGetParagraphBlockCollection: no match for type {OwnerType}", owner.GetType().Name);
                return false;
        }
    }

    private static bool TryOutdentParagraph(Paragraph paragraph)
    {
        Log.Debug("[RichTextBox] TryOutdentParagraph entry");
        if (paragraph.Parent is not ListItem item || item.Parent is not InkkSlinger.List list)
        {
            Log.Debug("[RichTextBox] TryOutdentParagraph early return: paragraph not in ListItem within List");
            return false;
        }

        if (list.Parent is ListItem parentItem && parentItem.Parent is InkkSlinger.List parentList)
        {
            var itemIndex = list.Items.IndexOf(item);
            Log.Debug("[RichTextBox] TryOutdentParagraph branch: nested list, itemIndex={ItemIndex}", itemIndex);
            if (itemIndex < 0)
            {
                Log.Warning("[RichTextBox] TryOutdentParagraph early return: item not found in list");
                return false;
            }

            list.Items.RemoveAt(itemIndex);
            var parentIndex = parentList.Items.IndexOf(parentItem);
            parentList.Items.Insert(parentIndex + 1, item);
            Log.Information("[RichTextBox] TryOutdentParagraph: moved item from nested list to parent list at index {Index}", parentIndex + 1);
            if (list.Items.Count == 0)
            {
                Log.Debug("[RichTextBox] TryOutdentParagraph: nested list is now empty, removing from parentItem");
                parentItem.Blocks.Remove(list);
            }

            return true;
        }

        if (list.Parent is FlowDocument document)
        {
            var listIndex = document.Blocks.IndexOf(list);
            var itemIndex = list.Items.IndexOf(item);
            Log.Debug("[RichTextBox] TryOutdentParagraph branch: list in FlowDocument, listIndex={ListIndex}, itemIndex={ItemIndex}", listIndex, itemIndex);
            if (listIndex < 0 || itemIndex < 0)
            {
                Log.Warning("[RichTextBox] TryOutdentParagraph early return: list or item not found");
                return false;
            }

            list.Items.RemoveAt(itemIndex);
            item.Blocks.Remove(paragraph);
            document.Blocks.Insert(listIndex + 1 + itemIndex, paragraph);
            Log.Information("[RichTextBox] TryOutdentParagraph: moved paragraph to FlowDocument at index {Index}", listIndex + 1 + itemIndex);
            if (item.Blocks.Count > 0)
            {
                var extra = new ListItem();
                Log.Debug("[RichTextBox] TryOutdentParagraph: item still has blocks, creating extra ListItem");
                while (item.Blocks.Count > 0)
                {
                    var block = item.Blocks[0];
                    item.Blocks.RemoveAt(0);
                    extra.Blocks.Add(block);
                    Log.Debug("[RichTextBox] TryOutdentParagraph: moved block to extra ListItem");
                }

                list.Items.Insert(itemIndex, extra);
                Log.Debug("[RichTextBox] TryOutdentParagraph: inserted extra ListItem at index {Index}", itemIndex);
            }

            if (list.Items.Count == 0)
            {
                Log.Debug("[RichTextBox] TryOutdentParagraph: list is now empty, removing from document");
                document.Blocks.Remove(list);
            }

            return true;
        }

        if (list.Parent is Section section)
        {
            var listIndex = section.Blocks.IndexOf(list);
            var itemIndex = list.Items.IndexOf(item);
            Log.Debug("[RichTextBox] TryOutdentParagraph branch: list in Section, listIndex={ListIndex}, itemIndex={ItemIndex}", listIndex, itemIndex);
            if (listIndex < 0 || itemIndex < 0)
            {
                Log.Warning("[RichTextBox] TryOutdentParagraph early return: list or item not found in section");
                return false;
            }

            list.Items.RemoveAt(itemIndex);
            item.Blocks.Remove(paragraph);
            section.Blocks.Insert(listIndex + 1 + itemIndex, paragraph);
            Log.Information("[RichTextBox] TryOutdentParagraph: moved paragraph to Section at index {Index}", listIndex + 1 + itemIndex);
            if (list.Items.Count == 0)
            {
                Log.Debug("[RichTextBox] TryOutdentParagraph: list is now empty, removing from section");
                section.Blocks.Remove(list);
            }

            return true;
        }

        Log.Debug("[RichTextBox] TryOutdentParagraph returning false: list parent type not handled");
        return false;
    }

    private static InkkSlinger.List GetOrCreateNestedList(ListItem item, bool ordered)
    {
        Log.Debug("[RichTextBox] GetOrCreateNestedList entry: ordered={Ordered}", ordered);
        for (var i = 0; i < item.Blocks.Count; i++)
        {
            Log.Debug("[RichTextBox] GetOrCreateNestedList loop: checking block {Index} of type {Type}", i, item.Blocks[i].GetType().Name);
            if (item.Blocks[i] is InkkSlinger.List existing)
            {
                Log.Debug("[RichTextBox] GetOrCreateNestedList: found existing nested list at index {Index}", i);
                return existing;
            }
        }

        var created = new InkkSlinger.List
        {
            IsOrdered = ordered
        };
        item.Blocks.Add(created);
        Log.Information("[RichTextBox] GetOrCreateNestedList: created new nested list, IsOrdered={IsOrdered}", ordered);
        return created;
    }
}