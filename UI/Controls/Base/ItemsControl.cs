using System;
using System.Collections;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using InkkSlinger.Logging;
using Microsoft.Xna.Framework;

namespace InkkSlinger;

public class ItemsControl : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ItemsControl>();

    public static readonly DependencyProperty DisplayMemberPathProperty =
        DependencyProperty.Register(
            nameof(DisplayMemberPath),
            typeof(string),
            typeof(ItemsControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemStringFormatProperty =
        DependencyProperty.Register(
            nameof(ItemStringFormat),
            typeof(string),
            typeof(ItemsControl),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemsPanelProperty =
        DependencyProperty.Register(
            nameof(ItemsPanel),
            typeof(ItemsPanelTemplate),
            typeof(ItemsControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemTemplateProperty =
        DependencyProperty.Register(
            nameof(ItemTemplate),
            typeof(DataTemplate),
            typeof(ItemsControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemTemplateSelectorProperty =
        DependencyProperty.Register(
            nameof(ItemTemplateSelector),
            typeof(DataTemplateSelector),
            typeof(ItemsControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemContainerStyleProperty =
        DependencyProperty.Register(
            nameof(ItemContainerStyle),
            typeof(Style),
            typeof(ItemsControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemContainerStyleSelectorProperty =
        DependencyProperty.Register(
            nameof(ItemContainerStyleSelector),
            typeof(StyleSelector),
            typeof(ItemsControl),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemsSourceProperty =
        DependencyProperty.Register(
            nameof(ItemsSource),
            typeof(object),
            typeof(ItemsControl),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is ItemsControl itemsControl)
                    {
                        Log.Debug("[ItemsControl] ItemsSource changed, oldValue={OldValue}, newValue={NewValue}", args.OldValue, args.NewValue);
                        itemsControl.OnItemsSourceChanged(args.OldValue, args.NewValue);
                    }
                }));

    private readonly ItemCollection _items;
    private readonly List<GeneratedItemContainer> _generatedChildren = [];
    private readonly List<UIElement> _itemContainers = [];
    private readonly List<UIElement> _groupContainers = [];
    private readonly ObservableCollection<GroupStyle> _groupStyle = [];
    private readonly Dictionary<Type, DataTemplate?> _implicitTemplateCache = new();
    private readonly Dictionary<UIElement, Style?> _appliedItemContainerStyles = new();
    private UIElement? _activeItemsHost;
    private ICollectionView? _itemsSourceView;
    private CollectionViewSource? _itemsSourceReference;
    private bool _suspendRegeneration;
    private bool _isApplyingGroupProjection;
    private bool _skipNextGroupsRegeneration;

    public ItemsControl()
    {
        Log.Debug("[ItemsControl] ItemsControl constructing");
        _items = new ItemCollection(this);
        _items.CollectionChanged += OnItemsCollectionChanged;
        _groupStyle.CollectionChanged += OnGroupStyleChanged;
        Log.Debug("[ItemsControl] ItemsControl constructed with Items count={InitialCount}", _items.Count);
    }

    public ObservableCollection<object> Items => _items;

    public object? ItemsSource
    {
        get
        {
            var value = GetValue<object>(ItemsSourceProperty);
            Log.Debug("[ItemsControl] ItemsSource get returned {Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[ItemsControl] ItemsSource set to {Value}", value);
            SetValue(ItemsSourceProperty, value);
        }
    }

    public string DisplayMemberPath
    {
        get => GetValue<string>(DisplayMemberPathProperty);
        set
        {
            Log.Debug("[ItemsControl] DisplayMemberPath set to {Value}", value);
            SetValue(DisplayMemberPathProperty, value);
        }
    }

    public string ItemStringFormat
    {
        get => GetValue<string>(ItemStringFormatProperty);
        set
        {
            Log.Debug("[ItemsControl] ItemStringFormat set to {Value}", value);
            SetValue(ItemStringFormatProperty, value);
        }
    }

    public ItemsPanelTemplate? ItemsPanel
    {
        get => GetValue<ItemsPanelTemplate>(ItemsPanelProperty);
        set
        {
            Log.Debug("[ItemsControl] ItemsPanel set");
            SetValue(ItemsPanelProperty, value);
        }
    }

    public DataTemplate? ItemTemplate
    {
        get => GetValue<DataTemplate>(ItemTemplateProperty);
        set
        {
            Log.Debug("[ItemsControl] ItemTemplate set");
            SetValue(ItemTemplateProperty, value);
        }
    }

    public DataTemplateSelector? ItemTemplateSelector
    {
        get => GetValue<DataTemplateSelector>(ItemTemplateSelectorProperty);
        set
        {
            Log.Debug("[ItemsControl] ItemTemplateSelector set");
            SetValue(ItemTemplateSelectorProperty, value);
        }
    }

    public Style? ItemContainerStyle
    {
        get => GetValue<Style>(ItemContainerStyleProperty);
        set
        {
            Log.Debug("[ItemsControl] ItemContainerStyle set");
            SetValue(ItemContainerStyleProperty, value);
        }
    }

    public StyleSelector? ItemContainerStyleSelector
    {
        get => GetValue<StyleSelector>(ItemContainerStyleSelectorProperty);
        set
        {
            Log.Debug("[ItemsControl] ItemContainerStyleSelector set");
            SetValue(ItemContainerStyleSelectorProperty, value);
        }
    }

    public ObservableCollection<GroupStyle> GroupStyle => _groupStyle;

    protected ICollectionView? ItemsSourceView => _itemsSourceView;

    protected virtual bool IncludeGeneratedChildrenInVisualTree => _activeItemsHost == null;

    protected virtual bool SupportsGroupedVisualProjection => this is not DataGrid;

    protected virtual bool CanReconcileProjectedContainersOnReset => true;

    protected IReadOnlyList<UIElement> ItemContainers => _itemContainers;

    internal IReadOnlyList<UIElement> GetItemContainersForPresenter()
    {
        Log.Debug("[ItemsControl] GetItemContainersForPresenter called, IsGroupedVisualProjectionActive={IsActive}", IsGroupedVisualProjectionActive);
        if (IsGroupedVisualProjectionActive)
        {
            Log.Debug("[ItemsControl] GetItemContainersForPresenter returning _groupContainers with count={Count}", _groupContainers.Count);
            return _groupContainers;
        }

        Log.Debug("[ItemsControl] GetItemContainersForPresenter returning ItemContainers with count={Count}", _itemContainers.Count);
        return ItemContainers;
    }

    public void AddItems(IEnumerable<object> items)
    {
        Log.Debug("[ItemsControl] AddItems called with enumerable");
        _suspendRegeneration = true;
        try
        {
            var count = 0;
            foreach (var item in items)
            {
                _items.Add(item);
                count++;
            }
            Log.Debug("[ItemsControl] AddItems added {Count} items, suspending regeneration", count);
        }
        finally
        {
            _suspendRegeneration = false;
            Log.Debug("[ItemsControl] AddItems regeneration suspension lifted");
        }

        RegenerateChildren();
    }

    internal void AttachItemsHost(UIElement host)
    {
        Log.Debug("[ItemsControl] AttachItemsHost called with host={HostType}", host.GetType().Name);
        if (ReferenceEquals(_activeItemsHost, host))
        {
            Log.Debug("[ItemsControl] AttachItemsHost early return - host already attached");
            return;
        }

        _activeItemsHost = host;
        Log.Debug("[ItemsControl] AttachItemsHost set _activeItemsHost");
        ReparentRealizedChildren(host);
        InvalidateMeasure();
        Log.Information("[ItemsControl] AttachItemsHost completed");
    }

    internal void DetachItemsHost(UIElement host)
    {
        Log.Debug("[ItemsControl] DetachItemsHost called with host={HostType}", host.GetType().Name);
        if (!ReferenceEquals(_activeItemsHost, host))
        {
            Log.Debug("[ItemsControl] DetachItemsHost early return - host not attached");
            return;
        }

        _activeItemsHost = null;
        Log.Debug("[ItemsControl] DetachItemsHost cleared _activeItemsHost");
        ReparentRealizedChildren(this);
        InvalidateMeasure();
        Log.Information("[ItemsControl] DetachItemsHost completed");
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[ItemsControl] GetVisualChildren called");
        foreach (var element in base.GetVisualChildren())
        {
            yield return element;
        }

        if (!IncludeGeneratedChildrenInVisualTree)
        {
            Log.Debug("[ItemsControl] GetVisualChildren early return - not including generated children");
            yield break;
        }

        var source = IsGroupedVisualProjectionActive ? _groupContainers : _itemContainers;
        Log.Debug("[ItemsControl] GetVisualChildren returning {Count} generated children", source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            yield return source[i];
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        Log.Debug("[ItemsControl] GetVisualChildCountForTraversal called");
        var count = base.GetVisualChildCountForTraversal();
        Log.Debug("[ItemsControl] GetVisualChildCountForTraversal base count={BaseCount}", count);
        if (!IncludeGeneratedChildrenInVisualTree)
        {
            Log.Debug("[ItemsControl] GetVisualChildCountForTraversal returning base count only={Count}", count);
            return count;
        }

        var itemCount = GetItemContainersForPresenter().Count;
        var total = count + itemCount;
        Log.Debug("[ItemsControl] GetVisualChildCountForTraversal returning total={Total} (base={BaseCount} + items={ItemCount})", total, count, itemCount);
        return total;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[ItemsControl] GetVisualChildAtForTraversal called with index={Index}", index);
        var baseCount = base.GetVisualChildCountForTraversal();
        if (index < baseCount)
        {
            Log.Debug("[ItemsControl] GetVisualChildAtForTraversal returning base child at index={Index}", index);
            return base.GetVisualChildAtForTraversal(index);
        }

        if (!IncludeGeneratedChildrenInVisualTree)
        {
            Log.Warning("[ItemsControl] GetVisualChildAtForTraversal throwing ArgumentOutOfRangeException - generated children excluded");
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var source = GetItemContainersForPresenter();
        var projectedIndex = index - baseCount;
        Log.Debug("[ItemsControl] GetVisualChildAtForTraversal projectedIndex={ProjectedIndex}, source.Count={SourceCount}", projectedIndex, source.Count);
        if ((uint)projectedIndex < (uint)source.Count)
        {
            Log.Debug("[ItemsControl] GetVisualChildAtForTraversal returning child at projectedIndex={ProjectedIndex}", projectedIndex);
            return source[projectedIndex];
        }

        Log.Warning("[ItemsControl] GetVisualChildAtForTraversal throwing ArgumentOutOfRangeException - index out of range");
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[ItemsControl] GetLogicalChildren called");
        foreach (var element in base.GetLogicalChildren())
        {
            yield return element;
        }

        if (!IncludeGeneratedChildrenInVisualTree)
        {
            Log.Debug("[ItemsControl] GetLogicalChildren early return - not including generated children");
            yield break;
        }

        var source = IsGroupedVisualProjectionActive ? _groupContainers : _itemContainers;
        Log.Debug("[ItemsControl] GetLogicalChildren returning {Count} generated children", source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            yield return source[i];
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ItemsControl] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[ItemsControl] MeasureOverride base desired={Desired}", desired);
        if (!IncludeGeneratedChildrenInVisualTree)
        {
            Log.Debug("[ItemsControl] MeasureOverride early return - not including generated children");
            return desired;
        }

        var source = IsGroupedVisualProjectionActive ? _groupContainers : _itemContainers;
        for (var i = 0; i < source.Count; i++)
        {
            if (source[i] is not FrameworkElement element)
            {
                Log.Debug("[ItemsControl] MeasureOverride skipping non-FrameworkElement at index={Index}", i);
                continue;
            }

            element.Measure(availableSize);
            desired.X = MathF.Max(desired.X, element.DesiredSize.X);
            desired.Y += element.DesiredSize.Y;
            Log.Debug("[ItemsControl] MeasureOverride measured element index={Index}, element.DesiredSize={ElementDesired}", i, element.DesiredSize);
        }

        Log.Information("[ItemsControl] MeasureOverride completed with desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ItemsControl] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        base.ArrangeOverride(finalSize);
        if (!IncludeGeneratedChildrenInVisualTree)
        {
            Log.Debug("[ItemsControl] ArrangeOverride early return - not including generated children");
            return finalSize;
        }

        var source = IsGroupedVisualProjectionActive ? _groupContainers : _itemContainers;
        var y = LayoutSlot.Y;
        for (var i = 0; i < source.Count; i++)
        {
            if (source[i] is not FrameworkElement element)
            {
                Log.Debug("[ItemsControl] ArrangeOverride skipping non-FrameworkElement at index={Index}", i);
                continue;
            }

            var height = element.DesiredSize.Y;
            element.Arrange(new LayoutRect(LayoutSlot.X, y, finalSize.X, height));
            y += height;
            Log.Debug("[ItemsControl] ArrangeOverride arranged element index={Index}, height={Height}, y={Y}", i, height, y);
        }

        Log.Information("[ItemsControl] ArrangeOverride completed");
        return finalSize;
    }

    protected virtual bool IsItemItsOwnContainerOverride(object item)
    {
        var result = item is UIElement;
        Log.Debug("[ItemsControl] IsItemItsOwnContainerOverride item={ItemType}, returning {Result}", item?.GetType().Name, result);
        return result;
    }

    protected virtual UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[ItemsControl] CreateContainerForItemOverride called with item={ItemType}", item?.GetType().Name);
        var label = new Label
        {
            Content = ResolveDisplayTextForItem(item)
        };
        Log.Debug("[ItemsControl] CreateContainerForItemOverride created Label with content={Content}", label.Content);
        return label;
    }

    protected virtual UIElement? BuildContainerForTemplatedItemOverride(object? item, DataTemplate selectedTemplate)
    {
        Log.Debug("[ItemsControl] BuildContainerForTemplatedItemOverride called with item={Item}, template={Template}", item?.GetType().Name, selectedTemplate != null);
        _ = item;
        _ = selectedTemplate;
        Log.Debug("[ItemsControl] BuildContainerForTemplatedItemOverride returning null");
        return null;
    }

    protected virtual void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[ItemsControl] PrepareContainerForItemOverride called element={ElementType}, item={ItemType}, index={Index}", element.GetType().Name, item?.GetType().Name, index);
        ApplyItemContainerStyle(element, item, index);
    }

    protected virtual void ClearContainerForItemOverride(UIElement element, object item)
    {
        Log.Debug("[ItemsControl] ClearContainerForItemOverride called element={ElementType}, item={ItemType}", element.GetType().Name, item?.GetType().Name);
        RemoveItemContainerStyleTracking(element);
    }

    protected virtual void OnItemsChanged()
    {
        Log.Debug("[ItemsControl] OnItemsChanged called");
    }

    protected virtual void OnItemsResetReconciled()
    {
        Log.Debug("[ItemsControl] OnItemsResetReconciled called");
        OnItemsChanged();
    }

    protected virtual bool ShouldInvalidateMeasureOnItemsResetReconciled => true;

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[ItemsControl] OnDependencyPropertyChanged called for property={Property}", args.Property.Name);
        base.OnDependencyPropertyChanged(args);
        if (args.Property == ItemTemplateProperty || args.Property == ItemTemplateSelectorProperty)
        {
            Log.Debug("[ItemsControl] OnDependencyPropertyChanged clearing implicit template cache for {Property}", args.Property.Name);
            _implicitTemplateCache.Clear();
            RegenerateChildren();
            return;
        }

        if (args.Property == ItemContainerStyleProperty ||
            args.Property == ItemContainerStyleSelectorProperty ||
            args.Property == DisplayMemberPathProperty ||
            args.Property == ItemStringFormatProperty)
        {
            Log.Debug("[ItemsControl] OnDependencyPropertyChanged regenerating children for {Property}", args.Property.Name);
            RegenerateChildren();
        }
    }

    protected int IndexFromContainer(UIElement element)
    {
        Log.Debug("[ItemsControl] IndexFromContainer called with element={ElementType}", element.GetType().Name);
        for (var i = 0; i < _generatedChildren.Count; i++)
        {
            if (ReferenceEquals(_generatedChildren[i].Container, element))
            {
                Log.Debug("[ItemsControl] IndexFromContainer found index={Index}", i);
                return i;
            }
        }

        Log.Debug("[ItemsControl] IndexFromContainer returning -1 (not found)");
        return -1;
    }

    protected object? ItemFromContainer(UIElement element)
    {
        Log.Debug("[ItemsControl] ItemFromContainer called with element={ElementType}", element.GetType().Name);
        for (var i = 0; i < _generatedChildren.Count; i++)
        {
            if (ReferenceEquals(_generatedChildren[i].Container, element))
            {
                Log.Debug("[ItemsControl] ItemFromContainer found item={Item}", _generatedChildren[i].Item);
                return _generatedChildren[i].Item;
            }
        }

        Log.Debug("[ItemsControl] ItemFromContainer returning null (not found)");
        return null;
    }

    internal bool IsItemsSourceBound()
    {
        var result = ItemsSource != null;
        Log.Debug("[ItemsControl] IsItemsSourceBound returning {Result}", result);
        return result;
    }

    internal bool TryGetGeneratedItemInfo(UIElement container, out object? item, out int index)
    {
        Log.Debug("[ItemsControl] TryGetGeneratedItemInfo called with container={ContainerType}", container.GetType().Name);
        for (var i = 0; i < _generatedChildren.Count; i++)
        {
            if (!ReferenceEquals(_generatedChildren[i].Container, container))
            {
                continue;
            }

            item = _generatedChildren[i].Item;
            index = i;
            Log.Debug("[ItemsControl] TryGetGeneratedItemInfo found item={Item}, index={Index}", item, index);
            return true;
        }

        item = null;
        index = -1;
        Log.Debug("[ItemsControl] TryGetGeneratedItemInfo returning false");
        return false;
    }

    internal bool TryGetGeneratedItemByIndex(int index, out object? item)
    {
        Log.Debug("[ItemsControl] TryGetGeneratedItemByIndex called with index={Index}, _generatedChildren.Count={Count}", index, _generatedChildren.Count);
        if (index < 0 || index >= _generatedChildren.Count)
        {
            item = null;
            Log.Debug("[ItemsControl] TryGetGeneratedItemByIndex early return false - index out of range");
            return false;
        }

        item = _generatedChildren[index].Item;
        Log.Debug("[ItemsControl] TryGetGeneratedItemByIndex returning item={Item}", item);
        return true;
    }

    private bool IsGroupedVisualProjectionActive =>
        SupportsGroupedVisualProjection &&
        _itemsSourceView != null &&
        _itemsSourceView.Groups.Count > 0 &&
        _groupStyle.Count > 0 &&
        _groupContainers.Count > 0;

    private void RegenerateChildren()
    {
        Log.Debug("[ItemsControl] RegenerateChildren called, _suspendRegeneration={SuspendRegeneration}", _suspendRegeneration);
        if (_suspendRegeneration)
        {
            Log.Debug("[ItemsControl] RegenerateChildren early return - regeneration suspended");
            return;
        }

        Log.Debug("[ItemsControl] RegenerateChildren detaching {GroupCount} group containers", _groupContainers.Count);
        for (var i = 0; i < _groupContainers.Count; i++)
        {
            DetachFromCurrentParent(_groupContainers[i]);
        }

        Log.Debug("[ItemsControl] RegenerateChildren clearing {GeneratedCount} generated children", _generatedChildren.Count);
        for (var i = 0; i < _generatedChildren.Count; i++)
        {
            var entry = _generatedChildren[i];
            ClearContainerForItemOverride(entry.Container, entry.Item);
            DetachFromCurrentParent(entry.Container);
        }

        _groupContainers.Clear();
        _generatedChildren.Clear();
        _itemContainers.Clear();
        _appliedItemContainerStyles.Clear();
        Log.Debug("[ItemsControl] RegenerateChildren cleared all collections");

        var sourceItems = GetProjectedItems();
        Log.Debug("[ItemsControl] RegenerateChildren processing {SourceCount} source items", sourceItems.Count);
        for (var i = 0; i < sourceItems.Count; i++)
        {
            var item = sourceItems[i];
            var element = BuildContainerForItem(item);
            if (element == null)
            {
                Log.Debug("[ItemsControl] RegenerateChildren skipping null element at index={Index}", i);
                continue;
            }

            PrepareContainerForItemOverride(element, item!, i);
            _generatedChildren.Add(new GeneratedItemContainer(item!, element));
            _itemContainers.Add(element);
            Log.Debug("[ItemsControl] RegenerateChildren added element for item index={Index}", i);
        }

        if (ShouldBuildGroupedProjection())
        {
            Log.Debug("[ItemsControl] RegenerateChildren building grouped projection");
            BuildGroupedContainers();
        }
        else
        {
            var host = _activeItemsHost ?? this;
            Log.Debug("[ItemsControl] RegenerateChildren attaching {ItemCount} item containers to host={HostType}", _itemContainers.Count, host.GetType().Name);
            for (var i = 0; i < _itemContainers.Count; i++)
            {
                AttachToHost(host, _itemContainers[i], i);
            }
        }

        OnItemsChanged();
        (_activeItemsHost as FrameworkElement)?.InvalidateMeasure();
        InvalidateMeasure();
        Log.Information("[ItemsControl] RegenerateChildren completed with {GeneratedCount} generated children", _generatedChildren.Count);
    }

    private void BuildGroupedContainers()
    {
        Log.Debug("[ItemsControl] BuildGroupedContainers called, _itemsSourceView={HasView}, Groups.Count={GroupCount}", _itemsSourceView != null, _itemsSourceView?.Groups.Count);
        if (_itemsSourceView == null || _itemsSourceView.Groups.Count == 0)
        {
            Log.Debug("[ItemsControl] BuildGroupedContainers early return - no groups");
            return;
        }

        var host = _activeItemsHost ?? this;
        Log.Debug("[ItemsControl] BuildGroupedContainers building {GroupCount} group containers", _itemsSourceView.Groups.Count);
        for (var i = 0; i < _itemsSourceView.Groups.Count; i++)
        {
            var container = BuildGroupContainer(_itemsSourceView.Groups[i], depth: 0);
            _groupContainers.Add(container);
            AttachToHost(host, container, i);
            Log.Debug("[ItemsControl] BuildGroupedContainers added group container at index={Index}", i);
        }
    }

    private GroupItem BuildGroupContainer(CollectionViewGroup group, int depth)
    {
        Log.Debug("[ItemsControl] BuildGroupContainer called with group={GroupName}, depth={Depth}", group.Name, depth);
        var style = _groupStyle.Count > 0 ? _groupStyle[Math.Min(depth, _groupStyle.Count - 1)] : _groupStyle[0];
        var headerText = style.HeaderStringFormat != null
            ? string.Format(style.HeaderStringFormat, group.Name, group.ItemCount)
            : $"{group.Name} ({group.ItemCount})";
        Log.Debug("[ItemsControl] BuildGroupContainer headerText={HeaderText}", headerText);
        var groupItem = new GroupItem
        {
            Header = headerText,
            HeaderTemplate = style.HeaderTemplate
        };

        _isApplyingGroupProjection = true;
        Log.Debug("[ItemsControl] BuildGroupContainer _isApplyingGroupProjection set to true");
        try
        {
            if (group.Subgroups.Count > 0)
            {
                Log.Debug("[ItemsControl] BuildGroupContainer processing {SubgroupCount} subgroups", group.Subgroups.Count);
                for (var i = 0; i < group.Subgroups.Count; i++)
                {
                    groupItem.Items.Add(BuildGroupContainer(group.Subgroups[i], depth + 1));
                    Log.Debug("[ItemsControl] BuildGroupContainer added subgroup at index={Index}", i);
                }
            }
            else
            {
                Log.Debug("[ItemsControl] BuildGroupContainer processing {ItemCount} items", group.Items.Count);
                for (var i = 0; i < group.Items.Count; i++)
                {
                    var item = group.Items[i];
                    if (item is UIElement uiElement)
                    {
                        groupItem.Items.Add(uiElement);
                        Log.Debug("[ItemsControl] BuildGroupContainer added UIElement at index={Index}", i);
                        continue;
                    }

                    groupItem.Items.Add(item ?? string.Empty);
                    Log.Debug("[ItemsControl] BuildGroupContainer added item at index={Index}", i);
                }
            }
        }
        finally
        {
            _isApplyingGroupProjection = false;
            Log.Debug("[ItemsControl] BuildGroupContainer _isApplyingGroupProjection set to false");
        }

        Log.Debug("[ItemsControl] BuildGroupContainer returning GroupItem");
        return groupItem;
    }

    private void ReparentRealizedChildren(UIElement newParent)
    {
        Log.Debug("[ItemsControl] ReparentRealizedChildren called with newParent={ParentType}, IsGroupedVisualProjectionActive={IsActive}", newParent.GetType().Name, IsGroupedVisualProjectionActive);
        var source = IsGroupedVisualProjectionActive ? _groupContainers : _itemContainers;
        Log.Debug("[ItemsControl] ReparentRealizedChildren processing {Count} source containers", source.Count);
        for (var i = 0; i < source.Count; i++)
        {
            if (ReferenceEquals(source[i].VisualParent, newParent) && ReferenceEquals(source[i].LogicalParent, newParent))
            {
                Log.Debug("[ItemsControl] ReparentRealizedChildren skipping index={Index} - already parented correctly", i);
                continue;
            }

            DetachFromCurrentParent(source[i]);
            AttachToHost(newParent, source[i], i);
            Log.Debug("[ItemsControl] ReparentRealizedChildren reparented index={Index}", i);
        }

        InvalidateMeasure();
    }

    private UIElement? BuildContainerForItem(object? item)
    {
        Log.Debug("[ItemsControl] BuildContainerForItem called with item={ItemType}", item?.GetType().Name);
        if (item != null && IsItemItsOwnContainerOverride(item) && item is UIElement ownContainer)
        {
            Log.Debug("[ItemsControl] BuildContainerForItem returning item as its own container");
            return ownContainer;
        }

        DataTemplate? selectedTemplate;
        if (ItemTemplate != null || ItemTemplateSelector != null || item == null)
        {
            Log.Debug("[ItemsControl] BuildContainerForItem using explicit template or selector, item={Item}", item);
            selectedTemplate = DataTemplateResolver.ResolveTemplateForContent(
                this,
                item,
                ItemTemplate,
                ItemTemplateSelector,
                this);
        }
        else
        {
            var itemType = item.GetType();
            Log.Debug("[ItemsControl] BuildContainerForItem resolving implicit template for type={ItemType}", itemType.Name);
            if (!_implicitTemplateCache.TryGetValue(itemType, out selectedTemplate))
            {
                selectedTemplate = DataTemplateResolver.ResolveImplicitTemplate(this, item);
                _implicitTemplateCache[itemType] = selectedTemplate;
                Log.Debug("[ItemsControl] BuildContainerForItem cached implicit template for type={ItemType}", itemType.Name);
            }
            else
            {
                Log.Debug("[ItemsControl] BuildContainerForItem using cached implicit template for type={ItemType}", itemType.Name);
            }
        }

        if (selectedTemplate != null)
        {
            Log.Debug("[ItemsControl] BuildContainerForItem selectedTemplate is not null");
            var templatedContainer = BuildContainerForTemplatedItemOverride(item, selectedTemplate);
            if (templatedContainer != null)
            {
                Log.Debug("[ItemsControl] BuildContainerForItem returning templated container");
                return templatedContainer;
            }

            var built = selectedTemplate.Build(item, this);
            Log.Debug("[ItemsControl] BuildContainerForItem built container via template");
            return built;
        }

        var created = CreateContainerForItemOverride(item ?? string.Empty);
        Log.Debug("[ItemsControl] BuildContainerForItem created container via CreateContainerForItemOverride");
        return created;
    }

    private void OnItemsCollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] OnItemsCollectionChanged called with action={Action}", e.Action);
        _ = sender;
        if (_suspendRegeneration)
        {
            Log.Debug("[ItemsControl] OnItemsCollectionChanged early return - regeneration suspended");
            return;
        }

        if (_itemsSourceView != null || ShouldBuildGroupedProjection())
        {
            Log.Debug("[ItemsControl] OnItemsCollectionChanged calling RegenerateChildren (has items source view or should build grouped projection)");
            RegenerateChildren();
            return;
        }

        if (!TryApplyIncrementalItemsChange(e))
        {
            Log.Debug("[ItemsControl] OnItemsCollectionChanged TryApplyIncrementalItemsChange returned false, calling RegenerateChildren");
            RegenerateChildren();
            return;
        }

        Log.Debug("[ItemsControl] OnItemsCollectionChanged finalizing incremental change");
        FinalizeItemsIncrementalChange(e);
    }

    private void InsertNewContainers(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] InsertNewContainers called, NewItems.Count={NewItemsCount}, NewStartingIndex={NewStartingIndex}", e.NewItems?.Count, e.NewStartingIndex);
        if (e.NewItems == null || e.NewItems.Count == 0)
        {
            Log.Debug("[ItemsControl] InsertNewContainers early return - no new items");
            return;
        }

        var insertIndex = e.NewStartingIndex < 0 ? _generatedChildren.Count : e.NewStartingIndex;
        insertIndex = Math.Clamp(insertIndex, 0, _generatedChildren.Count);
        Log.Debug("[ItemsControl] InsertNewContainers insertIndex={InsertIndex}", insertIndex);
        var host = _activeItemsHost ?? this;

        for (var i = 0; i < e.NewItems.Count; i++)
        {
            var item = e.NewItems[i];
            var element = BuildContainerForItem(item);
            if (element == null)
            {
                Log.Debug("[ItemsControl] InsertNewContainers skipping null element at new item index={Index}", i);
                continue;
            }

            var index = insertIndex + i;
            PrepareContainerForItemOverride(element, item!, index);
            AttachToHost(host, element, index);
            _generatedChildren.Insert(index, new GeneratedItemContainer(item!, element));
            _itemContainers.Insert(index, element);
            Log.Debug("[ItemsControl] InsertNewContainers inserted element at index={Index}", index);
        }

        RefreshContainerPreparationFrom(insertIndex);
    }

    private void RemoveOldContainers(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] RemoveOldContainers called, OldItems.Count={OldItemsCount}, OldStartingIndex={OldStartingIndex}, _generatedChildren.Count={GeneratedCount}", e.OldItems?.Count, e.OldStartingIndex, _generatedChildren.Count);
        if (e.OldItems == null || e.OldItems.Count == 0 || _generatedChildren.Count == 0)
        {
            Log.Debug("[ItemsControl] RemoveOldContainers early return");
            return;
        }

        var index = e.OldStartingIndex < 0 ? _generatedChildren.Count - 1 : e.OldStartingIndex;
        index = Math.Clamp(index, 0, Math.Max(0, _generatedChildren.Count - 1));
        Log.Debug("[ItemsControl] RemoveOldContainers starting index={Index}", index);

        for (var i = 0; i < e.OldItems.Count; i++)
        {
            if (index < 0 || index >= _generatedChildren.Count)
            {
                Log.Debug("[ItemsControl] RemoveOldContainers breaking - index out of range");
                break;
            }

            var entry = _generatedChildren[index];
            ClearContainerForItemOverride(entry.Container, entry.Item);
            DetachFromCurrentParent(entry.Container);
            _generatedChildren.RemoveAt(index);
            _itemContainers.RemoveAt(index);
            Log.Debug("[ItemsControl] RemoveOldContainers removed at index={Index}", index);
        }

        RefreshContainerPreparationFrom(index);
    }

    private void ReplaceContainers(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] ReplaceContainers called, OldStartingIndex={OldStartingIndex}, NewStartingIndex={NewStartingIndex}", e.OldStartingIndex, e.NewStartingIndex);
        var index = e.OldStartingIndex >= 0 ? e.OldStartingIndex : e.NewStartingIndex;
        if (index < 0)
        {
            Log.Warning("[ItemsControl] ReplaceContainers calling RegenerateChildren - invalid index");
            RegenerateChildren();
            return;
        }

        RemoveOldContainers(e);
        InsertNewContainers(e);
        RefreshContainerPreparationFrom(index);
    }

    private void MoveContainers(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] MoveContainers called, OldStartingIndex={OldStartingIndex}, NewStartingIndex={NewStartingIndex}", e.OldStartingIndex, e.NewStartingIndex);
        if (e.OldItems == null || e.OldItems.Count == 0 || e.OldStartingIndex < 0 || e.NewStartingIndex < 0)
        {
            Log.Debug("[ItemsControl] MoveContainers calling RegenerateChildren - invalid parameters");
            RegenerateChildren();
            return;
        }

        if (e.OldStartingIndex == e.NewStartingIndex)
        {
            Log.Debug("[ItemsControl] MoveContainers early return - same index");
            return;
        }

        var count = e.OldItems.Count;
        var oldIndex = Math.Clamp(e.OldStartingIndex, 0, _generatedChildren.Count - 1);
        var movedCount = Math.Min(count, _generatedChildren.Count - oldIndex);
        Log.Debug("[ItemsControl] MoveContainers oldIndex={OldIndex}, movedCount={MovedCount}", oldIndex, movedCount);
        var movedEntries = _generatedChildren.GetRange(oldIndex, movedCount);
        var movedContainers = _itemContainers.GetRange(oldIndex, movedCount);

        _generatedChildren.RemoveRange(oldIndex, movedEntries.Count);
        _itemContainers.RemoveRange(oldIndex, movedContainers.Count);
        var newIndex = Math.Clamp(e.NewStartingIndex, 0, _generatedChildren.Count);
        Log.Debug("[ItemsControl] MoveContainers newIndex={NewIndex}", newIndex);

        _generatedChildren.InsertRange(newIndex, movedEntries);
        _itemContainers.InsertRange(newIndex, movedContainers);
        (_activeItemsHost as Panel)?.MoveChildRange(oldIndex, movedEntries.Count, e.NewStartingIndex);
        RefreshContainerPreparationFrom(Math.Min(oldIndex, newIndex));
    }

    private void RefreshContainerPreparationFrom(int startIndex)
    {
        Log.Debug("[ItemsControl] RefreshContainerPreparationFrom called with startIndex={StartIndex}, _generatedChildren.Count={Count}", startIndex, _generatedChildren.Count);
        if (_generatedChildren.Count == 0)
        {
            Log.Debug("[ItemsControl] RefreshContainerPreparationFrom early return - no children");
            return;
        }

        var start = Math.Clamp(startIndex, 0, _generatedChildren.Count - 1);
        Log.Debug("[ItemsControl] RefreshContainerPreparationFrom starting from {Start}", start);
        for (var i = start; i < _generatedChildren.Count; i++)
        {
            var entry = _generatedChildren[i];
            PrepareContainerForItemOverride(entry.Container, entry.Item, i);
            Log.Debug("[ItemsControl] RefreshContainerPreparationFrom refreshed index={Index}", i);
        }
    }

    private IReadOnlyList<object?> GetProjectedItems()
    {
        Log.Debug("[ItemsControl] GetProjectedItems called, _itemsSourceView={HasView}", _itemsSourceView != null);
        if (_itemsSourceView == null)
        {
            var ownItems = new List<object?>(_items.Count);
            for (var i = 0; i < _items.Count; i++)
            {
                ownItems.Add(_items[i]);
            }
            Log.Debug("[ItemsControl] GetProjectedItems returning own items count={Count}", ownItems.Count);
            return ownItems;
        }

        var projected = new List<object?>();
        foreach (var item in _itemsSourceView)
        {
            projected.Add(item);
        }
        Log.Debug("[ItemsControl] GetProjectedItems returning projected items count={Count}", projected.Count);
        return projected;
    }

    private bool ShouldBuildGroupedProjection()
    {
        var result = SupportsGroupedVisualProjection &&
               _itemsSourceView != null &&
               _itemsSourceView.Groups.Count > 0 &&
               _groupStyle.Count > 0;
        Log.Debug("[ItemsControl] ShouldBuildGroupedProjection returning {Result}, SupportsGroupedVisualProjection={Supports}, _itemsSourceView={HasView}, Groups.Count={GroupCount}, _groupStyle.Count={GroupStyleCount}",
            result, SupportsGroupedVisualProjection, _itemsSourceView != null, _itemsSourceView?.Groups.Count, _groupStyle.Count);
        return result;
    }

    private void OnItemsSourceChanged(object? oldValue, object? newValue)
    {
        Log.Debug("[ItemsControl] OnItemsSourceChanged called, oldValue={OldValue}, newValue={NewValue}", oldValue, newValue);
        _ = oldValue;
        _implicitTemplateCache.Clear();
        Log.Debug("[ItemsControl] OnItemsSourceChanged cleared implicit template cache");
        DetachItemsSourceReference();
        DetachItemsSourceView();
        _skipNextGroupsRegeneration = false;

        if (newValue is CollectionViewSource collectionViewSource)
        {
            Log.Debug("[ItemsControl] OnItemsSourceChanged newValue is CollectionViewSource");
            _itemsSourceReference = collectionViewSource;
            _itemsSourceReference.PropertyChanged += OnItemsSourceReferencePropertyChanged;
            _itemsSourceView = collectionViewSource.View;
            Log.Debug("[ItemsControl] OnItemsSourceChanged set _itemsSourceReference and _itemsSourceView from CollectionViewSource");
        }
        else
        {
            _itemsSourceView = CollectionViewFactory.GetDefaultView(newValue);
            Log.Debug("[ItemsControl] OnItemsSourceChanged set _itemsSourceView from GetDefaultView");
        }

        AttachItemsSourceView();
        RegenerateChildren();
    }

    private void OnItemsSourceReferencePropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] OnItemsSourceReferencePropertyChanged called, PropertyName={PropertyName}", e.PropertyName);
        _ = sender;
        if (!string.Equals(e.PropertyName, nameof(CollectionViewSource.View), StringComparison.Ordinal))
        {
            Log.Debug("[ItemsControl] OnItemsSourceReferencePropertyChanged early return - not View property");
            return;
        }

        _implicitTemplateCache.Clear();
        Log.Debug("[ItemsControl] OnItemsSourceReferencePropertyChanged cleared implicit template cache");
        DetachItemsSourceView();
        _itemsSourceView = _itemsSourceReference?.View;
        Log.Debug("[ItemsControl] OnItemsSourceReferencePropertyChanged updated _itemsSourceView");
        _skipNextGroupsRegeneration = false;
        RegenerateChildren();
    }

    private void AttachItemsSourceView()
    {
        Log.Debug("[ItemsControl] AttachItemsSourceView called, _itemsSourceView={HasView}", _itemsSourceView != null);
        if (_itemsSourceView == null)
        {
            Log.Debug("[ItemsControl] AttachItemsSourceView early return - no view");
            return;
        }

        _itemsSourceView.CollectionChanged += OnItemsSourceViewChanged;
        _itemsSourceView.PropertyChanged += OnItemsSourceViewPropertyChanged;
        Log.Debug("[ItemsControl] AttachItemsSourceView attached event handlers");
    }

    private void DetachItemsSourceView()
    {
        Log.Debug("[ItemsControl] DetachItemsSourceView called, _itemsSourceView={HasView}", _itemsSourceView != null);
        if (_itemsSourceView == null)
        {
            Log.Debug("[ItemsControl] DetachItemsSourceView early return - no view");
            return;
        }

        _itemsSourceView.CollectionChanged -= OnItemsSourceViewChanged;
        _itemsSourceView.PropertyChanged -= OnItemsSourceViewPropertyChanged;
        _itemsSourceView = null;
        _skipNextGroupsRegeneration = false;
        Log.Debug("[ItemsControl] DetachItemsSourceView detached event handlers and cleared _itemsSourceView");
    }

    private void OnItemsSourceViewChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] OnItemsSourceViewChanged called, Action={Action}", e.Action);
        _ = sender;
        var grouped = ShouldBuildGroupedProjection();
        Log.Debug("[ItemsControl] OnItemsSourceViewChanged grouped={Grouped}", grouped);

        if (!grouped &&
            e.Action != NotifyCollectionChangedAction.Reset)
        {
            var applied = TryApplyIncrementalItemsChange(e);
            Log.Debug("[ItemsControl] OnItemsSourceViewChanged TryApplyIncrementalItemsChange returned {Applied}", applied);

            if (applied)
            {
                _skipNextGroupsRegeneration = true;
                FinalizeItemsIncrementalChange(e);
                Log.Debug("[ItemsControl] OnItemsSourceViewChanged applied incremental change");
                return;
            }
        }

        if (e.Action == NotifyCollectionChangedAction.Reset &&
            CanReconcileProjectedContainersOnReset &&
            !grouped)
        {
            var reconciled = TryReconcileProjectedContainers();
            Log.Debug("[ItemsControl] OnItemsSourceViewChanged TryReconcileProjectedContainers returned {Reconciled}", reconciled);

            if (reconciled)
            {
                _skipNextGroupsRegeneration = true;
                Log.Debug("[ItemsControl] OnItemsSourceViewChanged reconciled, skipping groups regeneration");
                return;
            }
        }

        _skipNextGroupsRegeneration = true;
        RegenerateChildren();
    }

    private bool TryApplyIncrementalItemsChange(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] TryApplyIncrementalItemsChange called, Action={Action}", e.Action);
        switch (e.Action)
        {
            case NotifyCollectionChangedAction.Add:
                InsertNewContainers(e);
                Log.Debug("[ItemsControl] TryApplyIncrementalItemsChange performed Add");
                return true;
            case NotifyCollectionChangedAction.Remove:
                RemoveOldContainers(e);
                Log.Debug("[ItemsControl] TryApplyIncrementalItemsChange performed Remove");
                return true;
            case NotifyCollectionChangedAction.Replace:
                ReplaceContainers(e);
                Log.Debug("[ItemsControl] TryApplyIncrementalItemsChange performed Replace");
                return true;
            case NotifyCollectionChangedAction.Move:
                MoveContainers(e);
                Log.Debug("[ItemsControl] TryApplyIncrementalItemsChange performed Move");
                return true;
            default:
                Log.Debug("[ItemsControl] TryApplyIncrementalItemsChange returning false - unhandled action");
                return false;
        }
    }

    private void FinalizeItemsIncrementalChange(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] FinalizeItemsIncrementalChange called, Action={Action}", e.Action);
        RefreshIncrementalBindingSources(e);
        OnItemsIncrementalChanged(e);
        InvalidateMeasure();
        Log.Debug("[ItemsControl] FinalizeItemsIncrementalChange completed");
    }

    private void RefreshIncrementalBindingSources(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] RefreshIncrementalBindingSources called, _generatedChildren.Count={Count}", _generatedChildren.Count);
        if (_generatedChildren.Count == 0)
        {
            Log.Debug("[ItemsControl] RefreshIncrementalBindingSources early return - no children");
            return;
        }

        var startIndex = e.Action switch
        {
            NotifyCollectionChangedAction.Add => e.NewStartingIndex < 0 ? _generatedChildren.Count - 1 : e.NewStartingIndex,
            NotifyCollectionChangedAction.Remove => e.OldStartingIndex < 0 ? 0 : e.OldStartingIndex,
            NotifyCollectionChangedAction.Replace => Math.Min(
                e.OldStartingIndex < 0 ? 0 : e.OldStartingIndex,
                e.NewStartingIndex < 0 ? 0 : e.NewStartingIndex),
            NotifyCollectionChangedAction.Move => Math.Min(e.OldStartingIndex, e.NewStartingIndex),
            _ => 0
        };

        startIndex = Math.Clamp(startIndex, 0, _generatedChildren.Count - 1);
        Log.Debug("[ItemsControl] RefreshIncrementalBindingSources startIndex={StartIndex}", startIndex);
        for (var i = startIndex; i < _generatedChildren.Count; i++)
        {
            BindingOperations.NotifyTargetTreeChangedRecursive(_generatedChildren[i].Container);
            Log.Debug("[ItemsControl] RefreshIncrementalBindingSources notified index={Index}", i);
        }
    }

    protected virtual void OnItemsIncrementalChanged(NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] OnItemsIncrementalChanged called, Action={Action}", e.Action);
        _ = e;
        OnItemsChanged();
    }

    private void OnItemsSourceViewPropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] OnItemsSourceViewPropertyChanged called, PropertyName={PropertyName}", e.PropertyName);
        _ = sender;
        if (string.Equals(e.PropertyName, nameof(ICollectionView.Groups), StringComparison.Ordinal))
        {
            if (_skipNextGroupsRegeneration)
            {
                Log.Debug("[ItemsControl] OnItemsSourceViewPropertyChanged skipping - _skipNextGroupsRegeneration is true");
                _skipNextGroupsRegeneration = false;
                return;
            }

            Log.Debug("[ItemsControl] OnItemsSourceViewPropertyChanged calling RegenerateChildren for Groups change");
            RegenerateChildren();
        }
    }

    private void OnGroupStyleChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        Log.Debug("[ItemsControl] OnGroupStyleChanged called, Action={Action}", e.Action);
        _ = sender;
        _ = e;
        RegenerateChildren();
    }

    private void DetachItemsSourceReference()
    {
        Log.Debug("[ItemsControl] DetachItemsSourceReference called, _itemsSourceReference={HasReference}", _itemsSourceReference != null);
        if (_itemsSourceReference == null)
        {
            Log.Debug("[ItemsControl] DetachItemsSourceReference early return");
            return;
        }

        _itemsSourceReference.PropertyChanged -= OnItemsSourceReferencePropertyChanged;
        _itemsSourceReference = null;
        Log.Debug("[ItemsControl] DetachItemsSourceReference detached and cleared");
    }

    private readonly struct GeneratedItemContainer
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<GeneratedItemContainer>();

        public GeneratedItemContainer(object item, UIElement container)
        {
            Log.Debug("[ItemsControl] GeneratedItemContainer constructed with item={ItemType}, container={ContainerType}", item.GetType().Name, container.GetType().Name);
            Item = item;
            Container = container;
        }

        public object Item { get; }

        public UIElement Container { get; }
    }

    private static void AttachToHost(UIElement host, UIElement child, int index)
    {
        Log.Debug("[ItemsControl] AttachToHost called host={HostType}, child={ChildType}, index={Index}", host.GetType().Name, child.GetType().Name, index);
        if (host is Panel panel)
        {
            panel.InsertChild(index, child);
            Log.Debug("[ItemsControl] AttachToHost inserted child into Panel at index={Index}", index);
            return;
        }

        child.SetVisualParent(host);
        child.SetLogicalParent(host);
        Log.Debug("[ItemsControl] AttachToHost set visual and logical parent");
    }

    private static void DetachFromCurrentParent(UIElement child)
    {
        Log.Debug("[ItemsControl] DetachFromCurrentParent called child={ChildType}", child.GetType().Name);
        if (child.VisualParent is Panel panel)
        {
            panel.RemoveChild(child);
            Log.Debug("[ItemsControl] DetachFromCurrentParent removed child from Panel");
            return;
        }

        child.SetVisualParent(null);
        child.SetLogicalParent(null);
        Log.Debug("[ItemsControl] DetachFromCurrentParent cleared visual and logical parent");
    }

    private bool TryReconcileProjectedContainers()
    {
        Log.Debug("[ItemsControl] TryReconcileProjectedContainers called, _suspendRegeneration={Suspend}, _itemsSourceView={HasView}", _suspendRegeneration, _itemsSourceView != null);
        if (_suspendRegeneration || _itemsSourceView == null)
        {
            Log.Debug("[ItemsControl] TryReconcileProjectedContainers returning false");
            return false;
        }

        var projectedItems = GetProjectedItems();
        var host = _activeItemsHost ?? this;
        var oldEntries = new List<GeneratedItemContainer>(_generatedChildren);
        var matchedOldEntries = new bool[oldEntries.Count];
        var nextEntries = new List<GeneratedItemContainer>(projectedItems.Count);
        var nextContainers = new List<UIElement>(projectedItems.Count);
        Log.Debug("[ItemsControl] TryReconcileProjectedContainers projectedItems.Count={ProjectedCount}, oldEntries.Count={OldCount}", projectedItems.Count, oldEntries.Count);

        for (var i = 0; i < projectedItems.Count; i++)
        {
            var item = projectedItems[i];
            var matchIndex = FindUnmatchedEntry(oldEntries, matchedOldEntries, item);
            Log.Debug("[ItemsControl] TryReconcileProjectedContainers item index={Index}, matchIndex={MatchIndex}", i, matchIndex);
            if (matchIndex >= 0)
            {
                var reused = oldEntries[matchIndex];
                matchedOldEntries[matchIndex] = true;
                nextEntries.Add(new GeneratedItemContainer(item!, reused.Container));
                nextContainers.Add(reused.Container);
                Log.Debug("[ItemsControl] TryReconcileProjectedContainers reused existing container at matchIndex={MatchIndex}", matchIndex);
                continue;
            }

            var created = BuildContainerForItem(item);
            if (created == null)
            {
                Log.Debug("[ItemsControl] TryReconcileProjectedContainers skipping null created container at index={Index}", i);
                continue;
            }

            nextEntries.Add(new GeneratedItemContainer(item!, created));
            nextContainers.Add(created);
            Log.Debug("[ItemsControl] TryReconcileProjectedContainers created new container at index={Index}", i);
        }

        for (var i = 0; i < oldEntries.Count; i++)
        {
            if (matchedOldEntries[i])
            {
                continue;
            }

            var removed = oldEntries[i];
            ClearContainerForItemOverride(removed.Container, removed.Item);
            DetachFromCurrentParent(removed.Container);
            Log.Debug("[ItemsControl] TryReconcileProjectedContainers removed unmatched entry at index={Index}", i);
        }

        if (host is Panel panel)
        {
            Log.Debug("[ItemsControl] TryReconcileProjectedContainers processing Panel host with {NextCount} containers", nextContainers.Count);
            for (var i = 0; i < nextContainers.Count; i++)
            {
                var child = nextContainers[i];
                if (ReferenceEquals(child.VisualParent, panel))
                {
                    var currentIndex = IndexOfPanelChild(panel, child);
                    if (currentIndex >= 0 && currentIndex != i)
                    {
                        panel.MoveChildRange(currentIndex, 1, i);
                        Log.Debug("[ItemsControl] TryReconcileProjectedContainers moved child from {FromIndex} to {ToIndex}", currentIndex, i);
                    }

                    continue;
                }

                AttachToHost(panel, child, i);
                Log.Debug("[ItemsControl] TryReconcileProjectedContainers attached child at index={Index}", i);
            }
        }
        else
        {
            Log.Debug("[ItemsControl] TryReconcileProjectedContainers processing non-Panel host with {NextCount} containers", nextContainers.Count);
            for (var i = 0; i < nextContainers.Count; i++)
            {
                var child = nextContainers[i];
                if (!ReferenceEquals(child.VisualParent, host))
                {
                    AttachToHost(host, child, i);
                    Log.Debug("[ItemsControl] TryReconcileProjectedContainers attached child at index={Index}", i);
                }
            }
        }

        _generatedChildren.Clear();
        _generatedChildren.AddRange(nextEntries);
        _itemContainers.Clear();
        _itemContainers.AddRange(nextContainers);
        _groupContainers.Clear();
        _appliedItemContainerStyles.Clear();
        Log.Debug("[ItemsControl] TryReconcileProjectedContainers updated collections, new counts: _generatedChildren={GeneratedCount}, _itemContainers={ItemCount}", _generatedChildren.Count, _itemContainers.Count);

        RefreshContainerPreparationFrom(0);
        OnItemsResetReconciled();
        if (ShouldInvalidateMeasureOnItemsResetReconciled)
        {
            (_activeItemsHost as FrameworkElement)?.InvalidateMeasure();
            InvalidateMeasure();
            Log.Debug("[ItemsControl] TryReconcileProjectedContainers invalidated measure");
        }
        else
        {
            (_activeItemsHost as FrameworkElement)?.InvalidateArrange();
            InvalidateArrange();
            InvalidateVisual();
            Log.Debug("[ItemsControl] TryReconcileProjectedContainers invalidated arrange and visual");
        }
        return true;
    }

    protected string ResolveDisplayTextForItem(object? item)
    {
        Log.Debug("[ItemsControl] ResolveDisplayTextForItem called item={Item}", item);
        var text = item;
        if (item != null && !string.IsNullOrWhiteSpace(DisplayMemberPath))
        {
            text = BindingExpressionUtilities.ResolvePathValue(item, DisplayMemberPath);
            Log.Debug("[ItemsControl] ResolveDisplayTextForItem resolved via DisplayMemberPath={Path}, text={Text}", DisplayMemberPath, text);
        }

        var displayText = text?.ToString() ?? string.Empty;
        if (string.IsNullOrEmpty(ItemStringFormat))
        {
            Log.Debug("[ItemsControl] ResolveDisplayTextForItem returning displayText={DisplayText} (no format)", displayText);
            return displayText;
        }

        var formatted = string.Format(System.Globalization.CultureInfo.CurrentCulture, ItemStringFormat, displayText);
        Log.Debug("[ItemsControl] ResolveDisplayTextForItem returning formatted={Formatted}", formatted);
        return formatted;
    }

    private void ApplyItemContainerStyle(UIElement element, object item, int index)
    {
        Log.Debug("[ItemsControl] ApplyItemContainerStyle called element={ElementType}, item={ItemType}, index={Index}", element.GetType().Name, item?.GetType().Name, index);
        if (element is not FrameworkElement frameworkElement)
        {
            Log.Debug("[ItemsControl] ApplyItemContainerStyle early return - not FrameworkElement");
            return;
        }

        _ = index;

        var selectedStyle = ItemContainerStyleSelector?.SelectStyle(item, frameworkElement) ?? ItemContainerStyle;
        Log.Debug("[ItemsControl] ApplyItemContainerStyle selectedStyle={HasStyle}", selectedStyle != null);

        if (selectedStyle == null)
        {
            if (_appliedItemContainerStyles.TryGetValue(element, out var trackedStyle))
            {
                if (frameworkElement.GetValueSource(FrameworkElement.StyleProperty) == DependencyPropertyValueSource.Local &&
                    ReferenceEquals(frameworkElement.Style, trackedStyle))
                {
                    frameworkElement.ClearValue(FrameworkElement.StyleProperty);
                    Log.Debug("[ItemsControl] ApplyItemContainerStyle cleared local style");
                }

                _appliedItemContainerStyles.Remove(element);
                Log.Debug("[ItemsControl] ApplyItemContainerStyle removed tracked style");
            }

            Log.Debug("[ItemsControl] ApplyItemContainerStyle early return - no selected style");
            return;
        }

        if (_appliedItemContainerStyles.TryGetValue(element, out var previouslyAppliedStyle))
        {
            if (frameworkElement.GetValueSource(FrameworkElement.StyleProperty) == DependencyPropertyValueSource.Local &&
                !ReferenceEquals(frameworkElement.Style, previouslyAppliedStyle))
            {
                _appliedItemContainerStyles.Remove(element);
                Log.Debug("[ItemsControl] ApplyItemContainerStyle early return - style mismatch");
                return;
            }
        }
        else if (frameworkElement.GetValueSource(FrameworkElement.StyleProperty) == DependencyPropertyValueSource.Local)
        {
            Log.Debug("[ItemsControl] ApplyItemContainerStyle early return - local style not tracked");
            return;
        }

        if (!ReferenceEquals(frameworkElement.Style, selectedStyle))
        {
            frameworkElement.Style = selectedStyle;
            Log.Debug("[ItemsControl] ApplyItemContainerStyle assigned style");
        }

        _appliedItemContainerStyles[element] = selectedStyle;
        Log.Debug("[ItemsControl] ApplyItemContainerStyle completed, tracked style count={Count}", _appliedItemContainerStyles.Count);
    }

    private void RemoveItemContainerStyleTracking(UIElement element)
    {
        Log.Debug("[ItemsControl] RemoveItemContainerStyleTracking called element={ElementType}", element.GetType().Name);
        if (element is FrameworkElement frameworkElement &&
            _appliedItemContainerStyles.TryGetValue(element, out var trackedStyle))
        {
            if (frameworkElement.GetValueSource(FrameworkElement.StyleProperty) == DependencyPropertyValueSource.Local &&
                ReferenceEquals(frameworkElement.Style, trackedStyle))
            {
                frameworkElement.ClearValue(FrameworkElement.StyleProperty);
                Log.Debug("[ItemsControl] RemoveItemContainerStyleTracking cleared style");
            }
        }

        _appliedItemContainerStyles.Remove(element);
        Log.Debug("[ItemsControl] RemoveItemContainerStyleTracking removed tracking, remaining count={Count}", _appliedItemContainerStyles.Count);
    }

    private static int FindUnmatchedEntry(
        IReadOnlyList<GeneratedItemContainer> entries,
        IReadOnlyList<bool> matchedEntries,
        object? item)
    {
        Log.Debug("[ItemsControl] FindUnmatchedEntry called with entries.Count={EntryCount}, item={ItemType}", entries.Count, item?.GetType().Name);
        for (var i = 0; i < entries.Count; i++)
        {
            if (matchedEntries[i])
            {
                continue;
            }

            if (ItemsMatchForContainerReuse(entries[i].Item, item))
            {
                Log.Debug("[ItemsControl] FindUnmatchedEntry found match at index={Index}", i);
                return i;
            }
        }

        Log.Debug("[ItemsControl] FindUnmatchedEntry returning -1 (no match)");
        return -1;
    }

    private static bool ItemsMatchForContainerReuse(object? left, object? right)
    {
        Log.Debug("[ItemsControl] ItemsMatchForContainerReuse called left={LeftType}, right={RightType}", left?.GetType().Name, right?.GetType().Name);
        if (ReferenceEquals(left, right))
        {
            Log.Debug("[ItemsControl] ItemsMatchForContainerReuse returning true - same reference");
            return true;
        }

        if (left == null || right == null)
        {
            Log.Debug("[ItemsControl] ItemsMatchForContainerReuse returning false - one is null");
            return false;
        }

        var leftType = left.GetType();
        var rightType = right.GetType();
        Log.Debug("[ItemsControl] ItemsMatchForContainerReuse leftType={LeftType}, rightType={RightType}", leftType.Name, rightType.Name);
        if (!leftType.IsValueType && !rightType.IsValueType)
        {
            Log.Debug("[ItemsControl] ItemsMatchForContainerReuse returning false - both non-value types");
            return false;
        }

        var result = Equals(left, right);
        Log.Debug("[ItemsControl] ItemsMatchForContainerReuse returning {Result}", result);
        return result;
    }

    private static int IndexOfPanelChild(Panel panel, UIElement child)
    {
        Log.Debug("[ItemsControl] IndexOfPanelChild called panel.Children.Count={Count}", panel.Children.Count);
        var children = panel.Children;
        for (var i = 0; i < children.Count; i++)
        {
            if (ReferenceEquals(children[i], child))
            {
                Log.Debug("[ItemsControl] IndexOfPanelChild found at index={Index}", i);
                return i;
            }
        }

        Log.Debug("[ItemsControl] IndexOfPanelChild returning -1 (not found)");
        return -1;
    }

    private sealed class ItemCollection : ObservableCollection<object>
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<ItemCollection>();
        private readonly ItemsControl _owner;

        public ItemCollection(ItemsControl owner)
        {
            Log.Debug("[ItemsControl] ItemCollection constructed");
            _owner = owner;
        }

        protected override void InsertItem(int index, object item)
        {
            Log.Debug("[ItemsControl] ItemCollection.InsertItem called index={Index}, item={ItemType}", index, item.GetType().Name);
            ThrowIfItemsSourceBound();
            base.InsertItem(index, item);
        }

        protected override void SetItem(int index, object item)
        {
            Log.Debug("[ItemsControl] ItemCollection.SetItem called index={Index}, item={ItemType}", index, item.GetType().Name);
            ThrowIfItemsSourceBound();
            base.SetItem(index, item);
        }

        protected override void RemoveItem(int index)
        {
            Log.Debug("[ItemsControl] ItemCollection.RemoveItem called index={Index}", index);
            ThrowIfItemsSourceBound();
            base.RemoveItem(index);
        }

        protected override void MoveItem(int oldIndex, int newIndex)
        {
            Log.Debug("[ItemsControl] ItemCollection.MoveItem called oldIndex={OldIndex}, newIndex={NewIndex}", oldIndex, newIndex);
            ThrowIfItemsSourceBound();
            base.MoveItem(oldIndex, newIndex);
        }

        protected override void ClearItems()
        {
            Log.Debug("[ItemsControl] ItemCollection.ClearItems called");
            ThrowIfItemsSourceBound();
            base.ClearItems();
        }

        private void ThrowIfItemsSourceBound()
        {
            Log.Debug("[ItemsControl] ItemCollection.ThrowIfItemsSourceBound called, _owner._isApplyingGroupProjection={IsApplying}, _owner.IsItemsSourceBound()={IsBound}",
                _owner._isApplyingGroupProjection, _owner.IsItemsSourceBound());
            if (_owner._isApplyingGroupProjection)
            {
                Log.Debug("[ItemsControl] ItemCollection.ThrowIfItemsSourceBound returning early - _isApplyingGroupProjection is true");
                return;
            }

            if (_owner.IsItemsSourceBound())
            {
                Log.Error("[ItemsControl] ItemCollection.ThrowIfItemsSourceBound throwing InvalidOperationException - ItemsSource is bound");
                throw new InvalidOperationException(
                    "Cannot modify Items when ItemsSource is set. Clear ItemsSource first.");
            }
        }
    }
}
