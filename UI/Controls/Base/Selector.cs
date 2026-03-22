using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Selector : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Selector>();

    public static readonly RoutedEvent SelectionChangedEvent =
        new(nameof(SelectionChanged), RoutingStrategy.Bubble);

    public static readonly DependencyProperty SelectedIndexProperty =
        DependencyProperty.Register(
            nameof(SelectedIndex),
            typeof(int),
            typeof(Selector),
            new FrameworkPropertyMetadata(
                -1,
                FrameworkPropertyMetadataOptions.None,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Selector selector && args.NewValue is int selectedIndex)
                    {
                        selector.OnSelectedIndexPropertyChanged(selectedIndex);
                    }
                }));

    public static readonly DependencyProperty SelectedItemProperty =
        DependencyProperty.Register(
            nameof(SelectedItem),
            typeof(object),
            typeof(Selector),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.None,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Selector selector)
                    {
                        selector.OnSelectedItemPropertyChanged(args.NewValue);
                    }
                }));

    public static readonly DependencyProperty SelectedValueProperty =
        DependencyProperty.Register(
            nameof(SelectedValue),
            typeof(object),
            typeof(Selector),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.None,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Selector selector)
                    {
                        selector.OnSelectedValuePropertyChanged(args.NewValue);
                    }
                }));

    public static readonly DependencyProperty SelectedValuePathProperty =
        DependencyProperty.Register(
            nameof(SelectedValuePath),
            typeof(string),
            typeof(Selector),
            new FrameworkPropertyMetadata(
                string.Empty,
                FrameworkPropertyMetadataOptions.None,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Selector selector)
                    {
                        selector.SyncSelectedValueFromModel();
                    }
                }));

    public static readonly DependencyProperty IsSynchronizedWithCurrentItemProperty =
        DependencyProperty.Register(
            nameof(IsSynchronizedWithCurrentItem),
            typeof(bool),
            typeof(Selector),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.None,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Selector selector && args.NewValue is bool isEnabled)
                    {
                        selector.OnIsSynchronizedWithCurrentItemChanged(isEnabled);
                    }
                }));

    public static readonly DependencyProperty SelectionModeProperty =
        DependencyProperty.Register(
            nameof(SelectionMode),
            typeof(SelectionMode),
            typeof(Selector),
            new FrameworkPropertyMetadata(
                SelectionMode.Single,
                FrameworkPropertyMetadataOptions.None,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is Selector selector && args.NewValue is SelectionMode mode)
                    {
                        selector._selectionModel.Mode = mode;
                    }
                }));

    private readonly SelectionModel _selectionModel = new();
    private IReadOnlyList<object> _selectedItems = Array.Empty<object>();
    private bool _isSynchronizingSelection;
    private bool _isSynchronizingSelectedValue;
    private bool _isSynchronizingCurrentItem;
    private ICollectionView? _observedItemsSourceView;

    protected Selector()
    {
        Log.Debug("[Selector] Selector constructor entered");
        _selectionModel.Changed += OnSelectionModelChanged;
        Log.Debug("[Selector] Selector constructor exiting, SelectionModel.Changed handler attached");
    }

    public event System.EventHandler<SelectionChangedEventArgs> SelectionChanged
    {
        add
        {
            Log.Debug("[Selector] SelectionChanged event handler added");
            AddHandler(SelectionChangedEvent, value);
        }
        remove
        {
            Log.Debug("[Selector] SelectionChanged event handler removed");
            RemoveHandler(SelectionChangedEvent, value);
        }
    }

    public int SelectedIndex
    {
        get
        {
            var value = GetValue<int>(SelectedIndexProperty);
            Log.Debug("[Selector] SelectedIndex getter returned {SelectedIndex}", value);
            return value;
        }
        set
        {
            Log.Debug("[Selector] SelectedIndex setter entered with value={SelectedIndex}", value);
            SetValue(SelectedIndexProperty, value);
            Log.Debug("[Selector] SelectedIndex setter exiting");
        }
    }

    public object? SelectedItem
    {
        get
        {
            var value = GetValue(SelectedItemProperty);
            Log.Debug("[Selector] SelectedItem getter returned {SelectedItem}", value);
            return value;
        }
        set
        {
            Log.Debug("[Selector] SelectedItem setter entered with value={SelectedItem}", value);
            SetValue(SelectedItemProperty, value);
            Log.Debug("[Selector] SelectedItem setter exiting");
        }
    }

    public object? SelectedValue
    {
        get
        {
            var value = GetValue(SelectedValueProperty);
            Log.Debug("[Selector] SelectedValue getter returned {SelectedValue}", value);
            return value;
        }
        set
        {
            Log.Debug("[Selector] SelectedValue setter entered with value={SelectedValue}", value);
            SetValue(SelectedValueProperty, value);
            Log.Debug("[Selector] SelectedValue setter exiting");
        }
    }

    public string SelectedValuePath
    {
        get
        {
            var value = GetValue<string>(SelectedValuePathProperty);
            Log.Debug("[Selector] SelectedValuePath getter returned {SelectedValuePath}", value);
            return value;
        }
        set
        {
            Log.Debug("[Selector] SelectedValuePath setter entered with value={SelectedValuePath}", value);
            SetValue(SelectedValuePathProperty, value);
            Log.Debug("[Selector] SelectedValuePath setter exiting");
        }
    }

    public bool IsSynchronizedWithCurrentItem
    {
        get
        {
            var value = GetValue<bool>(IsSynchronizedWithCurrentItemProperty);
            Log.Debug("[Selector] IsSynchronizedWithCurrentItem getter returned {IsSynchronizedWithCurrentItem}", value);
            return value;
        }
        set
        {
            Log.Debug("[Selector] IsSynchronizedWithCurrentItem setter entered with value={IsSynchronizedWithCurrentItem}", value);
            SetValue(IsSynchronizedWithCurrentItemProperty, value);
            Log.Debug("[Selector] IsSynchronizedWithCurrentItem setter exiting");
        }
    }

    public SelectionMode SelectionMode
    {
        get
        {
            var value = GetValue<SelectionMode>(SelectionModeProperty);
            Log.Debug("[Selector] SelectionMode getter returned {SelectionMode}", value);
            return value;
        }
        set
        {
            Log.Debug("[Selector] SelectionMode setter entered with value={SelectionMode}", value);
            SetValue(SelectionModeProperty, value);
            Log.Debug("[Selector] SelectionMode setter exiting");
        }
    }

    public IReadOnlyList<int> SelectedIndices => _selectionModel.SelectedIndices;

    public IReadOnlyList<object> SelectedItems => _selectedItems;

    protected override void OnItemsChanged()
    {
        Log.Debug("[Selector] OnItemsChanged entered");
        base.OnItemsChanged();
        Log.Debug("[Selector] OnItemsChanged: base.OnItemsChanged called");

        UpdateObservedItemsSourceViewSubscription();
        Log.Debug("[Selector] OnItemsChanged: UpdateObservedItemsSourceViewSubscription called");

        if (ItemsSourceView != null)
        {
            Log.Debug("[Selector] OnItemsChanged: ItemsSourceView is not null, projecting items");
            var projectedItems = new List<object>();
            foreach (var item in ItemsSourceView)
            {
                Log.Debug("[Selector] OnItemsChanged: projecting item={Item}", item);
                projectedItems.Add(item!);
            }

            Log.Debug("[Selector] OnItemsChanged: calling ReplaceItems with count={Count}", projectedItems.Count);
            _selectionModel.ReplaceItems(projectedItems);
        }
        else
        {
            Log.Debug("[Selector] OnItemsChanged: ItemsSourceView is null, using Items collection");
            _selectionModel.ReplaceItems(Items);
        }

        if (ShouldPullSelectionFromCurrentItem())
        {
            Log.Debug("[Selector] OnItemsChanged: ShouldPullSelectionFromCurrentItem is true, calling PullSelectionFromCurrentItem");
            PullSelectionFromCurrentItem();
        }
        else
        {
            Log.Debug("[Selector] OnItemsChanged: ShouldPullSelectionFromCurrentItem is false, skipping pull");
        }

        Log.Debug("[Selector] OnItemsChanged: calling SyncSelectionPropertiesFromModel");
        SyncSelectionPropertiesFromModel();
        Log.Debug("[Selector] OnItemsChanged exiting");
    }

    protected override void OnItemsIncrementalChanged(System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[Selector] OnItemsIncrementalChanged entered with action={Action}, newStartingIndex={NewStartingIndex}", e.Action, e.NewStartingIndex);

        if (ItemsSourceView != null &&
            e.Action == System.Collections.Specialized.NotifyCollectionChangedAction.Add &&
            e.NewItems != null &&
            e.NewItems.Count > 0)
        {
            Log.Debug("[Selector] OnItemsIncrementalChanged: handling incremental add, newItems.Count={Count}", e.NewItems.Count);
            var insertIndex = e.NewStartingIndex < 0 ? _selectionModel.Count : e.NewStartingIndex;
            var clampedInsertIndex = Math.Clamp(insertIndex, 0, _selectionModel.Count);
            Log.Debug("[Selector] OnItemsIncrementalChanged: calculated insertIndex={InsertIndex}, clamped={ClampedInsertIndex}", insertIndex, clampedInsertIndex);
            _selectionModel.InsertItems(clampedInsertIndex, e.NewItems);
            Log.Debug("[Selector] OnItemsIncrementalChanged: calling SyncSelectionPropertiesFromModel after insert");
            SyncSelectionPropertiesFromModel();
            Log.Debug("[Selector] OnItemsIncrementalChanged early return");
            return;
        }

        Log.Debug("[Selector] OnItemsIncrementalChanged: falling through to OnItemsChanged");
        OnItemsChanged();
        Log.Debug("[Selector] OnItemsIncrementalChanged exiting");
    }

    protected virtual void OnSelectionChanged(SelectionChangedEventArgs args)
    {
        Log.Debug("[Selector] OnSelectionChanged entered with removedCount={RemovedCount}, addedCount={AddedCount}",
            args.RemovedItems?.Count ?? 0, args.AddedItems?.Count ?? 0);
        Log.Debug("[Selector] OnSelectionChanged exiting (virtual method, no-op base)");
    }

    protected void SetSelectedIndexInternal(int index)
    {
        Log.Debug("[Selector] SetSelectedIndexInternal entered with index={Index}", index);
        _selectionModel.SelectIndex(index);
        Log.Debug("[Selector] SetSelectedIndexInternal exiting");
    }

    protected void SelectOnlyIndexInternal(int index)
    {
        Log.Debug("[Selector] SelectOnlyIndexInternal entered with index={Index}", index);
        _selectionModel.SelectOnlyIndex(index);
        Log.Debug("[Selector] SelectOnlyIndexInternal exiting");
    }

    protected void ToggleSelectedIndexInternal(int index)
    {
        Log.Debug("[Selector] ToggleSelectedIndexInternal entered with index={Index}", index);
        _selectionModel.ToggleIndex(index);
        Log.Debug("[Selector] ToggleSelectedIndexInternal exiting");
    }

    protected void SelectRangeInternal(int anchorIndex, int targetIndex, bool clearExisting)
    {
        Log.Debug("[Selector] SelectRangeInternal entered with anchorIndex={AnchorIndex}, targetIndex={TargetIndex}, clearExisting={ClearExisting}",
            anchorIndex, targetIndex, clearExisting);
        _selectionModel.SelectRange(anchorIndex, targetIndex, clearExisting);
        Log.Debug("[Selector] SelectRangeInternal exiting");
    }

    protected void SetSelectionAnchorInternal(int index)
    {
        Log.Debug("[Selector] SetSelectionAnchorInternal entered with index={Index}", index);
        _selectionModel.SetAnchorIndex(index);
        Log.Debug("[Selector] SetSelectionAnchorInternal exiting");
    }

    protected int GetSelectionAnchorIndexInternal()
    {
        Log.Debug("[Selector] GetSelectionAnchorIndexInternal entered");
        var anchorIndex = _selectionModel.AnchorIndex;
        Log.Debug("[Selector] GetSelectionAnchorIndexInternal exiting with anchorIndex={AnchorIndex}", anchorIndex);
        return anchorIndex;
    }

    protected void SelectAllInternal()
    {
        Log.Debug("[Selector] SelectAllInternal entered");
        _selectionModel.SelectAll();
        Log.Debug("[Selector] SelectAllInternal exiting");
    }

    protected void ClearSelectionInternal()
    {
        Log.Debug("[Selector] ClearSelectionInternal entered");
        _selectionModel.Clear();
        Log.Debug("[Selector] ClearSelectionInternal exiting");
    }

    protected void ReplaceSelectionItemsInternal(IEnumerable<object?> items)
    {
        Log.Debug("[Selector] ReplaceSelectionItemsInternal entered");
        var itemsList = items.Select(item => item!).ToList();
        Log.Debug("[Selector] ReplaceSelectionItemsInternal: replacing with count={Count}", itemsList.Count);
        _selectionModel.ReplaceItems(itemsList);
        Log.Debug("[Selector] ReplaceSelectionItemsInternal: calling SyncSelectionPropertiesFromModel");
        SyncSelectionPropertiesFromModel();
        Log.Debug("[Selector] ReplaceSelectionItemsInternal exiting");
    }

    protected bool IsSelectedIndexInternal(int index)
    {
        Log.Debug("[Selector] IsSelectedIndexInternal entered with index={Index}", index);
        var isSelected = _selectionModel.IsSelected(index);
        Log.Debug("[Selector] IsSelectedIndexInternal exiting with isSelected={IsSelected}", isSelected);
        return isSelected;
    }

    private void OnSelectedIndexPropertyChanged(int selectedIndex)
    {
        Log.Debug("[Selector] OnSelectedIndexPropertyChanged entered with selectedIndex={SelectedIndex}", selectedIndex);

        if (_isSynchronizingSelection)
        {
            Log.Debug("[Selector] OnSelectedIndexPropertyChanged: _isSynchronizingSelection is true, early return");
            return;
        }

        Log.Debug("[Selector] OnSelectedIndexPropertyChanged: calling SelectIndex");
        _selectionModel.SelectIndex(selectedIndex);
        Log.Debug("[Selector] OnSelectedIndexPropertyChanged exiting");
    }

    private void OnSelectedItemPropertyChanged(object? selectedItem)
    {
        Log.Debug("[Selector] OnSelectedItemPropertyChanged entered with selectedItem={SelectedItem}", selectedItem);

        if (_isSynchronizingSelection)
        {
            Log.Debug("[Selector] OnSelectedItemPropertyChanged: _isSynchronizingSelection is true, early return");
            return;
        }

        Log.Debug("[Selector] OnSelectedItemPropertyChanged: calling SelectOnlyItem");
        _selectionModel.SelectOnlyItem(selectedItem);
        Log.Debug("[Selector] OnSelectedItemPropertyChanged exiting");
    }

    private void OnSelectedValuePropertyChanged(object? selectedValue)
    {
        Log.Debug("[Selector] OnSelectedValuePropertyChanged entered with selectedValue={SelectedValue}", selectedValue);

        if (_isSynchronizingSelectedValue)
        {
            Log.Debug("[Selector] OnSelectedValuePropertyChanged: _isSynchronizingSelectedValue is true, early return");
            return;
        }

        if (selectedValue == null)
        {
            Log.Debug("[Selector] OnSelectedValuePropertyChanged: selectedValue is null, clearing selection");
            _selectionModel.Clear();
            Log.Debug("[Selector] OnSelectedValuePropertyChanged early return after clear");
            return;
        }

        Log.Debug("[Selector] OnSelectedValuePropertyChanged: finding index by selectedValue");
        var selectedIndex = FindIndexBySelectedValue(selectedValue);
        Log.Debug("[Selector] OnSelectedValuePropertyChanged: FindIndexBySelectedValue returned {SelectedIndex}", selectedIndex);

        if (selectedIndex >= 0)
        {
            Log.Debug("[Selector] OnSelectedValuePropertyChanged: selectedIndex >= 0, calling SelectOnlyIndex");
            _selectionModel.SelectOnlyIndex(selectedIndex);
        }
        else
        {
            Log.Warning("[Selector] OnSelectedValuePropertyChanged: selectedIndex < 0, could not find matching item for selectedValue={SelectedValue}", selectedValue);
        }

        Log.Debug("[Selector] OnSelectedValuePropertyChanged exiting");
    }

    private void OnIsSynchronizedWithCurrentItemChanged(bool isEnabled)
    {
        Log.Debug("[Selector] OnIsSynchronizedWithCurrentItemChanged entered with isEnabled={IsEnabled}", isEnabled);

        if (!isEnabled)
        {
            Log.Debug("[Selector] OnIsSynchronizedWithCurrentItemChanged: isEnabled is false, early return");
            return;
        }

        if (ShouldPullSelectionFromCurrentItem())
        {
            Log.Debug("[Selector] OnIsSynchronizedWithCurrentItemChanged: ShouldPullSelectionFromCurrentItem is true, pulling selection");
            PullSelectionFromCurrentItem();
            Log.Debug("[Selector] OnIsSynchronizedWithCurrentItemChanged early return after pull");
            return;
        }

        Log.Debug("[Selector] OnIsSynchronizedWithCurrentItemChanged: pushing current item from selection");
        PushCurrentItemFromSelection();
        Log.Debug("[Selector] OnIsSynchronizedWithCurrentItemChanged exiting");
    }

    private void OnSelectionModelChanged(object? sender, SelectionModelChangedEventArgs args)
    {
        Log.Debug("[Selector] OnSelectionModelChanged entered with removedCount={RemovedCount}, addedCount={AddedCount}",
            args.RemovedItems?.Count ?? 0, args.AddedItems?.Count ?? 0);

        Log.Debug("[Selector] OnSelectionModelChanged: calling SyncSelectionPropertiesFromModel");
        SyncSelectionPropertiesFromModel();

        var routedArgs = new SelectionChangedEventArgs(
            SelectionChangedEvent,
            args.RemovedItems,
            args.AddedItems);
        Log.Debug("[Selector] OnSelectionModelChanged: raising SelectionChangedEvent");
        RaiseRoutedEvent(SelectionChangedEvent, routedArgs);

        Log.Debug("[Selector] OnSelectionModelChanged: calling virtual OnSelectionChanged");
        OnSelectionChanged(routedArgs);
        Log.Debug("[Selector] OnSelectionModelChanged exiting");
    }

    private void SyncSelectionPropertiesFromModel()
    {
        Log.Debug("[Selector] SyncSelectionPropertiesFromModel entered");
        _isSynchronizingSelection = true;
        Log.Debug("[Selector] SyncSelectionPropertiesFromModel: _isSynchronizingSelection set to true");

        try
        {
            SelectedIndex = _selectionModel.SelectedIndex;
            Log.Debug("[Selector] SyncSelectionPropertiesFromModel: set SelectedIndex={SelectedIndex}", _selectionModel.SelectedIndex);

            SelectedItem = _selectionModel.SelectedItem;
            Log.Debug("[Selector] SyncSelectionPropertiesFromModel: set SelectedItem={SelectedItem}", _selectionModel.SelectedItem);
        }
        finally
        {
            _isSynchronizingSelection = false;
            Log.Debug("[Selector] SyncSelectionPropertiesFromModel: _isSynchronizingSelection reset to false in finally block");
        }

        _selectedItems = new ReadOnlyCollection<object>(new List<object>(_selectionModel.SelectedItems));
        Log.Debug("[Selector] SyncSelectionPropertiesFromModel: _selectedItems updated with count={Count}", _selectedItems.Count);

        Log.Debug("[Selector] SyncSelectionPropertiesFromModel: calling SyncSelectedValueFromModel");
        SyncSelectedValueFromModel();

        Log.Debug("[Selector] SyncSelectionPropertiesFromModel: calling PushCurrentItemFromSelection");
        PushCurrentItemFromSelection();
        Log.Debug("[Selector] SyncSelectionPropertiesFromModel exiting");
    }

    private void SyncSelectedValueFromModel()
    {
        Log.Debug("[Selector] SyncSelectedValueFromModel entered");
        _isSynchronizingSelectedValue = true;
        Log.Debug("[Selector] SyncSelectedValueFromModel: _isSynchronizingSelectedValue set to true");

        try
        {
            SelectedValue = ResolveSelectedValue(SelectedItem);
            Log.Debug("[Selector] SyncSelectedValueFromModel: set SelectedValue={SelectedValue}", SelectedValue);
        }
        finally
        {
            _isSynchronizingSelectedValue = false;
            Log.Debug("[Selector] SyncSelectedValueFromModel: _isSynchronizingSelectedValue reset to false in finally block");
        }

        Log.Debug("[Selector] SyncSelectedValueFromModel exiting");
    }

    private object? ResolveSelectedValue(object? selectedItem)
    {
        Log.Debug("[Selector] ResolveSelectedValue entered with selectedItem={SelectedItem}", selectedItem);

        if (selectedItem == null)
        {
            Log.Debug("[Selector] ResolveSelectedValue: selectedItem is null, returning null");
            return null;
        }

        if (string.IsNullOrWhiteSpace(SelectedValuePath))
        {
            Log.Debug("[Selector] ResolveSelectedValue: SelectedValuePath is empty, returning selectedItem directly");
            return selectedItem;
        }

        Log.Debug("[Selector] ResolveSelectedValue: resolving path {SelectedValuePath} on selectedItem", SelectedValuePath);
        var resolvedValue = BindingExpressionUtilities.ResolvePathValue(selectedItem, SelectedValuePath);
        Log.Debug("[Selector] ResolveSelectedValue exiting with resolvedValue={ResolvedValue}", resolvedValue);
        return resolvedValue;
    }

    private int FindIndexBySelectedValue(object? selectedValue)
    {
        Log.Debug("[Selector] FindIndexBySelectedValue entered with selectedValue={SelectedValue}", selectedValue);

        if (selectedValue == null)
        {
            Log.Debug("[Selector] FindIndexBySelectedValue: selectedValue is null, returning -1");
            return -1;
        }

        var projectedItems = ItemsSourceView != null
            ? EnumerateProjectedItems()
            : new List<object?>(Items);
        Log.Debug("[Selector] FindIndexBySelectedValue: searching through count={Count}", projectedItems.Count);

        for (var i = 0; i < projectedItems.Count; i++)
        {
            var candidateValue = string.IsNullOrWhiteSpace(SelectedValuePath)
                ? projectedItems[i]
                : BindingExpressionUtilities.ResolvePathValue(projectedItems[i]!, SelectedValuePath);
            Log.Debug("[Selector] FindIndexBySelectedValue: index={Index}, candidateValue={CandidateValue}", i, candidateValue);

            if (Equals(candidateValue, selectedValue))
            {
                Log.Debug("[Selector] FindIndexBySelectedValue: match found at index={Index}, returning", i);
                return i;
            }
        }

        Log.Warning("[Selector] FindIndexBySelectedValue: no match found for selectedValue={SelectedValue}, returning -1", selectedValue);
        return -1;
    }

    private List<object?> EnumerateProjectedItems()
    {
        Log.Debug("[Selector] EnumerateProjectedItems entered");
        var items = new List<object?>();

        if (ItemsSourceView == null)
        {
            Log.Debug("[Selector] EnumerateProjectedItems: ItemsSourceView is null, returning empty list");
            return items;
        }

        Log.Debug("[Selector] EnumerateProjectedItems: enumerating ItemsSourceView");
        var count = 0;
        foreach (var item in ItemsSourceView)
        {
            items.Add(item);
            count++;
            Log.Debug("[Selector] EnumerateProjectedItems: added item index={Index}, item={Item}", count - 1, item);
        }

        Log.Debug("[Selector] EnumerateProjectedItems exiting with count={Count}", items.Count);
        return items;
    }

    private void UpdateObservedItemsSourceViewSubscription()
    {
        Log.Debug("[Selector] UpdateObservedItemsSourceViewSubscription entered");

        if (ReferenceEquals(_observedItemsSourceView, ItemsSourceView))
        {
            Log.Debug("[Selector] UpdateObservedItemsSourceViewSubscription: _observedItemsSourceView equals ItemsSourceView, no change, early return");
            return;
        }

        Log.Debug("[Selector] UpdateObservedItemsSourceViewSubscription: view changed, updating subscription");

        if (_observedItemsSourceView != null)
        {
            Log.Debug("[Selector] UpdateObservedItemsSourceViewSubscription: unsubscribing from previous _observedItemsSourceView.CurrentChanged");
            _observedItemsSourceView.CurrentChanged -= OnItemsSourceViewCurrentChanged;
        }

        _observedItemsSourceView = ItemsSourceView;
        Log.Debug("[Selector] UpdateObservedItemsSourceViewSubscription: updated _observedItemsSourceView reference");

        if (_observedItemsSourceView != null)
        {
            Log.Debug("[Selector] UpdateObservedItemsSourceViewSubscription: subscribing to _observedItemsSourceView.CurrentChanged");
            _observedItemsSourceView.CurrentChanged += OnItemsSourceViewCurrentChanged;
        }
        else
        {
            Log.Debug("[Selector] UpdateObservedItemsSourceViewSubscription: _observedItemsSourceView is null, no subscription");
        }

        Log.Debug("[Selector] UpdateObservedItemsSourceViewSubscription exiting");
    }

    private void OnItemsSourceViewCurrentChanged(object? sender, EventArgs e)
    {
        Log.Debug("[Selector] OnItemsSourceViewCurrentChanged entered with sender={Sender}", sender);

        if (!ShouldPullSelectionFromCurrentItem())
        {
            Log.Debug("[Selector] OnItemsSourceViewCurrentChanged: ShouldPullSelectionFromCurrentItem is false, early return");
            return;
        }

        Log.Debug("[Selector] OnItemsSourceViewCurrentChanged: calling PullSelectionFromCurrentItem");
        PullSelectionFromCurrentItem();
        Log.Debug("[Selector] OnItemsSourceViewCurrentChanged exiting");
    }

    private bool ShouldPullSelectionFromCurrentItem()
    {
        var result = IsSynchronizedWithCurrentItem &&
               !_isSynchronizingCurrentItem &&
               ItemsSourceView != null &&
               SelectionMode == SelectionMode.Single;
        Log.Debug("[Selector] ShouldPullSelectionFromCurrentItem exiting with result={Result}, IsSynchronizedWithCurrentItem={IsSynced}, _isSynchronizingCurrentItem={IsSyncingCurrentItem}, ItemsSourceView={ItemsSourceView}, SelectionMode={SelectionMode}",
            result, IsSynchronizedWithCurrentItem, _isSynchronizingCurrentItem, ItemsSourceView != null, SelectionMode);
        return result;
    }

    private void PullSelectionFromCurrentItem()
    {
        Log.Debug("[Selector] PullSelectionFromCurrentItem entered");

        if (ItemsSourceView == null)
        {
            Log.Debug("[Selector] PullSelectionFromCurrentItem: ItemsSourceView is null, early return");
            return;
        }

        _isSynchronizingCurrentItem = true;
        Log.Debug("[Selector] PullSelectionFromCurrentItem: _isSynchronizingCurrentItem set to true");

        try
        {
            if (ItemsSourceView.CurrentItem == null)
            {
                Log.Debug("[Selector] PullSelectionFromCurrentItem: CurrentItem is null, clearing selection");
                _selectionModel.Clear();
            }
            else
            {
                Log.Debug("[Selector] PullSelectionFromCurrentItem: selecting CurrentItem={CurrentItem}", ItemsSourceView.CurrentItem);
                _selectionModel.SelectOnlyItem(ItemsSourceView.CurrentItem);
            }
        }
        finally
        {
            _isSynchronizingCurrentItem = false;
            Log.Debug("[Selector] PullSelectionFromCurrentItem: _isSynchronizingCurrentItem reset to false in finally block");
        }

        Log.Debug("[Selector] PullSelectionFromCurrentItem exiting");
    }

    private void PushCurrentItemFromSelection()
    {
        Log.Debug("[Selector] PushCurrentItemFromSelection entered");

        if (!IsSynchronizedWithCurrentItem ||
            _isSynchronizingCurrentItem ||
            ItemsSourceView == null ||
            SelectionMode != SelectionMode.Single)
        {
            Log.Debug("[Selector] PushCurrentItemFromSelection: condition not met, early return. IsSynchronizedWithCurrentItem={IsSynced}, _isSynchronizingCurrentItem={IsSyncing}, ItemsSourceView={ItemsSourceView}, SelectionMode={SelectionMode}",
                IsSynchronizedWithCurrentItem, _isSynchronizingCurrentItem, ItemsSourceView != null, SelectionMode);
            return;
        }

        _isSynchronizingCurrentItem = true;
        Log.Debug("[Selector] PushCurrentItemFromSelection: _isSynchronizingCurrentItem set to true");

        try
        {
            if (SelectedItem == null)
            {
                Log.Debug("[Selector] PushCurrentItemFromSelection: SelectedItem is null, moving current to position -1");
                _ = ItemsSourceView.MoveCurrentToPosition(-1);
            }
            else
            {
                Log.Debug("[Selector] PushCurrentItemFromSelection: moving current to SelectedItem={SelectedItem}", SelectedItem);
                _ = ItemsSourceView.MoveCurrentTo(SelectedItem);
            }
        }
        finally
        {
            _isSynchronizingCurrentItem = false;
            Log.Debug("[Selector] PushCurrentItemFromSelection: _isSynchronizingCurrentItem reset to false in finally block");
        }

        Log.Debug("[Selector] PushCurrentItemFromSelection exiting");
    }
}
