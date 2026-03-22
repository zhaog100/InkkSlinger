using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Reflection;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class CollectionView : ICollectionView
{
    private static readonly ReadOnlyCollection<CollectionViewGroup> EmptyGroups = new([]);
    private static readonly Serilog.ILogger Log = Logger.GetFor<CollectionView>();

    private readonly IEnumerable _source;
    private readonly List<object?> _viewItems = [];
    private ReadOnlyCollection<CollectionViewGroup> _groups = EmptyGroups;
    private Predicate<object?>? _filter;
    private int _currentPosition = -1;
    private object? _currentItem;
    private INotifyCollectionChanged? _sourceNotifier;
    private int _deferRefreshCount;
    private bool _refreshDeferred;

    public CollectionView(IEnumerable source)
    {
        Log.Debug("[CollectionView] Constructor entry with source={SourceType}", source?.GetType().Name ?? "null");

        if (source == null)
        {
            Log.Error("[CollectionView] Constructor received null source, throwing ArgumentNullException");
            throw new ArgumentNullException(nameof(source));
        }

        _source = source;
        SortDescriptions = new ObservableCollection<SortDescription>();
        GroupDescriptions = new ObservableCollection<GroupDescription>();
        SortDescriptions.CollectionChanged += OnSortDescriptionsChanged;
        GroupDescriptions.CollectionChanged += OnGroupDescriptionsChanged;
        Log.Debug("[CollectionView] Constructor attaching source collection");
        AttachSourceCollection(_source);
        Log.Information("[CollectionView] Constructor calling Refresh");
        Refresh();

        Log.Information("[CollectionView] Constructor completed, viewItems count={ViewItemsCount}", _viewItems.Count);
    }

    public IEnumerable SourceCollection => _source;

    public Predicate<object?>? Filter
    {
        get => _filter;
        set
        {
            Log.Debug("[CollectionView] Filter setter entry, currentFilter={HasFilter}, newFilter={HasFilterNew}",
                _filter != null, value != null);

            if (ReferenceEquals(_filter, value))
            {
                Log.Debug("[CollectionView] Filter setter early exit - same reference");
                return;
            }

            _filter = value;
            Log.Information("[CollectionView] Filter setter changed, raising PropertyChanged");
            OnPropertyChanged(nameof(Filter));
            Log.Debug("[CollectionView] Filter setter calling Refresh");
            Refresh();
        }
    }

    public ObservableCollection<SortDescription> SortDescriptions { get; }

    public ObservableCollection<GroupDescription> GroupDescriptions { get; }

    public ReadOnlyCollection<CollectionViewGroup> Groups => _groups;

    public object? CurrentItem => _currentItem;

    public int CurrentPosition => _currentPosition;

    public bool IsCurrentBeforeFirst => _currentPosition < 0;

    public bool IsCurrentAfterLast => _viewItems.Count > 0 && _currentPosition >= _viewItems.Count;

    public event EventHandler? CurrentChanged;

    public event NotifyCollectionChangedEventHandler? CollectionChanged;

    public event PropertyChangedEventHandler? PropertyChanged;

    public IEnumerator GetEnumerator()
    {
        Log.Debug("[CollectionView] GetEnumerator entry, returning viewItems with count={Count}", _viewItems.Count);
        return _viewItems.GetEnumerator();
    }

    public virtual void Refresh()
    {
        Log.Debug("[CollectionView] Refresh entry, deferRefreshCount={DeferRefreshCount}, refreshDeferred={RefreshDeferred}",
            _deferRefreshCount, _refreshDeferred);

        if (_deferRefreshCount > 0)
        {
            _refreshDeferred = true;
            Log.Information("[CollectionView] Refresh deferred, deferCount={DeferRefreshCount}", _deferRefreshCount);
            return;
        }

        Log.Information("[CollectionView] Refresh proceeding to RefreshCore");
        RefreshCore();
    }

    public IDisposable DeferRefresh()
    {
        _deferRefreshCount++;
        Log.Information("[CollectionView] DeferRefresh entered, new deferCount={DeferRefreshCount}", _deferRefreshCount);
        return new RefreshDeferral(this);
    }

    private void RefreshCore()
    {
        var previousCurrentItem = _currentItem;
        var previousCurrentPosition = _currentPosition;
        var previousGroups = _groups;

        Log.Debug("[CollectionView] RefreshCore entry, previousCurrentItem={PreviousCurrentItem}, previousPosition={PreviousPosition}, previousGroupsCount={PreviousGroupsCount}",
            previousCurrentItem, previousCurrentPosition, previousGroups.Count);

        var sourceItems = BuildSourceSnapshot();
        Log.Debug("[CollectionView] RefreshCore source snapshot built, itemCount={ItemCount}", sourceItems.Count);

        var filtered = ApplyFilter(sourceItems);
        Log.Debug("[CollectionView] RefreshCore filter applied, filteredCount={FilteredCount}", filtered.Count);

        ApplySort(filtered);
        Log.Debug("[CollectionView] RefreshCore sort applied");

        Log.Debug("[CollectionView] RefreshCore clearing and repopulating viewItems, previousCount={PreviousCount}", _viewItems.Count);
        _viewItems.Clear();
        _viewItems.AddRange(filtered);
        Log.Debug("[CollectionView] RefreshCore viewItems repopulated, newCount={NewCount}", _viewItems.Count);

        _groups = BuildGroupsProjection(_viewItems);
        var groupsChanged = !ReferenceEquals(previousGroups, _groups);
        Log.Debug("[CollectionView] RefreshCore groups built, groupsChanged={GroupsChanged}, newGroupsCount={NewGroupsCount}",
            groupsChanged, _groups.Count);

        RepairCurrent(previousCurrentItem);
        RaiseRefreshNotifications(previousCurrentItem, previousCurrentPosition, groupsChanged);

        Log.Information("[CollectionView] RefreshCore completed, currentItem={CurrentItem}, currentPosition={CurrentPosition}",
            _currentItem, _currentPosition);
    }

    public bool MoveCurrentTo(object? item)
    {
        Log.Debug("[CollectionView] MoveCurrentTo entry, item={Item}", item);

        var index = _viewItems.IndexOf(item);
        Log.Debug("[CollectionView] MoveCurrentTo indexOf={Index}", index);

        if (index < 0)
        {
            Log.Information("[CollectionView] MoveCurrentTo returning false - item not found in viewItems");
            return false;
        }

        Log.Debug("[CollectionView] MoveCurrentTo calling MoveCurrentToPosition with index={Index}", index);
        return MoveCurrentToPosition(index);
    }

    public bool MoveCurrentToFirst()
    {
        Log.Debug("[CollectionView] MoveCurrentToFirst entry, viewItemsCount={ViewItemsCount}, currentPosition={CurrentPosition}",
            _viewItems.Count, _currentPosition);

        var result = _viewItems.Count > 0 && MoveCurrentToPosition(0);
        Log.Information("[CollectionView] MoveCurrentToFirst returning {Result}", result);
        return result;
    }

    public bool MoveCurrentToLast()
    {
        Log.Debug("[CollectionView] MoveCurrentToLast entry, viewItemsCount={ViewItemsCount}, currentPosition={CurrentPosition}",
            _viewItems.Count, _currentPosition);

        var result = _viewItems.Count > 0 && MoveCurrentToPosition(_viewItems.Count - 1);
        Log.Information("[CollectionView] MoveCurrentToLast returning {Result}", result);
        return result;
    }

    public bool MoveCurrentToNext()
    {
        Log.Debug("[CollectionView] MoveCurrentToNext entry, viewItemsCount={ViewItemsCount}, currentPosition={CurrentPosition}",
            _viewItems.Count, _currentPosition);

        if (_viewItems.Count == 0)
        {
            Log.Information("[CollectionView] MoveCurrentToNext returning false - empty view");
            return false;
        }

        var newPosition = Math.Min(_currentPosition + 1, _viewItems.Count);
        Log.Debug("[CollectionView] MoveCurrentToNext calculated position={NewPosition}", newPosition);
        return MoveCurrentToPosition(newPosition);
    }

    public bool MoveCurrentToPrevious()
    {
        Log.Debug("[CollectionView] MoveCurrentToPrevious entry, viewItemsCount={ViewItemsCount}, currentPosition={CurrentPosition}",
            _viewItems.Count, _currentPosition);

        if (_viewItems.Count == 0)
        {
            Log.Information("[CollectionView] MoveCurrentToPrevious returning false - empty view");
            return false;
        }

        var newPosition = Math.Max(_currentPosition - 1, -1);
        Log.Debug("[CollectionView] MoveCurrentToPrevious calculated position={NewPosition}", newPosition);
        return MoveCurrentToPosition(newPosition);
    }

    public bool MoveCurrentToPosition(int position)
    {
        Log.Debug("[CollectionView] MoveCurrentToPosition entry, position={Position}, viewItemsCount={ViewItemsCount}, currentPosition={CurrentPosition}",
            position, _viewItems.Count, _currentPosition);

        if (_viewItems.Count == 0)
        {
            Log.Information("[CollectionView] MoveCurrentToPosition returning false - empty view");
            return false;
        }

        if (position < -1 || position > _viewItems.Count)
        {
            Log.Warning("[CollectionView] MoveCurrentToPosition returning false - position out of range, position={Position}, count={Count}",
                position, _viewItems.Count);
            return false;
        }

        var oldItem = _currentItem;
        var oldPosition = _currentPosition;

        _currentPosition = position;
        _currentItem = position >= 0 && position < _viewItems.Count ? _viewItems[position] : null;

        Log.Debug("[CollectionView] MoveCurrentToPosition updated state, oldItem={OldItem}, oldPosition={OldPosition}, newItem={NewItem}, newPosition={NewPosition}",
            oldItem, oldPosition, _currentItem, _currentPosition);

        RaiseCurrentChangedIfNeeded(oldItem, oldPosition);

        Log.Information("[CollectionView] MoveCurrentToPosition returning true, newPosition={NewPosition}", position);
        return true;
    }

    protected virtual void OnSourceCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[CollectionView] OnSourceCollectionChanged entry, action={Action}", e?.Action);

        _ = sender;

        if (TryHandleSourceCollectionChangedIncrementally(e))
        {
            Log.Debug("[CollectionView] OnSourceCollectionChanged handled incrementally");
            return;
        }

        Log.Information("[CollectionView] OnSourceCollectionChanged falling back to RefreshCore");
        RefreshCore();
    }

    private bool TryHandleSourceCollectionChangedIncrementally(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[CollectionView] TryHandleSourceCollectionChangedIncrementally entry, action={Action}", e?.Action);

        if (_filter != null || SortDescriptions.Count > 0 || GroupDescriptions.Count > 0)
        {
            Log.Debug("[CollectionView] TryHandleSourceCollectionChangedIncrementally returning false - has filter, sort, or group");
            return false;
        }

        if (e.Action != NotifyCollectionChangedAction.Add || e.NewItems == null || e.NewItems.Count == 0)
        {
            Log.Debug("[CollectionView] TryHandleSourceCollectionChangedIncrementally returning false - not an Add action or no new items");
            return false;
        }

        var insertIndex = e.NewStartingIndex;
        Log.Debug("[CollectionView] TryHandleSourceCollectionChangedIncrementally insertIndex={InsertIndex}, viewItemsCount={ViewItemsCount}",
            insertIndex, _viewItems.Count);

        if (insertIndex < 0 || insertIndex > _viewItems.Count)
        {
            Log.Warning("[CollectionView] TryHandleSourceCollectionChangedIncrementally returning false - invalid insertIndex={InsertIndex}", insertIndex);
            return false;
        }

        var previousCurrentItem = _currentItem;
        var previousCurrentPosition = _currentPosition;
        var previousBeforeFirst = IsCurrentBeforeFirst;
        var previousAfterLast = IsCurrentAfterLast;

        Log.Debug("[CollectionView] TryHandleSourceCollectionChangedIncrementally inserting {Count} items at index {InsertIndex}",
            e.NewItems.Count, insertIndex);

        for (var i = 0; i < e.NewItems.Count; i++)
        {
            _viewItems.Insert(insertIndex + i, e.NewItems[i]);
        }

        Log.Debug("[CollectionView] TryHandleSourceCollectionChangedIncrementally items inserted, new viewItems count={Count}", _viewItems.Count);

        RepairCurrent(previousCurrentItem);
        CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Add, e.NewItems, insertIndex));
        RaiseCurrencyNotificationsIfNeeded(previousCurrentItem, previousCurrentPosition, previousBeforeFirst, previousAfterLast);

        Log.Information("[CollectionView] TryHandleSourceCollectionChangedIncrementally returning true - incremental update applied");
        return true;
    }

    private List<object?> BuildSourceSnapshot()
    {
        Log.Debug("[CollectionView] BuildSourceSnapshot entry");

        var result = new List<object?>();
        foreach (var item in _source)
        {
            result.Add(item);
        }

        Log.Debug("[CollectionView] BuildSourceSnapshot returning {Count} items", result.Count);
        return result;
    }

    private List<object?> ApplyFilter(IReadOnlyList<object?> sourceItems)
    {
        Log.Debug("[CollectionView] ApplyFilter entry, sourceCount={SourceCount}, hasFilter={HasFilter}",
            sourceItems.Count, _filter != null);

        if (_filter == null)
        {
            Log.Debug("[CollectionView] ApplyFilter no filter, returning copy of source");
            return new List<object?>(sourceItems);
        }

        var filtered = new List<object?>(sourceItems.Count);
        for (var i = 0; i < sourceItems.Count; i++)
        {
            var item = sourceItems[i];
            if (!_filter(item))
            {
                continue;
            }

            filtered.Add(item);
        }

        Log.Debug("[CollectionView] ApplyFilter returning {Count} filtered items from {SourceCount} source items",
            filtered.Count, sourceItems.Count);
        return filtered;
    }

    private void ApplySort(List<object?> items)
    {
        Log.Debug("[CollectionView] ApplySort entry, itemCount={ItemCount}, sortDescriptionCount={SortCount}",
            items.Count, SortDescriptions.Count);

        if (SortDescriptions.Count == 0)
        {
            Log.Debug("[CollectionView] ApplySort early exit - no sort descriptions");
            return;
        }

        Log.Debug("[CollectionView] ApplySort sorting {Count} items", items.Count);
        items.Sort(CompareItems);
    }

    private int CompareItems(object? left, object? right)
    {
        Log.Debug("[CollectionView] CompareItems entry, left={Left}, right={Right}", left, right);

        for (var i = 0; i < SortDescriptions.Count; i++)
        {
            var description = SortDescriptions[i];
            var leftValue = ReadPathValue(left, description.PropertyName);
            var rightValue = ReadPathValue(right, description.PropertyName);

            Log.Debug("[CollectionView] CompareItems comparing sort description {Index}, property={Property}, leftValue={LeftValue}, rightValue={RightValue}",
                i, description.PropertyName, leftValue, rightValue);

            var compared = CompareValues(leftValue, rightValue);
            if (compared == 0)
            {
                Log.Debug("[CollectionView] CompareItems values equal, continuing to next sort description");
                continue;
            }

            var result = description.Direction == ListSortDirection.Descending
                ? -compared
                : compared;

            Log.Debug("[CollectionView] CompareItems returning {Result} (direction={Direction})", result, description.Direction);
            return result;
        }

        Log.Debug("[CollectionView] CompareItems returning 0 - all sort descriptions equal");
        return 0;
    }

    private static int CompareValues(object? left, object? right)
    {
        Log.Debug("[CollectionView] CompareValues entry, left={Left}, right={Right}", left, right);

        if (ReferenceEquals(left, right))
        {
            Log.Debug("[CollectionView] CompareValues returning 0 - same reference");
            return 0;
        }

        if (left == null)
        {
            Log.Debug("[CollectionView] CompareValues returning -1 - left is null");
            return -1;
        }

        if (right == null)
        {
            Log.Debug("[CollectionView] CompareValues returning 1 - right is null");
            return 1;
        }

        if (left is IComparable comparable)
        {
            try
            {
                var result = comparable.CompareTo(right);
                Log.Debug("[CollectionView] CompareValues IComparable.CompareTo returned {Result}", result);
                return result;
            }
            catch (Exception ex)
            {
                Log.Warning("[CollectionView] CompareValues IComparable.CompareTo threw exception, falling back to string comparison", ex);
            }
        }

        var leftStr = Convert.ToString(left, CultureInfo.InvariantCulture);
        var rightStr = Convert.ToString(right, CultureInfo.InvariantCulture);
        var result2 = string.Compare(leftStr, rightStr, StringComparison.Ordinal);
        Log.Debug("[CollectionView] CompareValues string.Compare returned {Result}", result2);
        return result2;
    }

    private static object? ReadPathValue(object? source, string? path)
    {
        Log.Debug("[CollectionView] ReadPathValue entry, source={Source}, path={Path}", source, path);

        if (source == null || string.IsNullOrWhiteSpace(path))
        {
            Log.Debug("[CollectionView] ReadPathValue returning source (null or empty path)");
            return source;
        }

        object? current = source;
        var segments = path.Split('.', StringSplitOptions.RemoveEmptyEntries);
        Log.Debug("[CollectionView] ReadPathValue splitting path into {Count} segments", segments.Length);

        for (var i = 0; i < segments.Length; i++)
        {
            if (current == null)
            {
                Log.Debug("[CollectionView] ReadPathValue returning null - current is null at segment {Index}", i);
                return null;
            }

            var property = current.GetType().GetProperty(
                segments[i],
                BindingFlags.Instance | BindingFlags.Public | BindingFlags.IgnoreCase);

            if (property == null)
            {
                Log.Warning("[CollectionView] ReadPathValue returning null - property not found: {Property} on type {Type}",
                    segments[i], current.GetType().Name);
                return null;
            }

            current = property.GetValue(current);
            Log.Debug("[CollectionView] ReadPathValue segment {Index}={Segment}, current={Current}", i, segments[i], current);
        }

        Log.Debug("[CollectionView] ReadPathValue returning {Result}", current);
        return current;
    }

    private ReadOnlyCollection<CollectionViewGroup> BuildGroupsProjection(IReadOnlyList<object?> items)
    {
        Log.Debug("[CollectionView] BuildGroupsProjection entry, itemCount={ItemCount}, groupDescriptionCount={GroupCount}",
            items.Count, GroupDescriptions.Count);

        if (GroupDescriptions.Count == 0)
        {
            Log.Debug("[CollectionView] BuildGroupsProjection returning EmptyGroups");
            return EmptyGroups;
        }

        var result = new ReadOnlyCollection<CollectionViewGroup>(BuildGroupsRecursive(items, depth: 0));
        Log.Information("[CollectionView] BuildGroupsProjection returning {Count} groups", result.Count);
        return result;
    }

    private List<CollectionViewGroup> BuildGroupsRecursive(IReadOnlyList<object?> items, int depth)
    {
        Log.Debug("[CollectionView] BuildGroupsRecursive entry, itemsCount={ItemsCount}, depth={Depth}, totalGroupDescriptions={TotalGroups}",
            items.Count, depth, GroupDescriptions.Count);

        if (depth >= GroupDescriptions.Count)
        {
            Log.Debug("[CollectionView] BuildGroupsRecursive returning empty - depth >= GroupDescriptions.Count");
            return [];
        }

        var groupDescription = GroupDescriptions[depth];
        var pgd = groupDescription as PropertyGroupDescription;
        Log.Debug("[CollectionView] BuildGroupsRecursive using group description at depth {Depth}, propertyName={PropertyName}",
            depth, pgd?.PropertyName);

        var buckets = new List<GroupBucket>();
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var key = groupDescription.GroupNameFromItem(item);
            var bucket = FindBucket(buckets, key);

            if (bucket == null)
            {
                bucket = new GroupBucket(key);
                buckets.Add(bucket);
                Log.Debug("[CollectionView] BuildGroupsRecursive created new bucket for key={Key}", key);
            }

            bucket.Items.Add(item);
        }

        Log.Debug("[CollectionView] BuildGroupsRecursive created {BucketCount} buckets", buckets.Count);

        var result = new List<CollectionViewGroup>(buckets.Count);
        for (var i = 0; i < buckets.Count; i++)
        {
            var bucket = buckets[i];
            var subgroups = depth < GroupDescriptions.Count - 1
                ? BuildGroupsRecursive(bucket.Items, depth + 1)
                : [];

            result.Add(new CollectionViewGroup(bucket.Key, bucket.Items, subgroups));
        }

        Log.Debug("[CollectionView] BuildGroupsRecursive returning {Count} groups at depth {Depth}", result.Count, depth);
        return result;
    }

    private static GroupBucket? FindBucket(IReadOnlyList<GroupBucket> buckets, object? key)
    {
        Log.Debug("[CollectionView] FindBucket entry, bucketCount={BucketCount}, key={Key}", buckets.Count, key);

        for (var i = 0; i < buckets.Count; i++)
        {
            if (Equals(buckets[i].Key, key))
            {
                Log.Debug("[CollectionView] FindBucket found bucket at index {Index}", i);
                return buckets[i];
            }
        }

        Log.Debug("[CollectionView] FindBucket returning null - no matching bucket");
        return null;
    }

    private void RepairCurrent(object? previousCurrentItem)
    {
        Log.Debug("[CollectionView] RepairCurrent entry, previousCurrentItem={PreviousCurrentItem}, viewItemsCount={ViewItemsCount}, currentPosition={CurrentPosition}",
            previousCurrentItem, _viewItems.Count, _currentPosition);

        if (_viewItems.Count == 0)
        {
            _currentPosition = -1;
            _currentItem = null;
            Log.Information("[CollectionView] RepairCurrent set position=-1 and currentItem=null (empty view)");
            return;
        }

        if (previousCurrentItem != null)
        {
            var preservedIndex = _viewItems.IndexOf(previousCurrentItem);
            Log.Debug("[CollectionView] RepairCurrent preservedIndex={PreservedIndex} for previousCurrentItem", preservedIndex);

            if (preservedIndex >= 0)
            {
                _currentPosition = preservedIndex;
                _currentItem = previousCurrentItem;
                Log.Information("[CollectionView] RepairCurrent restored current to preservedIndex={PreservedIndex}", preservedIndex);
                return;
            }
        }

        if (_currentPosition < 0 || _currentPosition >= _viewItems.Count)
        {
            _currentPosition = 0;
            Log.Debug("[CollectionView] RepairCurrent clamped position to 0");
        }

        _currentItem = _viewItems[_currentPosition];
        Log.Information("[CollectionView] RepairCurrent final state: position={Position}, currentItem={CurrentItem}",
            _currentPosition, _currentItem);
    }

    private void RaiseRefreshNotifications(
        object? previousCurrentItem,
        int previousCurrentPosition,
        bool groupsChanged)
    {
        Log.Debug("[CollectionView] RaiseRefreshNotifications entry, previousPosition={PreviousPosition}, groupsChanged={GroupsChanged}",
            previousCurrentPosition, groupsChanged);

        Log.Debug("[CollectionView] RaiseRefreshNotifications invoking CollectionChanged with Reset");
        CollectionChanged?.Invoke(this, new NotifyCollectionChangedEventArgs(NotifyCollectionChangedAction.Reset));

        if (groupsChanged)
        {
            Log.Information("[CollectionView] RaiseRefreshNotifications raising Groups PropertyChanged");
            OnPropertyChanged(nameof(Groups));
        }

        Log.Debug("[CollectionView] RaiseRefreshNotifications raising position/item PropertyChanged events");
        OnPropertyChanged(nameof(CurrentPosition));
        OnPropertyChanged(nameof(CurrentItem));
        OnPropertyChanged(nameof(IsCurrentBeforeFirst));
        OnPropertyChanged(nameof(IsCurrentAfterLast));

        RaiseCurrentChangedIfNeeded(previousCurrentItem, previousCurrentPosition);
    }

    private void RaiseCurrentChangedIfNeeded(object? previousCurrentItem, int previousCurrentPosition)
    {
        Log.Debug("[CollectionView] RaiseCurrentChangedIfNeeded entry, previousItem={PreviousItem}, previousPosition={PreviousPosition}, currentItem={CurrentItem}, currentPosition={CurrentPosition}",
            previousCurrentItem, previousCurrentPosition, _currentItem, _currentPosition);

        if (Equals(previousCurrentItem, _currentItem) && previousCurrentPosition == _currentPosition)
        {
            Log.Debug("[CollectionView] RaiseCurrentChangedIfNeeded skipping - no change");
            return;
        }

        Log.Information("[CollectionView] RaiseCurrentChangedIfNeeded raising CurrentChanged event");
        CurrentChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RaiseCurrencyNotificationsIfNeeded(
        object? previousCurrentItem,
        int previousCurrentPosition,
        bool previousBeforeFirst,
        bool previousAfterLast)
    {
        Log.Debug("[CollectionView] RaiseCurrencyNotificationsIfNeeded entry, previousPosition={PreviousPosition}, currentPosition={CurrentPosition}",
            previousCurrentPosition, _currentPosition);

        var notificationsRaised = new List<string>();

        if (previousCurrentPosition != _currentPosition)
        {
            Log.Debug("[CollectionView] RaiseCurrencyNotificationsIfNeeded raising CurrentPosition PropertyChanged");
            OnPropertyChanged(nameof(CurrentPosition));
            notificationsRaised.Add(nameof(CurrentPosition));
        }

        if (!Equals(previousCurrentItem, _currentItem))
        {
            Log.Debug("[CollectionView] RaiseCurrencyNotificationsIfNeeded raising CurrentItem PropertyChanged");
            OnPropertyChanged(nameof(CurrentItem));
            notificationsRaised.Add(nameof(CurrentItem));
        }

        if (previousBeforeFirst != IsCurrentBeforeFirst)
        {
            Log.Debug("[CollectionView] RaiseCurrencyNotificationsIfNeeded raising IsCurrentBeforeFirst PropertyChanged");
            OnPropertyChanged(nameof(IsCurrentBeforeFirst));
            notificationsRaised.Add(nameof(IsCurrentBeforeFirst));
        }

        if (previousAfterLast != IsCurrentAfterLast)
        {
            Log.Debug("[CollectionView] RaiseCurrencyNotificationsIfNeeded raising IsCurrentAfterLast PropertyChanged");
            OnPropertyChanged(nameof(IsCurrentAfterLast));
            notificationsRaised.Add(nameof(IsCurrentAfterLast));
        }

        Log.Information("[CollectionView] RaiseCurrencyNotificationsIfNeeded raised {Count} notifications: {Notifications}",
            notificationsRaised.Count, string.Join(", ", notificationsRaised));

        RaiseCurrentChangedIfNeeded(previousCurrentItem, previousCurrentPosition);
    }

    private void OnSortDescriptionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[CollectionView] OnSortDescriptionsChanged entry, action={Action}", e?.Action);

        _ = sender;
        _ = e;

        Log.Information("[CollectionView] OnSortDescriptionsChanged calling Refresh");
        Refresh();
    }

    private void OnGroupDescriptionsChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[CollectionView] OnGroupDescriptionsChanged entry, action={Action}", e?.Action);

        _ = sender;
        _ = e;

        Log.Information("[CollectionView] OnGroupDescriptionsChanged calling Refresh");
        Refresh();
    }

    private void AttachSourceCollection(IEnumerable source)
    {
        Log.Debug("[CollectionView] AttachSourceCollection entry, sourceType={SourceType}", source.GetType().Name);

        _sourceNotifier = source as INotifyCollectionChanged;
        if (_sourceNotifier != null)
        {
            Log.Debug("[CollectionView] AttachSourceCollection subscribing to CollectionChanged");
            _sourceNotifier.CollectionChanged += OnSourceCollectionChanged;
        }
        else
        {
            Log.Debug("[CollectionView] AttachSourceCollection source does not implement INotifyCollectionChanged");
        }
    }

    private void OnPropertyChanged(string propertyName)
    {
        Log.Debug("[CollectionView] OnPropertyChanged entry, propertyName={PropertyName}", propertyName);
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
    }

    private void EndDeferredRefresh()
    {
        Log.Debug("[CollectionView] EndDeferredRefresh entry, deferRefreshCount={DeferRefreshCount}, refreshDeferred={RefreshDeferred}",
            _deferRefreshCount, _refreshDeferred);

        if (_deferRefreshCount <= 0)
        {
            Log.Warning("[CollectionView] EndDeferredRefresh early exit - deferCount <= 0");
            return;
        }

        _deferRefreshCount--;
        Log.Debug("[CollectionView] EndDeferredRefresh decremented deferCount to {DeferCount}", _deferRefreshCount);

        if (_deferRefreshCount != 0 || !_refreshDeferred)
        {
            Log.Debug("[CollectionView] EndDeferredRefresh skipping - deferCount={DeferCount}, refreshDeferred={RefreshDeferred}",
                _deferRefreshCount, _refreshDeferred);
            return;
        }

        _refreshDeferred = false;
        Log.Information("[CollectionView] EndDeferredRefresh calling RefreshCore");
        RefreshCore();
    }

    private sealed class GroupBucket
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<GroupBucket>();

        public GroupBucket(object? key)
        {
            Log.Debug("[CollectionView.GroupBucket] Constructor entry, key={Key}", key);
            Key = key;
            Log.Debug("[CollectionView.GroupBucket] Constructor completed");
        }

        public object? Key { get; }

        public List<object?> Items { get; } = [];
    }

    private sealed class RefreshDeferral : IDisposable
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<RefreshDeferral>();

        private CollectionView? _owner;

        public RefreshDeferral(CollectionView owner)
        {
            Log.Debug("[CollectionView.RefreshDeferral] Constructor entry");

            _owner = owner;
            Log.Debug("[CollectionView.RefreshDeferral] Constructor completed, owner={OwnerNotNull}", _owner != null);
        }

        public void Dispose()
        {
            Log.Debug("[CollectionView.RefreshDeferral] Dispose entry");

            var owner = _owner;
            if (owner == null)
            {
                Log.Debug("[CollectionView.RefreshDeferral] Dispose early exit - owner is null");
                return;
            }

            _owner = null;
            Log.Debug("[CollectionView.RefreshDeferral] Dispose calling owner.EndDeferredRefresh");
            owner.EndDeferredRefresh();

            Log.Information("[CollectionView.RefreshDeferral] Dispose completed");
        }
    }
}
