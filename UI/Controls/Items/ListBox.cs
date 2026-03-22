using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

[TemplatePart("PART_ScrollViewer", typeof(ScrollViewer))]
public class ListBox : Selector
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ListBox>();

    public static readonly DependencyProperty IsVirtualizingProperty =
        DependencyProperty.Register(
            nameof(IsVirtualizing),
            typeof(bool),
            typeof(ListBox),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is ListBox listBox && args.NewValue is bool isVirtualizing)
                    {
                        _ = isVirtualizing;
                        listBox.UpdateItemsHost();
                    }
                }));

    public static readonly DependencyProperty HorizontalScrollBarVisibilityProperty =
        DependencyProperty.Register(
            nameof(HorizontalScrollBarVisibility),
            typeof(ScrollBarVisibility),
            typeof(ListBox),
            new FrameworkPropertyMetadata(ScrollBarVisibility.Disabled, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty VerticalScrollBarVisibilityProperty =
        DependencyProperty.Register(
            nameof(VerticalScrollBarVisibility),
            typeof(ScrollBarVisibility),
            typeof(ListBox),
            new FrameworkPropertyMetadata(ScrollBarVisibility.Auto, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty LineScrollAmountProperty =
        DependencyProperty.Register(
            nameof(LineScrollAmount),
            typeof(float),
            typeof(ListBox),
            new FrameworkPropertyMetadata(
                24f,
                FrameworkPropertyMetadataOptions.None,
                coerceValueCallback: static (_, value) => value is float amount && amount > 0f ? amount : 1f));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(ListBox),
            new FrameworkPropertyMetadata(new Color(18, 18, 18), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(ListBox),
            new FrameworkPropertyMetadata(new Color(88, 88, 88), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(ListBox),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float f && f >= 0f ? f : 0f));

    private readonly ScrollViewer _fallbackScrollViewer;
    private ScrollViewer? _templatedScrollViewer;
    private Panel _itemsHost;

    public ListBox()
    {
        Log.Debug("[ListBox] ListBox constructor starting");
        _itemsHost = CreateItemsHost();
        AttachItemsHost(_itemsHost);
        _fallbackScrollViewer = new ScrollViewer
        {
            Content = _itemsHost,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            LineScrollAmount = 24f,
            BorderThickness = 0f,
            Background = Color.Transparent
        };

        _fallbackScrollViewer.SetVisualParent(this);
        _fallbackScrollViewer.SetLogicalParent(this);

        AddHandler<MouseRoutedEventArgs>(UIElement.MouseDownEvent, OnMouseDownSelectItem);
        Log.Information("[ListBox] ListBox constructor completed with itemsHost={ItemsHostType}", _itemsHost.GetType().Name);
    }

    public override void OnApplyTemplate()
    {
        Log.Debug("[ListBox] OnApplyTemplate called with HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot);
        base.OnApplyTemplate();

        _templatedScrollViewer = GetTemplateChild("PART_ScrollViewer") as ScrollViewer;
        if (_templatedScrollViewer == null)
        {
            Log.Warning("[ListBox] OnApplyTemplate: PART_ScrollViewer not found, restoring fallback scroll viewer");
            RestoreFallbackScrollViewer();
            return;
        }

        Log.Debug("[ListBox] OnApplyTemplate: PART_ScrollViewer found, configuring and attaching items host");
        DetachFallbackScrollViewer();
        ConfigureScrollViewer(_templatedScrollViewer);
        AttachItemsHostToActiveScrollViewer();
        Log.Information("[ListBox] OnApplyTemplate completed successfully");
    }

    public bool IsVirtualizing
    {
        get => GetValue<bool>(IsVirtualizingProperty);
        set => SetValue(IsVirtualizingProperty, value);
    }

    public ScrollBarVisibility HorizontalScrollBarVisibility
    {
        get => GetValue<ScrollBarVisibility>(HorizontalScrollBarVisibilityProperty);
        set => SetValue(HorizontalScrollBarVisibilityProperty, value);
    }

    public ScrollBarVisibility VerticalScrollBarVisibility
    {
        get => GetValue<ScrollBarVisibility>(VerticalScrollBarVisibilityProperty);
        set => SetValue(VerticalScrollBarVisibilityProperty, value);
    }

    public float LineScrollAmount
    {
        get => GetValue<float>(LineScrollAmountProperty);
        set => SetValue(LineScrollAmountProperty, value);
    }

    public new Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public new Color BorderBrush
    {
        get => GetValue<Color>(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public new float BorderThickness
    {
        get => GetValue<float>(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        var baseChildren = base.GetVisualChildren().ToList();
        Log.Debug("[ListBox] GetVisualChildren called with baseCount={BaseChildCount}", baseChildren.Count);
        foreach (var element in base.GetVisualChildren())
        {
            yield return element;
        }

        if (HasTemplateRoot)
        {
            Log.Debug("[ListBox] GetVisualChildren: HasTemplateRoot=true, yielding only base children");
            yield break;
        }

        Log.Debug("[ListBox] GetVisualChildren: HasTemplateRoot=false, adding fallbackScrollViewer");
        yield return _fallbackScrollViewer;
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var count = base.GetVisualChildCountForTraversal() + (HasTemplateRoot ? 0 : 1);
        Log.Debug("[ListBox] GetVisualChildCountForTraversal returning {Count} (HasTemplateRoot={HasTemplateRoot})", count, HasTemplateRoot);
        return count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[ListBox] GetVisualChildAtForTraversal called with index={Index}", index);
        var baseCount = base.GetVisualChildCountForTraversal();
        if (index < baseCount)
        {
            var child = base.GetVisualChildAtForTraversal(index);
            Log.Debug("[ListBox] GetVisualChildAtForTraversal: index {Index} < baseCount {BaseCount}, returning base child", index, baseCount);
            return child;
        }

        if (!HasTemplateRoot && index == baseCount)
        {
            Log.Debug("[ListBox] GetVisualChildAtForTraversal: returning fallbackScrollViewer for index {Index}", index);
            return _fallbackScrollViewer;
        }

        Log.Error("[ListBox] GetVisualChildAtForTraversal: index {Index} out of range (baseCount={BaseCount}, HasTemplateRoot={HasTemplateRoot})", index, baseCount, HasTemplateRoot);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[ListBox] GetLogicalChildren called");
        foreach (var element in base.GetLogicalChildren())
        {
            yield return element;
        }

        if (HasTemplateRoot)
        {
            Log.Debug("[ListBox] GetLogicalChildren: HasTemplateRoot=true, yielding only base children");
            yield break;
        }

        Log.Debug("[ListBox] GetLogicalChildren: HasTemplateRoot=false, adding fallbackScrollViewer");
        yield return _fallbackScrollViewer;
    }

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        var result = item is ListBoxItem;
        Log.Debug("[ListBox] IsItemItsOwnContainerOverride: item type={ItemType}, result={Result}", item.GetType().Name, result);
        return result;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[ListBox] CreateContainerForItemOverride called with item type={ItemType}", item.GetType().Name);
        var container = new ListBoxItem();

        if (item is UIElement element)
        {
            Log.Debug("[ListBox] CreateContainerForItemOverride: item is UIElement, setting Content directly");
            container.Content = element;
            return container;
        }

        Log.Debug("[ListBox] CreateContainerForItemOverride: item is not UIElement, creating Label with resolved display text");
        container.Content = new Label
        {
            Content = ResolveDisplayTextForItem(item)
        };

        return container;
    }

    protected override UIElement? BuildContainerForTemplatedItemOverride(object? item, DataTemplate selectedTemplate)
    {
        Log.Debug("[ListBox] BuildContainerForTemplatedItemOverride called with item={Item}, template={HasTemplate}", item?.GetType().Name ?? "null", selectedTemplate != null);
        var container = CreateContainerForItemOverride(item ?? string.Empty);
        if (container is not ContentControl contentControl)
        {
            Log.Warning("[ListBox] BuildContainerForTemplatedItemOverride: container is not ContentControl, returning null");
            return null;
        }

        contentControl.ContentTemplate = selectedTemplate;
        contentControl.Content = item;
        Log.Information("[ListBox] BuildContainerForTemplatedItemOverride: successfully created templated container");
        return container;
    }

    protected override void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[ListBox] PrepareContainerForItemOverride called for index={Index}, item type={ItemType}", index, item.GetType().Name);
        base.PrepareContainerForItemOverride(element, item, index);

        if (element is ListBoxItem listBoxItem)
        {
            listBoxItem.IsSelected = IsSelectedIndex(SelectedIndices, index);
            Log.Debug("[ListBox] PrepareContainerForItemOverride: ListBoxItem.IsSelected={IsSelected}", listBoxItem.IsSelected);

            if (listBoxItem.Content is Label label)
            {
                Log.Debug("[ListBox] PrepareContainerForItemOverride: Fast-path text item template detected, applying font properties");
                // Fast-path for the common text item template.
                label.FontFamily = FontFamily;
                label.FontSize = FontSize;
                label.FontWeight = FontWeight;
                label.FontStyle = FontStyle;
                return;
            }
        }

        Log.Debug("[ListBox] PrepareContainerForItemOverride: completed for index={Index}", index);
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs args)
    {
        Log.Debug("[ListBox] OnSelectionChanged: {AddedCount} added, {RemovedCount} removed", args.AddedItems.Count, args.RemovedItems.Count);
        base.OnSelectionChanged(args);

        var selectedIndices = new HashSet<int>(SelectedIndices);
        Log.Debug("[ListBox] OnSelectionChanged: processing {Count} item containers", ItemContainers.Count);
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is ListBoxItem listBoxItem)
            {
                var shouldBeSelected = selectedIndices.Contains(i);
                if (listBoxItem.IsSelected != shouldBeSelected)
                {
                    Log.Debug("[ListBox] OnSelectionChanged: container[{Index}].IsSelected changing to {IsSelected}", i, shouldBeSelected);
                    listBoxItem.IsSelected = shouldBeSelected;
                }
            }
        }

        EnsureSelectedItemIsFullyVisible();
        Log.Information("[ListBox] OnSelectionChanged completed");
    }

    internal bool HandleKeyDownFromInput(Keys key, ModifierKeys modifiers)
    {
        Log.Debug("[ListBox] HandleKeyDownFromInput: key={Key}, modifiers={Modifiers}, IsEnabled={IsEnabled}, ItemCount={ItemCount}", key, modifiers, IsEnabled, ItemContainers.Count);
        if (!IsEnabled || ItemContainers.Count == 0)
        {
            Log.Debug("[ListBox] HandleKeyDownFromInput: early exit - IsEnabled={IsEnabled}, ItemCount={ItemCount}", IsEnabled, ItemContainers.Count);
            return false;
        }

        var shift = (modifiers & ModifierKeys.Shift) != 0;
        var ctrl = (modifiers & ModifierKeys.Control) != 0;
        var selectionIndex = SelectedIndex;
        if (selectionIndex < 0)
        {
            Log.Debug("[ListBox] HandleKeyDownFromInput: selectionIndex < 0, clamping to 0");
            selectionIndex = 0;
        }

        switch (key)
        {
            case Keys.Up:
                Log.Debug("[ListBox] HandleKeyDownFromInput: Keys.Up, delta=-1, shift={Shift}, ctrl={Ctrl}", shift, ctrl);
                return MoveSelectionByDelta(-1, shift, ctrl);
            case Keys.Down:
                Log.Debug("[ListBox] HandleKeyDownFromInput: Keys.Down, delta=1, shift={Shift}, ctrl={Ctrl}", shift, ctrl);
                return MoveSelectionByDelta(1, shift, ctrl);
            case Keys.Home:
                Log.Debug("[ListBox] HandleKeyDownFromInput: Keys.Home, shift={Shift}, ctrl={Ctrl}", shift, ctrl);
                return MoveSelectionToIndex(0, shift, ctrl);
            case Keys.End:
                Log.Debug("[ListBox] HandleKeyDownFromInput: Keys.End, shift={Shift}, ctrl={Ctrl}", shift, ctrl);
                return MoveSelectionToIndex(ItemContainers.Count - 1, shift, ctrl);
            case Keys.PageUp:
                Log.Debug("[ListBox] HandleKeyDownFromInput: Keys.PageUp, shift={Shift}, ctrl={Ctrl}", shift, ctrl);
                return MoveSelectionByDelta(-EstimatePageStep(), shift, ctrl);
            case Keys.PageDown:
                Log.Debug("[ListBox] HandleKeyDownFromInput: Keys.PageDown, shift={Shift}, ctrl={Ctrl}", shift, ctrl);
                return MoveSelectionByDelta(EstimatePageStep(), shift, ctrl);
            case Keys.Space:
                Log.Debug("[ListBox] HandleKeyDownFromInput: Keys.Space, SelectionMode={SelectionMode}, ctrl={Ctrl}", SelectionMode, ctrl);
                if ((SelectionMode == SelectionMode.Multiple || SelectionMode == SelectionMode.Extended) && ctrl)
                {
                    Log.Debug("[ListBox] HandleKeyDownFromInput: Space+Ctrl - toggling and anchoring selection at {Index}", selectionIndex);
                    ToggleSelectedIndexInternal(selectionIndex);
                    SetSelectionAnchorInternal(selectionIndex);
                    EnsureItemIsFullyVisible(selectionIndex);
                    return true;
                }

                Log.Debug("[ListBox] HandleKeyDownFromInput: Space - no action, returning false");
                return false;
            case Keys.A:
                Log.Debug("[ListBox] HandleKeyDownFromInput: Keys.A, ctrl={Ctrl}, SelectionMode={SelectionMode}", ctrl, SelectionMode);
                if (ctrl && SelectionMode != SelectionMode.Single)
                {
                    Log.Information("[ListBox] HandleKeyDownFromInput: Ctrl+A - selecting all items");
                    SelectAllInternal();
                    EnsureSelectedItemIsFullyVisible();
                    return true;
                }

                Log.Debug("[ListBox] HandleKeyDownFromInput: Ctrl+A - no action (ctrl={Ctrl}, SelectionMode={SelectionMode})", ctrl, SelectionMode);
                return false;
            default:
                Log.Debug("[ListBox] HandleKeyDownFromInput: unhandled key {Key}, returning false", key);
                return false;
        }
    }

    public void ScrollIntoView(object? item)
    {
        Log.Debug("[ListBox] ScrollIntoView called with item={Item}", item?.GetType().Name ?? "null");
        if (item == null)
        {
            Log.Debug("[ListBox] ScrollIntoView: item is null, early exit");
            return;
        }

        for (var i = 0; i < Items.Count; i++)
        {
            if (Equals(Items[i], item))
            {
                Log.Debug("[ListBox] ScrollIntoView: found item at index {Index} in Items, making visible", i);
                EnsureItemIsFullyVisible(i);
                return;
            }
        }

        if (ItemsSourceView != null)
        {
            Log.Debug("[ListBox] ScrollIntoView: item not in Items, searching ItemsSourceView");
            var index = 0;
            foreach (var projectedItem in ItemsSourceView)
            {
                if (Equals(projectedItem, item))
                {
                    Log.Debug("[ListBox] ScrollIntoView: found item at index {Index} in ItemsSourceView, making visible", index);
                    EnsureItemIsFullyVisible(index);
                    return;
                }

                index++;
            }
        }

        Log.Warning("[ListBox] ScrollIntoView: item not found in Items or ItemsSourceView");
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[ListBox] OnDependencyPropertyChanged: {PropertyName} changed from {OldValue} to {NewValue}", args.Property.Name, args.OldValue, args.NewValue);
        base.OnDependencyPropertyChanged(args);

        if (args.Property == HorizontalScrollBarVisibilityProperty && args.NewValue is ScrollBarVisibility h)
        {
            Log.Debug("[ListBox] OnDependencyPropertyChanged: HorizontalScrollBarVisibility = {Value}", h);
            ActiveScrollViewer.HorizontalScrollBarVisibility = h;
        }
        else if (args.Property == VerticalScrollBarVisibilityProperty && args.NewValue is ScrollBarVisibility v)
        {
            Log.Debug("[ListBox] OnDependencyPropertyChanged: VerticalScrollBarVisibility = {Value}", v);
            ActiveScrollViewer.VerticalScrollBarVisibility = v;
        }
        else if (args.Property == LineScrollAmountProperty && args.NewValue is float amount)
        {
            Log.Debug("[ListBox] OnDependencyPropertyChanged: LineScrollAmount = {Amount}", amount);
            ActiveScrollViewer.LineScrollAmount = amount;
        }
        else if (args.Property == ItemsPanelProperty)
        {
            Log.Information("[ListBox] OnDependencyPropertyChanged: ItemsPanel changed, updating items host");
            UpdateItemsHost();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ListBox] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var templateDesired = base.MeasureOverride(availableSize);
        if (HasTemplateRoot)
        {
            Log.Debug("[ListBox] MeasureOverride: HasTemplateRoot=true, returning base result {Result}", templateDesired);
            return templateDesired;
        }

        var border = BorderThickness * 2f;
        var innerWidth = MathF.Max(0f, availableSize.X - border);
        var innerHeight = MathF.Max(0f, availableSize.Y - border);

        Log.Debug("[ListBox] MeasureOverride: border={Border}, innerSize={InnerSize}", border, new Vector2(innerWidth, innerHeight));
        var scrollViewer = ActiveScrollViewer;
        scrollViewer.Measure(new Vector2(innerWidth, innerHeight));
        var scrollDesired = scrollViewer.DesiredSize;
        var result = new Vector2(
            MathF.Max(0f, scrollDesired.X + border),
            MathF.Max(0f, scrollDesired.Y + border));
        Log.Debug("[ListBox] MeasureOverride returning {Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ListBox] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        if (HasTemplateRoot)
        {
            var result = base.ArrangeOverride(finalSize);
            Log.Debug("[ListBox] ArrangeOverride: HasTemplateRoot=true, returning base result {Result}", result);
            return result;
        }

        var border = BorderThickness;
        var width = MathF.Max(0f, finalSize.X - (border * 2f));
        var height = MathF.Max(0f, finalSize.Y - (border * 2f));
        Log.Debug("[ListBox] ArrangeOverride: border={Border}, contentSize={ContentSize}", border, new Vector2(width, height));
        ActiveScrollViewer.Arrange(new LayoutRect(LayoutSlot.X + border, LayoutSlot.Y + border, width, height));

        Log.Debug("[ListBox] ArrangeOverride returning {Result}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[ListBox] OnRender called with HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot);
        if (HasTemplateRoot)
        {
            Log.Debug("[ListBox] OnRender: HasTemplateRoot=true, early exit");
            return;
        }

        var slot = LayoutSlot;
        Log.Debug("[ListBox] OnRender: drawing background at {Slot}, color={Color}, opacity={Opacity}", slot, Background, Opacity);
        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);

        if (BorderThickness > 0f)
        {
            Log.Debug("[ListBox] OnRender: drawing border stroke at {Slot}, thickness={Thickness}, color={Color}", slot, BorderThickness, BorderBrush);
            UiDrawing.DrawRectStroke(spriteBatch, slot, BorderThickness, BorderBrush, Opacity);
        }

        Log.Debug("[ListBox] OnRender completed");
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[ListBox] TryGetClipRect called with HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot);
        if (HasTemplateRoot)
        {
            var result = base.TryGetClipRect(out clipRect);
            Log.Debug("[ListBox] TryGetClipRect: HasTemplateRoot=true, base returned {Result}, clipRect={ClipRect}", result, clipRect);
            return result;
        }

        clipRect = LayoutSlot;
        Log.Debug("[ListBox] TryGetClipRect: returning LayoutSlot as clipRect");
        return true;
    }

    private static bool IsSelectedIndex(IReadOnlyList<int> selectedIndices, int index)
    {
        Log.Debug("[ListBox] IsSelectedIndex: checking index {Index} against {Count} selected indices", index, selectedIndices.Count);
        for (var i = 0; i < selectedIndices.Count; i++)
        {
            if (selectedIndices[i] == index)
            {
                Log.Debug("[ListBox] IsSelectedIndex: index {Index} is selected, returning true", index);
                return true;
            }
        }

        Log.Debug("[ListBox] IsSelectedIndex: index {Index} is not selected, returning false", index);
        return false;
    }

    private void EnsureSelectedItemIsFullyVisible()
    {
        Log.Debug("[ListBox] EnsureSelectedItemIsFullyVisible: SelectedIndex={SelectedIndex}", SelectedIndex);
        EnsureItemIsFullyVisible(SelectedIndex);
    }

    private void EnsureItemIsFullyVisible(int index)
    {
        Log.Debug("[ListBox] EnsureItemIsFullyVisible called with index={Index}, ItemCount={ItemCount}", index, ItemContainers.Count);
        if (index < 0 || index >= ItemContainers.Count)
        {
            Log.Debug("[ListBox] EnsureItemIsFullyVisible: index {Index} out of range [0, {Count}), early exit", index, ItemContainers.Count);
            return;
        }

        if (ItemContainers[index] is not FrameworkElement selectedContainer)
        {
            Log.Debug("[ListBox] EnsureItemIsFullyVisible: container at {Index} is not FrameworkElement, early exit", index);
            return;
        }

        var scrollViewer = ActiveScrollViewer;
        var viewportHeight = scrollViewer.ViewportHeight;
        if (viewportHeight <= 0f)
        {
            Log.Debug("[ListBox] EnsureItemIsFullyVisible: viewportHeight={ViewportHeight} <= 0, early exit", viewportHeight);
            return;
        }

        var itemTop = selectedContainer.LayoutSlot.Y - _itemsHost.LayoutSlot.Y;
        var itemBottom = itemTop + selectedContainer.LayoutSlot.Height;
        var viewportTop = scrollViewer.VerticalOffset;
        var viewportBottom = viewportTop + viewportHeight;

        Log.Debug("[ListBox] EnsureItemIsFullyVisible: itemTop={ItemTop}, itemBottom={ItemBottom}, viewportTop={ViewportTop}, viewportBottom={ViewportBottom}", itemTop, itemBottom, viewportTop, viewportBottom);
        if (itemTop < viewportTop)
        {
            Log.Debug("[ListBox] EnsureItemIsFullyVisible: itemTop < viewportTop, scrolling to {Offset}", itemTop);
            scrollViewer.ScrollToVerticalOffset(itemTop);
            return;
        }

        if (itemBottom > viewportBottom)
        {
            Log.Debug("[ListBox] EnsureItemIsFullyVisible: itemBottom > viewportBottom, scrolling to {Offset}", itemBottom - viewportHeight);
            scrollViewer.ScrollToVerticalOffset(itemBottom - viewportHeight);
            return;
        }

        Log.Debug("[ListBox] EnsureItemIsFullyVisible: item already visible, no scroll needed");
    }

    private ScrollViewer ActiveScrollViewer => _templatedScrollViewer ?? _fallbackScrollViewer;

    private void UpdateItemsHost()
    {
        Log.Debug("[ListBox] UpdateItemsHost called");
        var nextHost = CreateItemsHost();
        if (ReferenceEquals(nextHost, _itemsHost))
        {
            Log.Debug("[ListBox] UpdateItemsHost: nextHost is same as current _itemsHost, early exit");
            return;
        }

        Log.Information("[ListBox] UpdateItemsHost: replacing items host with {NewHostType}", nextHost.GetType().Name);
        _itemsHost = nextHost;
        ActiveScrollViewer.Content = _itemsHost;
        AttachItemsHost(_itemsHost);
        InvalidateMeasure();
        Log.Information("[ListBox] UpdateItemsHost completed");
    }

    private void OnMouseDownSelectItem(object? sender, MouseRoutedEventArgs args)
    {
        Log.Debug("[ListBox] OnMouseDownSelectItem: IsEnabled={IsEnabled}, Button={Button}", IsEnabled, args.Button);
        if (!IsEnabled || args.Button != MouseButton.Left)
        {
            Log.Debug("[ListBox] OnMouseDownSelectItem: early exit - IsEnabled={IsEnabled}, Button={Button}", IsEnabled, args.Button);
            return;
        }

        var container = FindContainerFromSource(args.OriginalSource as UIElement);
        if (container == null)
        {
            Log.Debug("[ListBox] OnMouseDownSelectItem: container not found from source, early exit");
            return;
        }

        var index = IndexFromContainer(container);
        if (index < 0)
        {
            Log.Debug("[ListBox] OnMouseDownSelectItem: index={Index} < 0, early exit", index);
            return;
        }

        Log.Debug("[ListBox] OnMouseDownSelectItem: index={Index}, SelectionMode={SelectionMode}", index, SelectionMode);
        if (SelectionMode == SelectionMode.Single)
        {
            Log.Debug("[ListBox] OnMouseDownSelectItem: Single selection mode, calling SetSelectedIndexInternal({Index})", index);
            SetSelectedIndexInternal(index);
        }
        else if (SelectionMode == SelectionMode.Multiple)
        {
            Log.Debug("[ListBox] OnMouseDownSelectItem: Multiple selection mode, toggling and anchoring at {Index}", index);
            ToggleSelectedIndexInternal(index);
            SetSelectionAnchorInternal(index);
        }
        else
        {
            var shift = (args.Modifiers & ModifierKeys.Shift) != 0;
            var ctrl = (args.Modifiers & ModifierKeys.Control) != 0;
            var anchor = GetSelectionAnchorIndexInternal();
            Log.Debug("[ListBox] OnMouseDownSelectItem: Extended mode, shift={Shift}, ctrl={Ctrl}, anchor={Anchor}", shift, ctrl, anchor);
            if (shift)
            {
                if (anchor < 0)
                {
                    anchor = SelectedIndex >= 0 ? SelectedIndex : index;
                    Log.Debug("[ListBox] OnMouseDownSelectItem: shift with no anchor, computed anchor={Anchor}", anchor);
                    SetSelectionAnchorInternal(anchor);
                }

                Log.Debug("[ListBox] OnMouseDownSelectItem: shift selection from anchor={Anchor} to index={Index}", anchor, index);
                SelectRangeInternal(anchor, index, clearExisting: !ctrl);
            }
            else if (ctrl)
            {
                Log.Debug("[ListBox] OnMouseDownSelectItem: ctrl toggle at index {Index}", index);
                ToggleSelectedIndexInternal(index);
                SetSelectionAnchorInternal(index);
            }
            else
            {
                Log.Debug("[ListBox] OnMouseDownSelectItem: exclusive selection at index {Index}", index);
                SelectOnlyIndexInternal(index);
            }
        }
    }

    private ListBoxItem? FindContainerFromSource(UIElement? source)
    {
        Log.Debug("[ListBox] FindContainerFromSource called with source={SourceType}", source?.GetType().Name ?? "null");
        for (var current = source; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is ListBoxItem listBoxItem && IndexFromContainer(listBoxItem) >= 0)
            {
                Log.Debug("[ListBox] FindContainerFromSource: found ListBoxItem at index {Index}", IndexFromContainer(listBoxItem));
                return listBoxItem;
            }

            if (ReferenceEquals(current, this))
            {
                Log.Debug("[ListBox] FindContainerFromSource: reached ListBox boundary, container not found");
                break;
            }
        }

        Log.Debug("[ListBox] FindContainerFromSource: returning null");
        return null;
    }

    private Panel CreateItemsHost()
    {
        Log.Debug("[ListBox] CreateItemsHost: IsVirtualizing={IsVirtualizing}, ItemsPanel={HasItemsPanel}", IsVirtualizing, ItemsPanel != null);
        if (ItemsPanel != null)
        {
            Log.Debug("[ListBox] CreateItemsHost: using ItemsPanel");
            return ItemsPanel.Build(this);
        }

        if (IsVirtualizing)
        {
            Log.Debug("[ListBox] CreateItemsHost: creating VirtualizingStackPanel");
            return new VirtualizingStackPanel
            {
                Orientation = Orientation.Vertical
            };
        }

        Log.Debug("[ListBox] CreateItemsHost: creating ScrollContentStackPanel");
        return new ScrollContentStackPanel
        {
            Orientation = Orientation.Vertical
        };
    }

    private void ConfigureScrollViewer(ScrollViewer viewer)
    {
        Log.Debug("[ListBox] ConfigureScrollViewer called with HsbVisibility={Hsb}, VsbVisibility={Vsb}, LineScroll={LineScroll}", viewer.HorizontalScrollBarVisibility, viewer.VerticalScrollBarVisibility, viewer.LineScrollAmount);
        viewer.HorizontalScrollBarVisibility = HorizontalScrollBarVisibility;
        viewer.VerticalScrollBarVisibility = VerticalScrollBarVisibility;
        viewer.LineScrollAmount = LineScrollAmount;
    }

    private void AttachItemsHostToActiveScrollViewer()
    {
        Log.Debug("[ListBox] AttachItemsHostToActiveScrollViewer called");
        if (!ReferenceEquals(_fallbackScrollViewer, ActiveScrollViewer) && ReferenceEquals(_fallbackScrollViewer.Content, _itemsHost))
        {
            Log.Debug("[ListBox] AttachItemsHostToActiveScrollViewer: detaching _itemsHost from fallbackScrollViewer");
            _fallbackScrollViewer.Content = null;
        }

        if (_templatedScrollViewer != null &&
            !ReferenceEquals(_templatedScrollViewer, ActiveScrollViewer) &&
            ReferenceEquals(_templatedScrollViewer.Content, _itemsHost))
        {
            Log.Debug("[ListBox] AttachItemsHostToActiveScrollViewer: detaching _itemsHost from templatedScrollViewer");
            _templatedScrollViewer.Content = null;
        }

        if (!ReferenceEquals(ActiveScrollViewer.Content, _itemsHost))
        {
            Log.Debug("[ListBox] AttachItemsHostToActiveScrollViewer: attaching _itemsHost to ActiveScrollViewer");
            ActiveScrollViewer.Content = _itemsHost;
        }
        else
        {
            Log.Debug("[ListBox] AttachItemsHostToActiveScrollViewer: _itemsHost already attached to ActiveScrollViewer");
        }

        AttachItemsHost(_itemsHost);
        Log.Information("[ListBox] AttachItemsHostToActiveScrollViewer completed");
    }

    private void RestoreFallbackScrollViewer()
    {
        Log.Debug("[ListBox] RestoreFallbackScrollViewer called");
        _templatedScrollViewer = null;
        if (!ReferenceEquals(_fallbackScrollViewer.VisualParent, this))
        {
            Log.Debug("[ListBox] RestoreFallbackScrollViewer: setting visual and logical parent to this");
            _fallbackScrollViewer.SetVisualParent(this);
            _fallbackScrollViewer.SetLogicalParent(this);
        }
        else
        {
            Log.Debug("[ListBox] RestoreFallbackScrollViewer: fallbackScrollViewer already has correct parent");
        }

        ConfigureScrollViewer(_fallbackScrollViewer);
        AttachItemsHostToActiveScrollViewer();
        Log.Information("[ListBox] RestoreFallbackScrollViewer completed");
    }

    private void DetachFallbackScrollViewer()
    {
        Log.Debug("[ListBox] DetachFallbackScrollViewer called");
        if (ReferenceEquals(_fallbackScrollViewer.Content, _itemsHost))
        {
            Log.Debug("[ListBox] DetachFallbackScrollViewer: clearing fallbackScrollViewer.Content");
            _fallbackScrollViewer.Content = null;
        }
        else
        {
            Log.Debug("[ListBox] DetachFallbackScrollViewer: fallbackScrollViewer.Content is not _itemsHost, no detach needed");
        }

        _fallbackScrollViewer.SetVisualParent(null);
        _fallbackScrollViewer.SetLogicalParent(null);
        Log.Information("[ListBox] DetachFallbackScrollViewer completed");
    }

    private bool MoveSelectionByDelta(int delta, bool extendSelection, bool preserveExisting)
    {
        Log.Debug("[ListBox] MoveSelectionByDelta: delta={Delta}, extendSelection={Extend}, preserveExisting={Preserve}", delta, extendSelection, preserveExisting);
        var currentIndex = SelectedIndex;
        if (extendSelection && SelectedIndices.Count > 0)
        {
            currentIndex = delta >= 0
                ? SelectedIndices[SelectedIndices.Count - 1]
                : SelectedIndices[0];
            Log.Debug("[ListBox] MoveSelectionByDelta: extended selection, currentIndex={CurrentIndex}", currentIndex);
        }

        if (currentIndex < 0)
        {
            currentIndex = delta >= 0 ? 0 : ItemContainers.Count - 1;
            Log.Debug("[ListBox] MoveSelectionByDelta: currentIndex < 0, clamped to {CurrentIndex}", currentIndex);
        }

        var result = MoveSelectionToIndex(currentIndex + delta, extendSelection, preserveExisting);
        Log.Debug("[ListBox] MoveSelectionByDelta: returning {Result}", result);
        return result;
    }

    private bool MoveSelectionToIndex(int targetIndex, bool extendSelection, bool preserveExisting)
    {
        Log.Debug("[ListBox] MoveSelectionToIndex: targetIndex={TargetIndex}, extendSelection={Extend}, preserveExisting={Preserve}, ItemCount={ItemCount}", targetIndex, extendSelection, preserveExisting, ItemContainers.Count);
        if (ItemContainers.Count == 0)
        {
            Log.Debug("[ListBox] MoveSelectionToIndex: ItemContainers.Count == 0, returning false");
            return false;
        }

        var clampedIndex = Math.Clamp(targetIndex, 0, ItemContainers.Count - 1);
        Log.Debug("[ListBox] MoveSelectionToIndex: clampedIndex={ClampedIndex}", clampedIndex);
        if (SelectionMode == SelectionMode.Single)
        {
            Log.Debug("[ListBox] MoveSelectionToIndex: Single mode, selecting and making visible");
            SelectOnlyIndexInternal(clampedIndex);
            EnsureItemIsFullyVisible(clampedIndex);
            return true;
        }

        if (extendSelection)
        {
            var anchor = GetSelectionAnchorIndexInternal();
            Log.Debug("[ListBox] MoveSelectionToIndex: extendSelection=true, anchor={Anchor}", anchor);
            if (anchor < 0)
            {
                anchor = SelectedIndex >= 0 ? SelectedIndex : clampedIndex;
                Log.Debug("[ListBox] MoveSelectionToIndex: anchor < 0, computed anchor={Anchor}", anchor);
                SetSelectionAnchorInternal(anchor);
            }

            Log.Debug("[ListBox] MoveSelectionToIndex: selecting range anchor={Anchor} to clampedIndex={ClampedIndex}, clearExisting={Clear}", anchor, clampedIndex, !preserveExisting);
            SelectRangeInternal(anchor, clampedIndex, clearExisting: !preserveExisting);
            EnsureItemIsFullyVisible(clampedIndex);
            return true;
        }

        if (SelectionMode == SelectionMode.Multiple && preserveExisting)
        {
            Log.Debug("[ListBox] MoveSelectionToIndex: Multiple mode with preserveExisting, making visible only");
            EnsureItemIsFullyVisible(clampedIndex);
            return true;
        }

        Log.Debug("[ListBox] MoveSelectionToIndex: exclusive selection at clampedIndex={ClampedIndex}", clampedIndex);
        SelectOnlyIndexInternal(clampedIndex);
        EnsureItemIsFullyVisible(clampedIndex);
        return true;
    }

    private int EstimatePageStep()
    {
        Log.Debug("[ListBox] EstimatePageStep: ItemContainers.Count={Count}", ItemContainers.Count);
        if (ItemContainers.Count == 0)
        {
            Log.Debug("[ListBox] EstimatePageStep: returning 1 (no items)");
            return 1;
        }

        var sampleHeight = 0f;
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is FrameworkElement element && element.LayoutSlot.Height > 0f)
            {
                sampleHeight = element.LayoutSlot.Height;
                Log.Debug("[ListBox] EstimatePageStep: found sampleHeight={SampleHeight} at index {Index}", sampleHeight, i);
                break;
            }
        }

        if (sampleHeight <= 0f)
        {
            sampleHeight = LineScrollAmount > 0f ? LineScrollAmount : 24f;
            Log.Debug("[ListBox] EstimatePageStep: sampleHeight <= 0, using LineScrollAmount={LineScroll}", sampleHeight);
        }

        var pageStep = Math.Max(1, (int)MathF.Floor(ActiveScrollViewer.ViewportHeight / sampleHeight));
        Log.Debug("[ListBox] EstimatePageStep: viewportHeight={Viewport}, sampleHeight={Sample}, pageStep={PageStep}", ActiveScrollViewer.ViewportHeight, sampleHeight, pageStep);
        return pageStep;
    }

    private sealed class ScrollContentStackPanel : StackPanel, IScrollTransformContent
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(ScrollContentStackPanel));

        protected override bool TryGetLocalRenderTransform(out Matrix transform, out Matrix inverseTransform)
        {
            Log.Debug("[ListBox+ScrollContentStackPanel] TryGetLocalRenderTransform called");
            var hasBaseTransform = base.TryGetLocalRenderTransform(out var baseTransform, out var baseInverseTransform);
            var viewer = FindAncestorScrollViewer();
            if (viewer == null)
            {
                Log.Debug("[ListBox+ScrollContentStackPanel] TryGetLocalRenderTransform: no ScrollViewer ancestor, using base transform");
                transform = baseTransform;
                inverseTransform = baseInverseTransform;
                return hasBaseTransform;
            }

            var offsetX = -viewer.HorizontalOffset;
            var offsetY = -viewer.VerticalOffset;
            Log.Debug("[ListBox+ScrollContentStackPanel] TryGetLocalRenderTransform: offsetX={OffsetX}, offsetY={OffsetY}", offsetX, offsetY);
            if (MathF.Abs(offsetX) <= 0.01f && MathF.Abs(offsetY) <= 0.01f)
            {
                Log.Debug("[ListBox+ScrollContentStackPanel] TryGetLocalRenderTransform: small offset, using base transform");
                transform = baseTransform;
                inverseTransform = baseInverseTransform;
                return hasBaseTransform;
            }

            var localScrollTransform = Matrix.CreateTranslation(offsetX, offsetY, 0f);
            var localScrollInverseTransform = Matrix.CreateTranslation(-offsetX, -offsetY, 0f);
            var result = TryComposeLocalTransforms(
                hasPrimaryTransform: localScrollTransform != Matrix.Identity,
                primaryTransform: localScrollTransform,
                primaryInverse: localScrollInverseTransform,
                hasSecondaryTransform: hasBaseTransform,
                secondaryTransform: baseTransform,
                secondaryInverse: baseInverseTransform,
                out transform,
                out inverseTransform);
            Log.Debug("[ListBox+ScrollContentStackPanel] TryGetLocalRenderTransform: composed transform, result={Result}", result);
            return result;
        }

        private ScrollViewer? FindAncestorScrollViewer()
        {
            Log.Debug("[ListBox+ScrollContentStackPanel] FindAncestorScrollViewer called");
            for (var current = VisualParent ?? LogicalParent; current != null; current = current.VisualParent ?? current.LogicalParent)
            {
                if (current is ScrollViewer viewer)
                {
                    Log.Debug("[ListBox+ScrollContentStackPanel] FindAncestorScrollViewer: found ScrollViewer");
                    return viewer;
                }
            }

            Log.Debug("[ListBox+ScrollContentStackPanel] FindAncestorScrollViewer: no ScrollViewer found, returning null");
            return null;
        }
    }
}
