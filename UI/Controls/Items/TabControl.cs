using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class TabControl : Selector
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TabControl>();

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(TabControl),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(TabControl),
            new FrameworkPropertyMetadata(new Color(20, 20, 20), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HeaderBackgroundProperty =
        DependencyProperty.Register(
            nameof(HeaderBackground),
            typeof(Color),
            typeof(TabControl),
            new FrameworkPropertyMetadata(new Color(42, 42, 42), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedHeaderBackgroundProperty =
        DependencyProperty.Register(
            nameof(SelectedHeaderBackground),
            typeof(Color),
            typeof(TabControl),
            new FrameworkPropertyMetadata(new Color(71, 102, 145), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(TabControl),
            new FrameworkPropertyMetadata(new Color(95, 95, 95), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(Thickness),
            typeof(TabControl),
            new FrameworkPropertyMetadata(
                new Thickness(1f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is Thickness thickness
                    ? new Thickness(
                        MathF.Max(0f, thickness.Left),
                        MathF.Max(0f, thickness.Top),
                        MathF.Max(0f, thickness.Right),
                        MathF.Max(0f, thickness.Bottom))
                    : Thickness.Empty));

    public static readonly DependencyProperty HeaderPaddingProperty =
        DependencyProperty.Register(
            nameof(HeaderPadding),
            typeof(Thickness),
            typeof(TabControl),
            new FrameworkPropertyMetadata(new Thickness(10f, 6f, 10f, 6f), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly List<HeaderSlot> _headerSlots = new();

    protected override bool IncludeGeneratedChildrenInVisualTree => false;

    public TabControl()
    {
        Log.Debug("[TabControl] Constructor entry");
        AddHandler<MouseRoutedEventArgs>(UIElement.MouseDownEvent, OnMouseDownSelectTab);
        Log.Debug("[TabControl] Constructor exit - registered MouseDown handler");
    }

    public new Color Foreground
    {
        get
        {
            Log.Debug("[TabControl] Foreground.Get entry");
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[TabControl] Foreground.Get exit, value={Foreground}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabControl] Foreground.Set entry, value={Foreground}", value);
            SetValue(ForegroundProperty, value);
            Log.Debug("[TabControl] Foreground.Set exit");
        }
    }

    public new Color Background
    {
        get
        {
            Log.Debug("[TabControl] Background.Get entry");
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[TabControl] Background.Get exit, value={Background}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabControl] Background.Set entry, value={Background}", value);
            SetValue(BackgroundProperty, value);
            Log.Debug("[TabControl] Background.Set exit");
        }
    }

    public Color HeaderBackground
    {
        get
        {
            Log.Debug("[TabControl] HeaderBackground.Get entry");
            var value = GetValue<Color>(HeaderBackgroundProperty);
            Log.Debug("[TabControl] HeaderBackground.Get exit, value={HeaderBackground}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabControl] HeaderBackground.Set entry, value={HeaderBackground}", value);
            SetValue(HeaderBackgroundProperty, value);
            Log.Debug("[TabControl] HeaderBackground.Set exit");
        }
    }

    public Color SelectedHeaderBackground
    {
        get
        {
            Log.Debug("[TabControl] SelectedHeaderBackground.Get entry");
            var value = GetValue<Color>(SelectedHeaderBackgroundProperty);
            Log.Debug("[TabControl] SelectedHeaderBackground.Get exit, value={SelectedHeaderBackground}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabControl] SelectedHeaderBackground.Set entry, value={SelectedHeaderBackground}", value);
            SetValue(SelectedHeaderBackgroundProperty, value);
            Log.Debug("[TabControl] SelectedHeaderBackground.Set exit");
        }
    }

    public new Color BorderBrush
    {
        get
        {
            Log.Debug("[TabControl] BorderBrush.Get entry");
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[TabControl] BorderBrush.Get exit, value={BorderBrush}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabControl] BorderBrush.Set entry, value={BorderBrush}", value);
            SetValue(BorderBrushProperty, value);
            Log.Debug("[TabControl] BorderBrush.Set exit");
        }
    }

    public new Thickness BorderThickness
    {
        get
        {
            Log.Debug("[TabControl] BorderThickness.Get entry");
            var value = GetValue<Thickness>(BorderThicknessProperty);
            Log.Debug("[TabControl] BorderThickness.Get exit, value={BorderThickness}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabControl] BorderThickness.Set entry, value={BorderThickness}", value);
            SetValue(BorderThicknessProperty, value);
            Log.Debug("[TabControl] BorderThickness.Set exit");
        }
    }

    public Thickness HeaderPadding
    {
        get
        {
            Log.Debug("[TabControl] HeaderPadding.Get entry");
            var value = GetValue<Thickness>(HeaderPaddingProperty);
            Log.Debug("[TabControl] HeaderPadding.Get exit, value={HeaderPadding}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabControl] HeaderPadding.Set entry, value={HeaderPadding}", value);
            SetValue(HeaderPaddingProperty, value);
            Log.Debug("[TabControl] HeaderPadding.Set exit");
        }
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[TabControl] GetVisualChildren entry");
        foreach (var child in base.GetVisualChildren())
        {
            Log.Debug("[TabControl] GetVisualChildren yielding child of type {ChildType}", child?.GetType().Name ?? "null");
            yield return child;
        }

        if (SelectedItem is TabItem selected)
        {
            Log.Debug("[TabControl] GetVisualChildren yielding selected TabItem as visual child, header={Header}", selected.Header?.ToString() ?? "null");
            yield return selected;
        }
        Log.Debug("[TabControl] GetVisualChildren exit");
    }

    internal override int GetVisualChildCountForTraversal()
    {
        Log.Debug("[TabControl] GetVisualChildCountForTraversal entry");
        var baseCount = base.GetVisualChildCountForTraversal();
        var result = baseCount + (SelectedItem is TabItem ? 1 : 0);
        Log.Debug("[TabControl] GetVisualChildCountForTraversal exit, baseCount={BaseCount}, result={Result}", baseCount, result);
        return result;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[TabControl] GetVisualChildAtForTraversal entry, index={Index}", index);
        var baseCount = base.GetVisualChildCountForTraversal();
        if (index < baseCount)
        {
            Log.Debug("[TabControl] GetVisualChildAtForTraversal index {Index} is within base range, delegating to base", index);
            var result = base.GetVisualChildAtForTraversal(index);
            Log.Debug("[TabControl] GetVisualChildAtForTraversal exit, returning child of type {ChildType}", result?.GetType().Name ?? "null");
            return result;
        }

        if (index == baseCount && SelectedItem is TabItem selected)
        {
            Log.Debug("[TabControl] GetVisualChildAtForTraversal index {Index} equals baseCount, returning selected TabItem, header={Header}", index, selected.Header?.ToString() ?? "null");
            Log.Debug("[TabControl] GetVisualChildAtForTraversal exit, returning selected TabItem");
            return selected;
        }

        Log.Warning("[TabControl] GetVisualChildAtForTraversal index {Index} is out of range (baseCount={BaseCount}), throwing ArgumentOutOfRangeException", index, baseCount);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[TabControl] GetLogicalChildren entry");
        foreach (var child in base.GetLogicalChildren())
        {
            Log.Debug("[TabControl] GetLogicalChildren yielding child of type {ChildType}", child?.GetType().Name ?? "null");
            yield return child;
        }

        if (SelectedItem is TabItem selected)
        {
            Log.Debug("[TabControl] GetLogicalChildren yielding selected TabItem as logical child, header={Header}", selected.Header?.ToString() ?? "null");
            yield return selected;
        }
        Log.Debug("[TabControl] GetLogicalChildren exit");
    }

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        Log.Debug("[TabControl] IsItemItsOwnContainerOverride entry, item={ItemType}", item?.GetType().Name ?? "null");
        var result = item is TabItem;
        Log.Debug("[TabControl] IsItemItsOwnContainerOverride exit, result={Result}", result);
        return result;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[TabControl] CreateContainerForItemOverride entry, item={Item}", item?.ToString() ?? "null");
        var header = item?.ToString() ?? string.Empty;
        var result = new TabItem { Header = header };
        Log.Debug("[TabControl] CreateContainerForItemOverride exit, created TabItem with header={Header}", header);
        return result;
    }

    protected override void OnItemsChanged()
    {
        Log.Debug("[TabControl] OnItemsChanged entry");
        base.OnItemsChanged();
        Log.Debug("[TabControl] OnItemsChanged after base call, ItemContainers.Count={ItemContainerCount}, SelectedIndex={SelectedIndex}", ItemContainers.Count, SelectedIndex);

        if (ItemContainers.Count > 0 && SelectedIndex < 0)
        {
            Log.Debug("[TabControl] OnItemsChanged items present but no selection, auto-selecting index 0");
            SetSelectedIndexInternal(0);
            Log.Debug("[TabControl] OnItemsChanged auto-selected index 0");
        }
        Log.Debug("[TabControl] OnItemsChanged exit");
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs args)
    {
        Log.Debug("[TabControl] OnSelectionChanged entry, args={Args}", args);
        base.OnSelectionChanged(args);
        Log.Debug("[TabControl] OnSelectionChanged after base call, iterating ItemContainers");

        foreach (var item in ItemContainers)
        {
            if (item is TabItem tab)
            {
                var wasSelected = tab.IsSelected;
                tab.IsSelected = ReferenceEquals(tab, SelectedItem);
                Log.Debug("[TabControl] OnSelectionChanged updated TabItem IsSelected={IsSelected}, header={Header}", tab.IsSelected, tab.Header?.ToString() ?? "null");
            }
            else
            {
                Log.Debug("[TabControl] OnSelectionChanged skipping non-TabItem container of type {ItemType}", item?.GetType().Name ?? "null");
            }
        }

        Log.Debug("[TabControl] OnSelectionChanged invalidating measure and arrange");
        InvalidateMeasure();
        InvalidateArrange();
        Log.Debug("[TabControl] OnSelectionChanged exit");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[TabControl] MeasureOverride entry, availableSize={AvailableSizeX},{AvailableSizeY}", availableSize.X, availableSize.Y);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[TabControl] MeasureOverride after base, desired={DesiredX},{DesiredY}", desired.X, desired.Y);

        var headerHeight = GetHeaderHeight();
        Log.Debug("[TabControl] MeasureOverride headerHeight={HeaderHeight}", headerHeight);

        var totalHeaderWidth = 0f;
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is not TabItem tab)
            {
                Log.Debug("[TabControl] MeasureOverride skipping non-TabItem at index {Index}", i);
                continue;
            }

            var headerWidth = MeasureHeaderWidth(tab);
            Log.Debug("[TabControl] MeasureOverride tab at index {Index} headerWidth={HeaderWidth}, header={Header}", i, headerWidth, tab.Header?.ToString() ?? "null");
            totalHeaderWidth += headerWidth;
        }

        Log.Debug("[TabControl] MeasureOverride totalHeaderWidth={TotalHeaderWidth}", totalHeaderWidth);
        desired.X = MathF.Max(desired.X, totalHeaderWidth);
        desired.Y = MathF.Max(desired.Y, headerHeight);
        Log.Debug("[TabControl] MeasureOverride after header adjustment, desired={DesiredX},{DesiredY}", desired.X, desired.Y);

        if (SelectedItem is TabItem selected && selected is FrameworkElement selectedElement)
        {
            var border = BorderThickness;
            Log.Debug("[TabControl] MeasureOverride measuring selected TabItem content, border={Border}", border);
            selectedElement.Measure(new Vector2(
                MathF.Max(0f, availableSize.X - border.Horizontal),
                MathF.Max(0f, availableSize.Y - headerHeight - border.Vertical)));
            desired.X = MathF.Max(desired.X, selectedElement.DesiredSize.X);
            desired.Y = MathF.Max(desired.Y, headerHeight + selectedElement.DesiredSize.Y + border.Vertical);
            Log.Debug("[TabControl] MeasureOverride after content measure, desired={DesiredX},{DesiredY}", desired.X, desired.Y);
        }

        Log.Debug("[TabControl] MeasureOverride exit, returning {DesiredX},{DesiredY}", desired.X, desired.Y);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[TabControl] ArrangeOverride entry, finalSize={FinalSizeX},{FinalSizeY}", finalSize.X, finalSize.Y);
        base.ArrangeOverride(finalSize);

        Log.Debug("[TabControl] ArrangeOverride clearing header slots");
        _headerSlots.Clear();

        var headerHeight = GetHeaderHeight();
        var currentX = LayoutSlot.X;
        Log.Debug("[TabControl] ArrangeOverride headerHeight={HeaderHeight}, currentX={CurrentX}", headerHeight, currentX);

        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is not TabItem tab)
            {
                Log.Debug("[TabControl] ArrangeOverride skipping non-TabItem at index {Index}", i);
                continue;
            }

            var width = MeasureHeaderWidth(tab);
            var slot = new LayoutRect(currentX, LayoutSlot.Y, width, headerHeight);
            _headerSlots.Add(new HeaderSlot(i, slot, tab));
            Log.Debug("[TabControl] ArrangeOverride added HeaderSlot at index {Index}, width={Width}, rect={Rect}", i, width, slot);
            currentX += width;
        }

        if (SelectedItem is TabItem selected && selected is FrameworkElement selectedElement)
        {
            var border = BorderThickness;
            Log.Debug("[TabControl] ArrangeOverride arranging selected TabItem content, border={Border}", border);
            selectedElement.Arrange(new LayoutRect(
                LayoutSlot.X + border.Left,
                LayoutSlot.Y + headerHeight,
                MathF.Max(0f, finalSize.X - border.Horizontal),
                MathF.Max(0f, finalSize.Y - headerHeight - border.Bottom)));
            Log.Debug("[TabControl] ArrangeOverride selected TabItem content arranged");
        }

        Log.Debug("[TabControl] ArrangeOverride exit, returning finalSize={FinalSizeX},{FinalSizeY}", finalSize.X, finalSize.Y);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[TabControl] OnRender entry");
        var slot = LayoutSlot;
        Log.Debug("[TabControl] OnRender drawing background, slot={Slot}, background={Background}, opacity={Opacity}", slot, Background, Opacity);
        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);

        for (var i = 0; i < _headerSlots.Count; i++)
        {
            var header = _headerSlots[i];
            Log.Debug("[TabControl] OnRender processing header slot {Index}, header={Header}", i, header.Item.Header?.ToString() ?? "null");

            var headerBackgroundSource = header.Item.GetValueSource(Control.BackgroundProperty);
            var color = headerBackgroundSource == DependencyPropertyValueSource.Default
                ? (header.Index == SelectedIndex ? SelectedHeaderBackground : HeaderBackground)
                : header.Item.Background;
            Log.Debug("[TabControl] OnRender header {Index} backgroundSource={BackgroundSource}, color={Color}, isSelected={IsSelected}",
                i, headerBackgroundSource, color, header.Index == SelectedIndex);
            UiDrawing.DrawFilledRect(spriteBatch, header.Rect, color, Opacity);

            var headerBorderSource = header.Item.GetValueSource(Control.BorderBrushProperty);
            var borderBrush = headerBorderSource == DependencyPropertyValueSource.Default
                ? BorderBrush
                : header.Item.BorderBrush;
            Log.Debug("[TabControl] OnRender header {Index} borderSource={BorderSource}, borderBrush={BorderBrush}", i, headerBorderSource, borderBrush);
            UiDrawing.DrawRectStroke(spriteBatch, header.Rect, 1f, borderBrush, Opacity);

            var text = header.Item.Header;
            if (string.IsNullOrEmpty(text))
            {
                Log.Debug("[TabControl] OnRender header {Index} skipping text render - empty header", i);
                continue;
            }

            Log.Debug("[TabControl] OnRender header {Index} drawing text '{Text}'", i, text);
            var textColorSource = header.Item.GetValueSource(Control.ForegroundProperty);
            var textColor = textColorSource == DependencyPropertyValueSource.Default
                ? Foreground
                : header.Item.Foreground;
            Log.Debug("[TabControl] OnRender header {Index} textColorSource={TextColorSource}, textColor={TextColor}", i, textColorSource, textColor);

            var textWidth = UiTextRenderer.MeasureWidth(this, text, FontSize);
            var x = header.Rect.X + ((header.Rect.Width - textWidth) / 2f);
            var y = header.Rect.Y + ((header.Rect.Height - UiTextRenderer.GetLineHeight(this, FontSize)) / 2f);
            UiTextRenderer.DrawString(spriteBatch, this, text, new Vector2(x, y), textColor * Opacity, FontSize, opaqueBackground: true);
        }

        var border = BorderThickness;
        Log.Debug("[TabControl] OnRender drawing border, borderThickness={BorderThickness}", border);
        if (border.Left > 0f)
        {
            Log.Debug("[TabControl] OnRender drawing left border");
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y, border.Left, slot.Height), BorderBrush, Opacity);
        }

        if (border.Top > 0f)
        {
            Log.Debug("[TabControl] OnRender drawing top border");
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y, slot.Width, border.Top), BorderBrush, Opacity);
        }

        if (border.Right > 0f)
        {
            Log.Debug("[TabControl] OnRender drawing right border");
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X + slot.Width - border.Right, slot.Y, border.Right, slot.Height), BorderBrush, Opacity);
        }

        if (border.Bottom > 0f)
        {
            Log.Debug("[TabControl] OnRender drawing bottom border");
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y + slot.Height - border.Bottom, slot.Width, border.Bottom), BorderBrush, Opacity);
        }

        Log.Debug("[TabControl] OnRender exit");
    }

    private float GetHeaderHeight()
    {
        Log.Debug("[TabControl] GetHeaderHeight entry");
        var padding = HeaderPadding;
        var textHeight = UiTextRenderer.GetLineHeight(this, FontSize);
        var result = padding.Vertical + textHeight;
        Log.Debug("[TabControl] GetHeaderHeight exit, padding={Padding}, textHeight={TextHeight}, result={Result}", padding.Vertical, textHeight, result);
        return result;
    }

    private float MeasureHeaderWidth(TabItem item)
    {
        Log.Debug("[TabControl] MeasureHeaderWidth entry, header={Header}", item.Header?.ToString() ?? "null");
        var padding = HeaderPadding;
        var textWidth = 26f;
        if (!string.IsNullOrEmpty(item.Header))
        {
            textWidth = UiTextRenderer.MeasureWidth(this, item.Header, FontSize);
            Log.Debug("[TabControl] MeasureHeaderWidth measured text width={TextWidth}", textWidth);
        }
        else
        {
            Log.Debug("[TabControl] MeasureHeaderWidth using default text width=26");
        }

        var result = MathF.Max(36f, padding.Horizontal + textWidth);
        Log.Debug("[TabControl] MeasureHeaderWidth exit, padding.Horizontal={PaddingHorizontal}, textWidth={TextWidth}, result={Result}", padding.Horizontal, textWidth, result);
        return result;
    }

    private static bool Contains(LayoutRect rect, Vector2 point)
    {
        var result = point.X >= rect.X && point.X < rect.X + rect.Width &&
               point.Y >= rect.Y && point.Y < rect.Y + rect.Height;
        Log.Debug("[TabControl] Contains exit, rect={Rect}, point={Point}, result={Result}", rect, point, result);
        return result;
    }

    private void OnMouseDownSelectTab(object? sender, MouseRoutedEventArgs args)
    {
        Log.Debug("[TabControl] OnMouseDownSelectTab entry, sender={Sender}, button={Button}", sender?.GetType().Name ?? "null", args.Button);
        _ = sender;
        if (!IsEnabled)
        {
            Log.Debug("[TabControl] OnMouseDownSelectTab early exit - control is disabled");
            return;
        }

        if (args.Button != MouseButton.Left)
        {
            Log.Debug("[TabControl] OnMouseDownSelectTab early exit - button is not left (button={Button})", args.Button);
            return;
        }

        if (!TryGetHeaderIndexAtPoint(args.Position, out var clickedIndex))
        {
            Log.Debug("[TabControl] OnMouseDownSelectTab no header at click position {Position}", args.Position);
            return;
        }

        Log.Debug("[TabControl] OnMouseDownSelectTab found header at index {ClickedIndex}, current SelectedIndex={SelectedIndex}", clickedIndex, SelectedIndex);
        if (clickedIndex != SelectedIndex)
        {
            Log.Debug("[TabControl] OnMouseDownSelectTab changing selection from {OldIndex} to {NewIndex}", SelectedIndex, clickedIndex);
            SetSelectedIndexInternal(clickedIndex);
            Log.Debug("[TabControl] OnMouseDownSelectTab selection changed");
        }
        else
        {
            Log.Debug("[TabControl] OnMouseDownSelectTab clicked index equals current selection, no change");
        }
        Log.Debug("[TabControl] OnMouseDownSelectTab exit");
    }

    private bool TryGetHeaderIndexAtPoint(Vector2 pointerPosition, out int headerIndex)
    {
        Log.Debug("[TabControl] TryGetHeaderIndexAtPoint entry, pointerPosition={PointerPosition}", pointerPosition);
        for (var i = 0; i < _headerSlots.Count; i++)
        {
            Log.Debug("[TabControl] TryGetHeaderIndexAtPoint checking slot {Index}, rect={Rect}", i, _headerSlots[i].Rect);
            if (Contains(_headerSlots[i].Rect, pointerPosition))
            {
                headerIndex = _headerSlots[i].Index;
                Log.Debug("[TabControl] TryGetHeaderIndexAtPoint found match at index {Index}, headerIndex={HeaderIndex}", i, headerIndex);
                return true;
            }
        }

        headerIndex = -1;
        Log.Debug("[TabControl] TryGetHeaderIndexAtPoint no header found at position, headerIndex={HeaderIndex}", headerIndex);
        return false;
    }

    private readonly struct HeaderSlot
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(HeaderSlot));

        public HeaderSlot(int index, LayoutRect rect, TabItem item)
        {
            Log.Debug("[TabControl+HeaderSlot] Constructor entry, index={Index}, rect={Rect}, item header={Header}", index, rect, item.Header?.ToString() ?? "null");
            Index = index;
            Rect = rect;
            Item = item;
            Log.Debug("[TabControl+HeaderSlot] Constructor exit");
        }

        public int Index { get; }

        public LayoutRect Rect { get; }

        public TabItem Item { get; }
    }
}
