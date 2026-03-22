using System;
using System.Collections.Generic;
using System.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class SelectionModel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SelectionModel>();

    private readonly List<object> _items = new();
    private readonly SortedSet<int> _selectedIndices = new();
    private int _anchorIndex = -1;
    private SelectionMode _mode = SelectionMode.Single;

    public SelectionMode Mode
    {
        get => _mode;
        set
        {
            Log.Debug("[SelectionModel] Mode getter called, returning {_Mode}", _mode);
            if (_mode == value)
            {
                Log.Debug("[SelectionModel] Mode unchanged, early return");
                return;
            }

            Log.Information("[SelectionModel] Mode changing from {_OldMode} to {_NewMode}", _mode, value);
            _mode = value;
            CoerceSelectionForMode();
        }
    }

    public event EventHandler<SelectionModelChangedEventArgs>? Changed;

    public int SelectedIndex => _selectedIndices.Count == 0 ? -1 : _selectedIndices.Min;
    public int AnchorIndex => _anchorIndex;
    public int Count => _items.Count;

    public object? SelectedItem
    {
        get
        {
            var index = SelectedIndex;
            Log.Debug("[SelectionModel] SelectedItem getter called, index={Index}, itemCount={Count}", index, _items.Count);
            return index < 0 || index >= _items.Count ? null : _items[index];
        }
    }

    public IReadOnlyList<int> SelectedIndices => _selectedIndices.ToList();

    public IReadOnlyList<object> SelectedItems => _selectedIndices
        .Where(index => index >= 0 && index < _items.Count)
        .Select(index => _items[index])
        .ToList();

    public void ReplaceItems(IEnumerable<object> items)
    {
        Log.Debug("[SelectionModel] ReplaceItems called with items enumerable");
        var previouslySelectedItems = SelectedItems;
        var previousAnchorItem = _anchorIndex >= 0 && _anchorIndex < _items.Count
            ? _items[_anchorIndex]
            : null;

        Log.Debug("[SelectionModel] ReplaceItems: previousSelectedItems count={Count}, previousAnchorItem={AnchorItem}", previouslySelectedItems.Count, previousAnchorItem);

        _items.Clear();
        _items.AddRange(items);

        Log.Debug("[SelectionModel] ReplaceItems: items cleared and re-added, new count={Count}", _items.Count);

        _selectedIndices.Clear();
        for (var i = 0; i < previouslySelectedItems.Count; i++)
        {
            var index = _items.IndexOf(previouslySelectedItems[i]);
            if (index >= 0)
            {
                _selectedIndices.Add(index);
                Log.Debug("[SelectionModel] ReplaceItems: restored selection at index={Index}", index);
            }
        }

        if (previousAnchorItem != null)
        {
            _anchorIndex = _items.IndexOf(previousAnchorItem);
            Log.Debug("[SelectionModel] ReplaceItems: anchor restored to index={AnchorIndex}", _anchorIndex);
        }
        else if (_anchorIndex >= _items.Count)
        {
            _anchorIndex = -1;
            Log.Debug("[SelectionModel] ReplaceItems: anchor reset to -1 (out of bounds)");
        }

        if (_anchorIndex < 0 && _selectedIndices.Count > 0)
        {
            _anchorIndex = _selectedIndices.Min;
            Log.Debug("[SelectionModel] ReplaceItems: anchor defaulted to first selected index={AnchorIndex}", _anchorIndex);
        }

        CoerceSelectionForMode();
        Log.Information("[SelectionModel] ReplaceItems completed: selectedIndices count={Count}, anchorIndex={AnchorIndex}", _selectedIndices.Count, _anchorIndex);
    }

    public void SelectOnlyIndex(int index)
    {
        Log.Debug("[SelectionModel] SelectOnlyIndex called with index={Index}, itemCount={Count}", index, _items.Count);
        if (index < 0 || index >= _items.Count)
        {
            Log.Warning("[SelectionModel] SelectOnlyIndex: index out of bounds, calling Clear");
            Clear();
            return;
        }

        var removed = _selectedIndices.Where(value => value != index).ToList();
        if (_selectedIndices.Count == 1 && _selectedIndices.Contains(index))
        {
            _anchorIndex = index;
            Log.Debug("[SelectionModel] SelectOnlyIndex: already selected, early return, anchorIndex={AnchorIndex}", _anchorIndex);
            return;
        }

        _selectedIndices.Clear();
        _selectedIndices.Add(index);
        _anchorIndex = index;
        Log.Debug("[SelectionModel] SelectOnlyIndex: selection cleared and index={Index} selected, anchorIndex={AnchorIndex}", index, _anchorIndex);
        RaiseChanged(removed, new[] { index });
    }

    public void InsertItems(int index, System.Collections.IList newItems)
    {
        Log.Debug("[SelectionModel] InsertItems called at index={Index}, newItems count={Count}", index, newItems.Count);
        if (newItems.Count == 0)
        {
            Log.Debug("[SelectionModel] InsertItems: newItems empty, early return");
            return;
        }

        var insertIndex = Math.Clamp(index, 0, _items.Count);
        Log.Debug("[SelectionModel] InsertItems: clamped insertIndex={InsertIndex}", insertIndex);

        for (var i = 0; i < newItems.Count; i++)
        {
            _items.Insert(insertIndex + i, newItems[i]!);
        }

        Log.Debug("[SelectionModel] InsertItems: inserted {Count} items at insertIndex={InsertIndex}", newItems.Count, insertIndex);

        var shift = newItems.Count;
        if (shift <= 0)
        {
            Log.Debug("[SelectionModel] InsertItems: shift <= 0, early return");
            return;
        }

        var shifted = new SortedSet<int>();
        foreach (var selectedIndex in _selectedIndices)
        {
            shifted.Add(selectedIndex >= insertIndex ? selectedIndex + shift : selectedIndex);
            Log.Debug("[SelectionModel] InsertItems: shifted index {OldIndex} to {NewIndex}", selectedIndex, selectedIndex >= insertIndex ? selectedIndex + shift : selectedIndex);
        }

        _selectedIndices.Clear();
        foreach (var selectedIndex in shifted)
        {
            _selectedIndices.Add(selectedIndex);
        }

        Log.Debug("[SelectionModel] InsertItems: updated selectedIndices, count={Count}", _selectedIndices.Count);

        if (_anchorIndex >= insertIndex)
        {
            _anchorIndex += shift;
            Log.Debug("[SelectionModel] InsertItems: anchorIndex shifted to {AnchorIndex}", _anchorIndex);
        }
    }

    public void Clear()
    {
        Log.Debug("[SelectionModel] Clear called, current selectedIndices count={Count}", _selectedIndices.Count);
        if (_selectedIndices.Count == 0)
        {
            _anchorIndex = -1;
            Log.Debug("[SelectionModel] Clear: already empty, anchorIndex set to -1, early return");
            return;
        }

        var removed = _selectedIndices.ToList();
        _selectedIndices.Clear();
        _anchorIndex = -1;
        Log.Information("[SelectionModel] Clear: cleared {Count} selections, anchorIndex reset to -1", removed.Count);
        RaiseChanged(removed, Array.Empty<int>());
    }

    public void SelectIndex(int index)
    {
        Log.Debug("[SelectionModel] SelectIndex called with index={Index}, itemCount={Count}, mode={Mode}", index, _items.Count, Mode);
        if (index < 0 || index >= _items.Count)
        {
            Log.Warning("[SelectionModel] SelectIndex: index out of bounds, calling Clear");
            Clear();
            return;
        }

        if (Mode is SelectionMode.Single or SelectionMode.Extended)
        {
            Log.Debug("[SelectionModel] SelectIndex: mode is Single or Extended, calling SelectOnlyIndex");
            SelectOnlyIndex(index);
            return;
        }

        if (_selectedIndices.Add(index))
        {
            _anchorIndex = index;
            Log.Debug("[SelectionModel] SelectIndex: index added, anchorIndex={AnchorIndex}", _anchorIndex);
            RaiseChanged(Array.Empty<int>(), new[] { index });
        }
        else
        {
            Log.Debug("[SelectionModel] SelectIndex: index already selected, no change");
        }
    }

    public void SelectItem(object? item)
    {
        Log.Debug("[SelectionModel] SelectItem called with item={Item}", item);
        if (item == null)
        {
            Log.Warning("[SelectionModel] SelectItem: item is null, calling Clear");
            Clear();
            return;
        }

        var index = _items.IndexOf(item);
        Log.Debug("[SelectionModel] SelectItem: item found at index={Index}, calling SelectIndex", index);
        SelectIndex(index);
    }

    public void SelectOnlyItem(object? item)
    {
        Log.Debug("[SelectionModel] SelectOnlyItem called with item={Item}", item);
        if (item == null)
        {
            Log.Warning("[SelectionModel] SelectOnlyItem: item is null, calling Clear");
            Clear();
            return;
        }

        var index = _items.IndexOf(item);
        Log.Debug("[SelectionModel] SelectOnlyItem: item found at index={Index}, calling SelectOnlyIndex", index);
        SelectOnlyIndex(index);
    }

    public void UnselectIndex(int index)
    {
        Log.Debug("[SelectionModel] UnselectIndex called with index={Index}", index);
        if (!_selectedIndices.Remove(index))
        {
            Log.Debug("[SelectionModel] UnselectIndex: index not found in selection, early return");
            return;
        }

        Log.Debug("[SelectionModel] UnselectIndex: index removed, anchorIndex={AnchorIndex}, new count={Count}", _anchorIndex, _selectedIndices.Count);

        if (_anchorIndex == index)
        {
            _anchorIndex = _selectedIndices.Count == 0 ? -1 : _selectedIndices.Min;
            Log.Debug("[SelectionModel] UnselectIndex: anchor was removed, new anchorIndex={AnchorIndex}", _anchorIndex);
        }

        RaiseChanged(new[] { index }, Array.Empty<int>());
    }

    public void ToggleIndex(int index)
    {
        Log.Debug("[SelectionModel] ToggleIndex called with index={Index}, mode={Mode}", index, Mode);
        if (index < 0 || index >= _items.Count)
        {
            Log.Warning("[SelectionModel] ToggleIndex: index out of bounds, early return");
            return;
        }

        if (Mode == SelectionMode.Single)
        {
            Log.Debug("[SelectionModel] ToggleIndex: mode is Single, calling SelectIndex");
            SelectIndex(index);
            return;
        }

        if (_selectedIndices.Contains(index))
        {
            Log.Debug("[SelectionModel] ToggleIndex: index is selected, calling UnselectIndex");
            UnselectIndex(index);
            return;
        }

        _selectedIndices.Add(index);
        _anchorIndex = index;
        Log.Debug("[SelectionModel] ToggleIndex: index added to selection, anchorIndex={AnchorIndex}", _anchorIndex);
        RaiseChanged(Array.Empty<int>(), new[] { index });
    }

    public void SelectAll()
    {
        Log.Debug("[SelectionModel] SelectAll called, mode={Mode}, itemCount={Count}", Mode, _items.Count);
        if (Mode == SelectionMode.Single || _items.Count == 0)
        {
            Log.Debug("[SelectionModel] SelectAll: mode is Single or no items, early return");
            return;
        }

        var added = new List<int>();
        for (var i = 0; i < _items.Count; i++)
        {
            if (_selectedIndices.Add(i))
            {
                added.Add(i);
                Log.Debug("[SelectionModel] SelectAll: added index={Index}", i);
            }
        }

        Log.Debug("[SelectionModel] SelectAll: added {Count} items to selection", added.Count);

        if (_anchorIndex < 0)
        {
            _anchorIndex = 0;
            Log.Debug("[SelectionModel] SelectAll: anchorIndex set to 0");
        }

        RaiseChanged(Array.Empty<int>(), added);
        Log.Information("[SelectionModel] SelectAll completed: added {Count} items", added.Count);
    }

    public void SelectRange(int startIndex, int endIndex, bool clearExisting)
    {
        Log.Debug("[SelectionModel] SelectRange called with start={Start}, end={End}, clearExisting={ClearExisting}, itemCount={Count}", startIndex, endIndex, clearExisting, _items.Count);
        if (startIndex < 0 || endIndex < 0 || startIndex >= _items.Count || endIndex >= _items.Count)
        {
            Log.Warning("[SelectionModel] SelectRange: index out of bounds, early return");
            return;
        }

        if (Mode == SelectionMode.Single)
        {
            Log.Debug("[SelectionModel] SelectRange: mode is Single, calling SelectIndex with end={End}", endIndex);
            SelectIndex(endIndex);
            return;
        }

        var lower = Math.Min(startIndex, endIndex);
        var upper = Math.Max(startIndex, endIndex);
        Log.Debug("[SelectionModel] SelectRange: lower={Lower}, upper={Upper}", lower, upper);

        var removed = new List<int>();
        if (clearExisting)
        {
            foreach (var selected in _selectedIndices.ToList())
            {
                if (selected >= lower && selected <= upper)
                {
                    continue;
                }

                _selectedIndices.Remove(selected);
                removed.Add(selected);
                Log.Debug("[SelectionModel] SelectRange: removed index={Index} (outside range)", selected);
            }
            Log.Debug("[SelectionModel] SelectRange: clearedExisting removed {Count} items", removed.Count);
        }

        var added = new List<int>();
        for (var index = lower; index <= upper; index++)
        {
            if (_selectedIndices.Add(index))
            {
                added.Add(index);
                Log.Debug("[SelectionModel] SelectRange: added index={Index}", index);
            }
        }

        Log.Debug("[SelectionModel] SelectRange: added {AddedCount} items, removed {RemovedCount} items", added.Count, removed.Count);
        RaiseChanged(removed, added);
    }

    public bool IsSelected(int index)
    {
        var result = _selectedIndices.Contains(index);
        Log.Debug("[SelectionModel] IsSelected called for index={Index}, result={Result}", index, result);
        return result;
    }

    public void SetAnchorIndex(int index)
    {
        var oldAnchor = _anchorIndex;
        _anchorIndex = index >= 0 && index < _items.Count ? index : -1;
        Log.Debug("[SelectionModel] SetAnchorIndex: old={OldAnchor}, new={NewAnchor}", oldAnchor, _anchorIndex);
    }

    private void CoerceSelectionForMode()
    {
        Log.Debug("[SelectionModel] CoerceSelectionForMode called, mode={Mode}, selectedCount={Count}", _mode, _selectedIndices.Count);
        if (_mode != SelectionMode.Single || _selectedIndices.Count <= 1)
        {
            Log.Debug("[SelectionModel] CoerceSelectionForMode: no coercion needed, early return");
            return;
        }

        var retainedIndex = _anchorIndex >= 0 && _selectedIndices.Contains(_anchorIndex)
            ? _anchorIndex
            : _selectedIndices.Min;
        var removed = _selectedIndices.Where(index => index != retainedIndex).ToList();

        Log.Debug("[SelectionModel] CoerceSelectionForMode: retaining index={RetainedIndex}, removing {Count} items", retainedIndex, removed.Count);

        _selectedIndices.Clear();
        _selectedIndices.Add(retainedIndex);
        _anchorIndex = retainedIndex;
        RaiseChanged(removed, Array.Empty<int>());
        Log.Information("[SelectionModel] CoerceSelectionForMode: coercion completed, single selection enforced");
    }

    private void RaiseChanged(IReadOnlyList<int> removedIndices, IReadOnlyList<int> addedIndices)
    {
        Log.Debug("[SelectionModel] RaiseChanged: removed={RemovedCount}, added={AddedCount}", removedIndices.Count, addedIndices.Count);
        if (removedIndices.Count == 0 && addedIndices.Count == 0)
        {
            Log.Debug("[SelectionModel] RaiseChanged: no changes, early return");
            return;
        }

        var removedItems = removedIndices
            .Where(index => index >= 0 && index < _items.Count)
            .Select(index => _items[index])
            .ToList();
        var addedItems = addedIndices
            .Where(index => index >= 0 && index < _items.Count)
            .Select(index => _items[index])
            .ToList();

        Log.Debug("[SelectionModel] RaiseChanged: invoking Changed event with removedItems={RemovedItems}, addedItems={AddedItems}", removedItems, addedItems);
        Changed?.Invoke(this, new SelectionModelChangedEventArgs(removedIndices, addedIndices, removedItems, addedItems));
    }
}
