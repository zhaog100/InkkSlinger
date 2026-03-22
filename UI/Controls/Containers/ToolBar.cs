using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ToolBar : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ToolBar>();

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(ToolBar),
            new FrameworkPropertyMetadata(new Color(21, 31, 45), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(ToolBar),
            new FrameworkPropertyMetadata(new Color(72, 103, 136), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(ToolBar),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) =>
                {
                    var result = value is float v && v >= 0f ? v : 0f;
                    if (value is float f && f < 0f)
                    {
                        Log.Warning("[ToolBar] BorderThickness coerced to 0f from negative value {OriginalValue}", f);
                    }
                    return result;
                }));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(ToolBar),
            new FrameworkPropertyMetadata(
                new Thickness(4f, 2f, 4f, 2f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemSpacingProperty =
        DependencyProperty.Register(
            nameof(ItemSpacing),
            typeof(float),
            typeof(ToolBar),
            new FrameworkPropertyMetadata(
                2f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                coerceValueCallback: static (_, value) =>
                {
                    var result = value is float v && v >= 0f ? v : 0f;
                    if (value is float f && f < 0f)
                    {
                        Log.Warning("[ToolBar] ItemSpacing coerced to 0f from negative value {OriginalValue}", f);
                    }
                    return result;
                }));

    public static readonly DependencyProperty OverflowButtonTextProperty =
        DependencyProperty.Register(
            nameof(OverflowButtonText),
            typeof(string),
            typeof(ToolBar),
            new FrameworkPropertyMetadata("...", FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsOverflowOpenProperty =
        DependencyProperty.Register(
            nameof(IsOverflowOpen),
            typeof(bool),
            typeof(ToolBar),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is ToolBar toolBar)
                    {
                        toolBar.OnIsOverflowOpenChanged(args.NewValue is bool value && value);
                    }
                }));

    private readonly Button _overflowButton;
    private readonly ToolBarOverflowPanel _overflowPanel;
    private int _visibleItemCount;
    private int _overflowItemCount;
    private LayoutRect _overflowPanelRect;
    private Panel? _hostPanel;

    public ToolBar()
    {
        Log.Debug("[ToolBar] ToolBarctor called");
        _overflowButton = new Button
        {
            Content = OverflowButtonText,
            MinWidth = 24f,
            Padding = new Thickness(6f, 4f, 6f, 4f)
        };
        _overflowButton.Click += (_, _) =>
        {
            Log.Debug("[ToolBar] Overflow button clicked, toggling IsOverflowOpen from {OldValue} to {NewValue}", IsOverflowOpen, !IsOverflowOpen);
            IsOverflowOpen = !IsOverflowOpen;
        };
        _overflowButton.SetVisualParent(this);
        _overflowButton.SetLogicalParent(this);

        _overflowPanel = new ToolBarOverflowPanel
        {
            IsVisible = false
        };
        _overflowPanel.SetVisualParent(this);
        _overflowPanel.SetLogicalParent(this);
        Log.Debug("[ToolBar] ToolBar initialization complete with ItemSpacing={ItemSpacing}, OverflowButtonText={OverflowButtonText}", ItemSpacing, OverflowButtonText);
    }

    public new Color Background
    {
        get
        {
            Log.Debug("[ToolBar] Background getter returning {Background}", GetValue<Color>(BackgroundProperty));
            return GetValue<Color>(BackgroundProperty);
        }
        set
        {
            Log.Debug("[ToolBar] Background setter called with {Background}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            Log.Debug("[ToolBar] BorderBrush getter returning {BorderBrush}", GetValue<Color>(BorderBrushProperty));
            return GetValue<Color>(BorderBrushProperty);
        }
        set
        {
            Log.Debug("[ToolBar] BorderBrush setter called with {BorderBrush}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get
        {
            Log.Debug("[ToolBar] BorderThickness getter returning {BorderThickness}", GetValue<float>(BorderThicknessProperty));
            return GetValue<float>(BorderThicknessProperty);
        }
        set
        {
            Log.Debug("[ToolBar] BorderThickness setter called with {BorderThickness}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Thickness Padding
    {
        get
        {
            Log.Debug("[ToolBar] Padding getter returning {Padding}", GetValue<Thickness>(PaddingProperty));
            return GetValue<Thickness>(PaddingProperty);
        }
        set
        {
            Log.Debug("[ToolBar] Padding setter called with {Padding}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public float ItemSpacing
    {
        get
        {
            Log.Debug("[ToolBar] ItemSpacing getter returning {ItemSpacing}", GetValue<float>(ItemSpacingProperty));
            return GetValue<float>(ItemSpacingProperty);
        }
        set
        {
            Log.Debug("[ToolBar] ItemSpacing setter called with {ItemSpacing}", value);
            SetValue(ItemSpacingProperty, value);
        }
    }

    public string OverflowButtonText
    {
        get
        {
            var value = GetValue<string>(OverflowButtonTextProperty) ?? "...";
            Log.Debug("[ToolBar] OverflowButtonText getter returning {OverflowButtonText}", value);
            return value;
        }
        set
        {
            Log.Debug("[ToolBar] OverflowButtonText setter called with {OverflowButtonText}", value);
            SetValue(OverflowButtonTextProperty, value);
        }
    }

    public bool IsOverflowOpen
    {
        get
        {
            Log.Debug("[ToolBar] IsOverflowOpen getter returning {IsOverflowOpen}", GetValue<bool>(IsOverflowOpenProperty));
            return GetValue<bool>(IsOverflowOpenProperty);
        }
        set
        {
            Log.Debug("[ToolBar] IsOverflowOpen setter called with {IsOverflowOpen}", value);
            SetValue(IsOverflowOpenProperty, value);
        }
    }

    protected internal int VisibleItemCountForTesting => _visibleItemCount;
    protected internal int OverflowItemCountForTesting => _overflowItemCount;
    protected internal Button OverflowButtonForTesting => _overflowButton;

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[ToolBar] GetVisualChildren called");
        foreach (var child in base.GetVisualChildren())
        {
            yield return child;
        }

        yield return _overflowButton;
        yield return _overflowPanel;
        Log.Debug("[ToolBar] GetVisualChildren returning 3 children (base + overflowButton + overflowPanel)");
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var baseCount = base.GetVisualChildCountForTraversal();
        var total = baseCount + 2;
        Log.Debug("[ToolBar] GetVisualChildCountForTraversal returning {Total} (base={BaseCount} + 2)", total, baseCount);
        return total;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[ToolBar] GetVisualChildAtForTraversal called with index={Index}", index);
        var baseCount = base.GetVisualChildCountForTraversal();
        if (index < baseCount)
        {
            var child = base.GetVisualChildAtForTraversal(index);
            Log.Debug("[ToolBar] GetVisualChildAtForTraversal returning base child at index {Index}", index);
            return child;
        }

        UIElement result = (index - baseCount) switch
        {
            0 => _overflowButton,
            1 => _overflowPanel,
            _ => throw new ArgumentOutOfRangeException(nameof(index))
        };
        Log.Debug("[ToolBar] GetVisualChildAtForTraversal returning {ChildType} for index {Index}", result.GetType().Name, index);
        return result;
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[ToolBar] GetLogicalChildren called");
        foreach (var child in base.GetLogicalChildren())
        {
            yield return child;
        }

        yield return _overflowButton;
        yield return _overflowPanel;
        Log.Debug("[ToolBar] GetLogicalChildren returning 3 children (base + overflowButton + overflowPanel)");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ToolBar] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var items = GetToolbarItems();
        var padding = Padding;
        var border = BorderThickness;
        var innerWidth = MathF.Max(0f, availableSize.X - (border * 2f) - padding.Horizontal);
        var innerHeight = MathF.Max(0f, availableSize.Y - (border * 2f) - padding.Vertical);

        Log.Debug("[ToolBar] MeasureOverride inner dimensions: innerWidth={InnerWidth}, innerHeight={InnerHeight}, padding={Padding}, border={Border}", innerWidth, innerHeight, padding, border);

        var itemWidths = new float[items.Count];
        var itemHeights = new float[items.Count];
        var maxItemHeight = 0f;

        for (var i = 0; i < items.Count; i++)
        {
            items[i].Measure(new Vector2(innerWidth, innerHeight));
            itemWidths[i] = items[i].DesiredSize.X;
            itemHeights[i] = items[i].DesiredSize.Y;
            maxItemHeight = MathF.Max(maxItemHeight, itemHeights[i]);
            Log.Debug("[ToolBar] MeasureOverride measured item {Index}: desiredSize={DesiredSize}", i, items[i].DesiredSize);
        }

        _overflowButton.Content = OverflowButtonText;
        _overflowButton.Measure(new Vector2(innerWidth, innerHeight));
        var overflowButtonWidth = _overflowButton.DesiredSize.X;
        var overflowButtonHeight = _overflowButton.DesiredSize.Y;

        var canConstrain = !float.IsInfinity(innerWidth);
        _visibleItemCount = items.Count;
        Log.Debug("[ToolBar] MeasureOverride canConstrain={CanConstrain}, initial _visibleItemCount={VisibleItemCount}", canConstrain, _visibleItemCount);

        if (canConstrain)
        {
            _visibleItemCount = CalculateVisibleItems(itemWidths, innerWidth, overflowButtonWidth);
            Log.Debug("[ToolBar] MeasureOverride after CalculateVisibleItems: _visibleItemCount={VisibleItemCount}", _visibleItemCount);
        }

        _overflowItemCount = items.Count - _visibleItemCount;
        Log.Debug("[ToolBar] MeasureOverride _overflowItemCount={OverflowItemCount}", _overflowItemCount);

        var mainWidth = CalculateWidth(itemWidths, _visibleItemCount);
        if (_overflowItemCount > 0)
        {
            if (_visibleItemCount > 0)
            {
                mainWidth += ItemSpacing;
                Log.Debug("[ToolBar] MeasureOverride added ItemSpacing to mainWidth, new mainWidth={MainWidth}", mainWidth);
            }

            mainWidth += overflowButtonWidth;
            Log.Debug("[ToolBar] MeasureOverride added overflowButtonWidth to mainWidth, new mainWidth={MainWidth}", mainWidth);
        }

        var rowHeight = MathF.Max(maxItemHeight, overflowButtonHeight);
        Log.Debug("[ToolBar] MeasureOverride rowHeight={RowHeight} (maxItemHeight={MaxItemHeight}, overflowButtonHeight={OverflowButtonHeight})", rowHeight, maxItemHeight, overflowButtonHeight);

        var overflowWidth = 0f;
        var overflowHeight = 0f;
        if (_overflowItemCount > 0 && IsOverflowOpen)
        {
            Log.Debug("[ToolBar] MeasureOverride calculating overflow panel dimensions for {_OverflowItemCount} items", _overflowItemCount);
            for (var i = _visibleItemCount; i < items.Count; i++)
            {
                overflowWidth = MathF.Max(overflowWidth, itemWidths[i]);
                overflowHeight += itemHeights[i];
                if (i < items.Count - 1)
                {
                    overflowHeight += ItemSpacing;
                }
                Log.Debug("[ToolBar] MeasureOverride overflow item {Index}: itemWidth={ItemWidth}, itemHeight={ItemHeight}, cumulative overflowHeight={OverflowHeight}", i, itemWidths[i], itemHeights[i], overflowHeight);
            }

            overflowWidth = MathF.Max(overflowWidth + (padding.Horizontal * 0.5f), 80f);
            Log.Debug("[ToolBar] MeasureOverride final overflow dimensions: overflowWidth={OverflowWidth}, overflowHeight={OverflowHeight}", overflowWidth, overflowHeight);
        }

        _overflowPanel.Measure(new Vector2(overflowWidth, overflowHeight));

        var desiredWidth = mainWidth + (border * 2f) + padding.Horizontal;
        var desiredHeight = rowHeight + (border * 2f) + padding.Vertical;
        if (_overflowItemCount > 0 && IsOverflowOpen)
        {
            desiredHeight += ItemSpacing + overflowHeight + (_overflowPanel.BorderThickness * 2f);
            Log.Debug("[ToolBar] MeasureOverride added overflow panel height, desiredHeight={DesiredHeight}", desiredHeight);
        }

        Log.Information("[ToolBar] MeasureOverride complete: desiredSize={DesiredSize}, visibleItems={VisibleItems}, overflowItems={OverflowItems}", new Vector2(desiredWidth, desiredHeight), _visibleItemCount, _overflowItemCount);
        return new Vector2(desiredWidth, desiredHeight);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ToolBar] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        var items = GetToolbarItems();
        var padding = Padding;
        var border = BorderThickness;
        var availableContentWidth = MathF.Max(0f, finalSize.X - (border * 2f) - padding.Horizontal);
        RecalculateVisibility(items, availableContentWidth);

        var contentX = LayoutSlot.X + border + padding.Left;
        var contentY = LayoutSlot.Y + border + padding.Top;
        var contentHeight = MathF.Max(0f, finalSize.Y - (border * 2f) - padding.Vertical);

        Log.Debug("[ToolBar] ArrangeOverride content area: contentX={ContentX}, contentY={ContentY}, contentHeight={ContentHeight}", contentX, contentY, contentHeight);

        var x = contentX;
        for (var i = 0; i < items.Count; i++)
        {
            var item = items[i];
            var isVisibleInMainRow = i < _visibleItemCount;
            if (!isVisibleInMainRow)
            {
                item.Arrange(new LayoutRect(0f, 0f, 0f, 0f));
                Log.Debug("[ToolBar] ArrangeOverride item {Index} hidden (overflow), arranged to zero rect", i);
                continue;
            }

            var width = item.DesiredSize.X;
            item.Arrange(new LayoutRect(x, contentY, width, contentHeight));
            x += width + ItemSpacing;
            Log.Debug("[ToolBar] ArrangeOverride item {Index} arranged at x={X}, width={Width}", i, x - width - ItemSpacing, width);
        }

        if (_overflowItemCount > 0)
        {
            var overflowButtonWidth = _overflowButton.DesiredSize.X;
            _overflowButton.IsVisible = true;
            _overflowButton.Arrange(new LayoutRect(x, contentY, overflowButtonWidth, contentHeight));
            Log.Debug("[ToolBar] ArrangeOverride overflow button visible, arranged at x={X}, width={Width}", x, overflowButtonWidth);
        }
        else
        {
            _overflowButton.IsVisible = false;
            _overflowButton.Arrange(new LayoutRect(0f, 0f, 0f, 0f));
            Log.Debug("[ToolBar] ArrangeOverride overflow button hidden");
        }

        if (_overflowItemCount > 0 && IsOverflowOpen)
        {
            Log.Debug("[ToolBar] ArrangeOverride arranging overflow panel");
            var panelX = contentX;
            var panelY = contentY + contentHeight + ItemSpacing;
            var panelWidth = MathF.Max(_overflowButton.LayoutSlot.X + _overflowButton.LayoutSlot.Width - contentX, 100f);
            var panelHeight = 0f;
            for (var i = _visibleItemCount; i < items.Count; i++)
            {
                panelHeight += items[i].DesiredSize.Y;
                if (i < items.Count - 1)
                {
                    panelHeight += ItemSpacing;
                }
            }

            panelHeight += _overflowPanel.BorderThickness * 2f;
            _overflowPanelRect = new LayoutRect(panelX, panelY, panelWidth, panelHeight);
            _overflowPanel.IsVisible = true;
            _overflowPanel.Arrange(_overflowPanelRect);

            var overflowY = panelY + _overflowPanel.BorderThickness;
            for (var i = _visibleItemCount; i < items.Count; i++)
            {
                var height = items[i].DesiredSize.Y;
                items[i].Arrange(new LayoutRect(panelX + _overflowPanel.BorderThickness, overflowY, panelWidth - (_overflowPanel.BorderThickness * 2f), height));
                overflowY += height + ItemSpacing;
                Log.Debug("[ToolBar] ArrangeOverride overflow item {Index} arranged at y={Y}, height={Height}", i, overflowY - height - ItemSpacing, height);
            }
        }
        else
        {
            _overflowPanel.IsVisible = false;
            _overflowPanel.Arrange(new LayoutRect(0f, 0f, 0f, 0f));
            Log.Debug("[ToolBar] ArrangeOverride overflow panel hidden");
        }

        Log.Information("[ToolBar] ArrangeOverride complete with finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[ToolBar] OnRender called with spriteBatch={SpriteBatch}, LayoutSlot={LayoutSlot}", spriteBatch, LayoutSlot);
        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);

        if (BorderThickness > 0f)
        {
            UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, BorderThickness, BorderBrush, Opacity);
            Log.Debug("[ToolBar] OnRender drew border stroke with thickness={BorderThickness}, brush={BorderBrush}", BorderThickness, BorderBrush);
        }
        else
        {
            Log.Debug("[ToolBar] OnRender skipped border stroke (BorderThickness=0)");
        }
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[ToolBar] OnVisualParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent, newParent);
        base.OnVisualParentChanged(oldParent, newParent);
        RefreshHostSubscriptions();
        Log.Debug("[ToolBar] OnVisualParentChanged complete, _hostPanel={HostPanel}", _hostPanel?.GetType().Name ?? "null");
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[ToolBar] OnLogicalParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent, newParent);
        base.OnLogicalParentChanged(oldParent, newParent);
        RefreshHostSubscriptions();
        Log.Debug("[ToolBar] OnLogicalParentChanged complete, _hostPanel={HostPanel}", _hostPanel?.GetType().Name ?? "null");
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[ToolBar] OnDependencyPropertyChanged called for property={Property}, oldValue={OldValue}, newValue={NewValue}", args.Property, args.OldValue, args.NewValue);
        base.OnDependencyPropertyChanged(args);

        if (args.Property == OverflowButtonTextProperty)
        {
            _overflowButton.Content = OverflowButtonText;
            Log.Debug("[ToolBar] OnDependencyPropertyChanged updated _overflowButton.Content to {Content}", OverflowButtonText);
        }
        else
        {
            Log.Debug("[ToolBar] OnDependencyPropertyChanged property {Property} not handled specially", args.Property);
        }
    }

    private void OnIsOverflowOpenChanged(bool isOpen)
    {
        Log.Debug("[ToolBar] OnIsOverflowOpenChanged called with isOpen={IsOpen}, _overflowItemCount={OverflowItemCount}", isOpen, _overflowItemCount);
        if (!isOpen)
        {
            Log.Debug("[ToolBar] OnIsOverflowOpenChanged early return: isOpen=false");
            return;
        }

        if (_overflowItemCount <= 0)
        {
            IsOverflowOpen = false;
            Log.Warning("[ToolBar] OnIsOverflowOpenChanged overflow closed: no overflow items (_overflowItemCount={OverflowItemCount})", _overflowItemCount);
        }
        else
        {
            Log.Information("[ToolBar] OnIsOverflowOpenChanged overflow opened with {_OverflowItemCount} items", _overflowItemCount);
        }
    }

    private IReadOnlyList<FrameworkElement> GetToolbarItems()
    {
        Log.Debug("[ToolBar] GetToolbarItems called");
        var result = new List<FrameworkElement>();
        foreach (var item in ItemContainers)
        {
            if (item is FrameworkElement element)
            {
                result.Add(element);
                Log.Debug("[ToolBar] GetToolbarItems added item: {ItemType}", item.GetType().Name);
            }
            else
            {
                Log.Debug("[ToolBar] GetToolbarItems skipped item (not FrameworkElement): {ItemType}", item.GetType().Name);
            }
        }

        Log.Debug("[ToolBar] GetToolbarItems returning {Count} items", result.Count);
        return result;
    }

    private int CalculateVisibleItems(IReadOnlyList<float> itemWidths, float innerWidth, float overflowButtonWidth)
    {
        Log.Debug("[ToolBar] CalculateVisibleItems called with itemCount={ItemCount}, innerWidth={InnerWidth}, overflowButtonWidth={OverflowButtonWidth}", itemWidths.Count, innerWidth, overflowButtonWidth);
        var visible = itemWidths.Count;
        while (visible > 0)
        {
            var width = CalculateWidth(itemWidths, visible);
            var total = width;
            if (visible < itemWidths.Count)
            {
                if (visible > 0)
                {
                    total += ItemSpacing;
                }

                total += overflowButtonWidth;
            }

            Log.Debug("[ToolBar] CalculateVisibleItems iteration: visible={Visible}, itemWidth={ItemWidth}, total={Total}, innerWidth={InnerWidth}", visible, width, total, innerWidth);
            if (total <= innerWidth)
            {
                Log.Debug("[ToolBar] CalculateVisibleItems returning visible={Visible}", visible);
                return visible;
            }

            visible--;
        }

        Log.Debug("[ToolBar] CalculateVisibleItems returning 0 (no items fit)");
        return 0;
    }

    private void RecalculateVisibility(IReadOnlyList<FrameworkElement> items, float innerWidth)
    {
        Log.Debug("[ToolBar] RecalculateVisibility called with itemCount={ItemCount}, innerWidth={InnerWidth}", items.Count, innerWidth);
        if (float.IsInfinity(innerWidth))
        {
            _visibleItemCount = items.Count;
            _overflowItemCount = 0;
            Log.Debug("[ToolBar] RecalculateVisibility early return: infinite innerWidth, _visibleItemCount={VisibleItemCount}, _overflowItemCount=0", _visibleItemCount);
            return;
        }

        var widths = new float[items.Count];
        for (var i = 0; i < items.Count; i++)
        {
            widths[i] = items[i].DesiredSize.X;
            Log.Debug("[ToolBar] RecalculateVisibility item {Index} width={Width}", i, widths[i]);
        }

        var overflowButtonWidth = _overflowButton.DesiredSize.X;
        _visibleItemCount = CalculateVisibleItems(widths, innerWidth, overflowButtonWidth);
        _overflowItemCount = items.Count - _visibleItemCount;
        Log.Debug("[ToolBar] RecalculateVisibility results: _visibleItemCount={VisibleItemCount}, _overflowItemCount={OverflowItemCount}", _visibleItemCount, _overflowItemCount);

        if (_overflowItemCount <= 0)
        {
            IsOverflowOpen = false;
            Log.Debug("[ToolBar] RecalculateVisibility closed overflow (no overflow items)");
        }
    }

    private float CalculateWidth(IReadOnlyList<float> itemWidths, int count)
    {
        Log.Debug("[ToolBar] CalculateWidth called with count={Count}", count);
        var width = 0f;
        for (var i = 0; i < count; i++)
        {
            if (i > 0)
            {
                width += ItemSpacing;
                Log.Debug("[ToolBar] CalculateWidth added ItemSpacing at index {Index}, width={Width}", i, width);
            }

            width += itemWidths[i];
            Log.Debug("[ToolBar] CalculateWidth added itemWidth[{Index}]={ItemWidth}, width={Width}", i, itemWidths[i], width);
        }

        Log.Debug("[ToolBar] CalculateWidth returning {Width}", width);
        return width;
    }

    private void RefreshHostSubscriptions()
    {
        Log.Debug("[ToolBar] RefreshHostSubscriptions called, current _hostPanel={HostPanel}", _hostPanel?.GetType().Name ?? "null");
        if (_hostPanel != null)
        {
            _hostPanel = null;
            Log.Debug("[ToolBar] RefreshHostSubscriptions cleared existing _hostPanel");
        }

        _hostPanel = FindHostPanel();
        Log.Debug("[ToolBar] RefreshHostSubscriptions found _hostPanel={HostPanel}", _hostPanel?.GetType().Name ?? "null");

        if (_hostPanel == null)
        {
            Log.Debug("[ToolBar] RefreshHostSubscriptions early return: no host panel found");
            return;
        }

        Log.Information("[ToolBar] RefreshHostSubscriptions complete, subscribed to host panel {PanelType}", _hostPanel.GetType().Name);
    }


    private Panel? FindHostPanel()
    {
        Log.Debug("[ToolBar] FindHostPanel called");
        for (var current = VisualParent ?? LogicalParent;
             current != null;
             current = current.VisualParent ?? current.LogicalParent)
        {
            Log.Debug("[ToolBar] FindHostPanel traversing {CurrentType}", current.GetType().Name);
            if (current is Panel panel)
            {
                Log.Debug("[ToolBar] FindHostPanel found panel: {PanelType}", panel.GetType().Name);
                return panel;
            }
        }

        Log.Debug("[ToolBar] FindHostPanel returning null (no host panel found)");
        return null;
    }

    private bool IsSelfOrDescendant(UIElement element)
    {
        Log.Debug("[ToolBar] IsSelfOrDescendant called with element={ElementType}", element.GetType().Name);
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (ReferenceEquals(current, this))
            {
                Log.Debug("[ToolBar] IsSelfOrDescendant returning true (found self in ancestor chain)");
                return true;
            }
        }

        Log.Debug("[ToolBar] IsSelfOrDescendant returning false (self not in ancestor chain)");
        return false;
    }
}
