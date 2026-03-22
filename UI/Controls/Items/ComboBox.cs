using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ComboBox : Selector
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ComboBox>();

    public static readonly DependencyProperty IsDropDownOpenProperty =
        DependencyProperty.Register(
            nameof(IsDropDownOpen),
            typeof(bool),
            typeof(ComboBox),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is ComboBox comboBox && args.NewValue is bool isOpen)
                    {
                        Log.Debug("[ComboBox] IsDropDownOpen changed to {IsOpen} via property callback", isOpen);
                        comboBox.OnIsDropDownOpenChanged(isOpen);
                    }
                }));

    public static readonly DependencyProperty MaxDropDownHeightProperty =
        DependencyProperty.Register(
            nameof(MaxDropDownHeight),
            typeof(float),
            typeof(ComboBox),
            new FrameworkPropertyMetadata(
                220f,
                FrameworkPropertyMetadataOptions.None,
                coerceValueCallback: static (_, value) =>
                {
                    if (value is float f && f >= 40f)
                    {
                        Log.Debug("[ComboBox] MaxDropDownHeight coerced to {MaxDropDownHeight}", f);
                        return f;
                    }
                    Log.Warning("[ComboBox] MaxDropDownHeight clamped from {Value} to 40f", value);
                    return 40f;
                }));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(ComboBox),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(ComboBox),
            new FrameworkPropertyMetadata(new Color(30, 30, 30), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(ComboBox),
            new FrameworkPropertyMetadata(new Color(128, 128, 128), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(ComboBox),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) =>
                {
                    if (value is float thickness && thickness >= 0f)
                    {
                        return thickness;
                    }
                    Log.Warning("[ComboBox] BorderThickness clamped from {Value} to 0f", value);
                    return 0f;
                }));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(ComboBox),
            new FrameworkPropertyMetadata(new Thickness(8f, 5f, 8f, 5f), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    private Popup? _dropDownPopup;
    private ListBox? _dropDownList;
    private bool _isSynchronizingDropDown;

    protected override bool IncludeGeneratedChildrenInVisualTree => false;

    public ComboBox()
    {
        Log.Debug("[ComboBox] ComboBox constructed");
    }

    public bool IsDropDownOpen
    {
        get => GetValue<bool>(IsDropDownOpenProperty);
        set
        {
            Log.Debug("[ComboBox] IsDropDownOpen setter called with {IsDropDownOpen}", value);
            SetValue(IsDropDownOpenProperty, value);
        }
    }

    public float MaxDropDownHeight
    {
        get => GetValue<float>(MaxDropDownHeightProperty);
        set
        {
            Log.Debug("[ComboBox] MaxDropDownHeight setter called with {MaxDropDownHeight}", value);
            SetValue(MaxDropDownHeightProperty, value);
        }
    }

    public new Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set
        {
            Log.Debug("[ComboBox] Foreground setter called with {Foreground}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set
        {
            Log.Debug("[ComboBox] Background setter called with {Background}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get => GetValue<Color>(BorderBrushProperty);
        set
        {
            Log.Debug("[ComboBox] BorderBrush setter called with {BorderBrush}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get => GetValue<float>(BorderThicknessProperty);
        set
        {
            Log.Debug("[ComboBox] BorderThickness setter called with {BorderThickness}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Thickness Padding
    {
        get => GetValue<Thickness>(PaddingProperty);
        set
        {
            Log.Debug("[ComboBox] Padding setter called with {Padding}", value);
            SetValue(PaddingProperty, value);
        }
    }

    protected internal ListBox? DropDownListForTesting => _dropDownList;
    protected internal bool IsDropDownPopupOpenForTesting => _dropDownPopup?.IsOpen ?? false;

    internal bool HandlePointerDownFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[ComboBox] HandlePointerDownFromInput called with pointerPosition={PointerPosition}", pointerPosition);

        if (!HitTest(pointerPosition))
        {
            Log.Debug("[ComboBox] HandlePointerDownFromInput early return: hit test failed for pointerPosition={PointerPosition}", pointerPosition);
            return false;
        }

        Log.Information("[ComboBox] HandlePointerDownFromInput toggling IsDropDownOpen from {OldValue} to {NewValue}", IsDropDownOpen, !IsDropDownOpen);
        IsDropDownOpen = !IsDropDownOpen;
        return true;
    }

    protected override void OnItemsChanged()
    {
        Log.Debug("[ComboBox] OnItemsChanged called");
        base.OnItemsChanged();
        Log.Debug("[ComboBox] OnItemsChanged calling RefreshDropDownItems");
        RefreshDropDownItems();
    }

    protected override void OnSelectionChanged(SelectionChangedEventArgs args)
    {
        Log.Debug("[ComboBox] OnSelectionChanged called with {AddedCount} added, {RemovedCount} removed", args.AddedItems.Count, args.RemovedItems.Count);
        base.OnSelectionChanged(args);

        Log.Debug("[ComboBox] OnSelectionChanged iterating {Count} ItemContainers", ItemContainers.Count);
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is ComboBoxItem comboBoxItem)
            {
                var wasSelected = comboBoxItem.IsSelected;
                comboBoxItem.IsSelected = i == SelectedIndex;
                Log.Debug("[ComboBox] OnSelectionChanged ComboBoxItem[{Index}] IsSelected changed from {WasSelected} to {IsSelected}", i, wasSelected, comboBoxItem.IsSelected);
            }
        }

        if (_dropDownList != null && !_isSynchronizingDropDown)
        {
            Log.Debug("[ComboBox] OnSelectionChanged syncing _dropDownList.SelectedIndex to {SelectedIndex}", SelectedIndex);
            _dropDownList.SelectedIndex = SelectedIndex;
        }
        else
        {
            Log.Debug("[ComboBox] OnSelectionChanged skipping dropdown sync: _dropDownList={DropDownListNull}, _isSynchronizingDropDown={IsSyncing}", _dropDownList == null, _isSynchronizingDropDown);
        }
    }

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        var result = item is ComboBoxItem;
        Log.Debug("[ComboBox] IsItemItsOwnContainerOverride called with item type {ItemType}, returning {Result}", item?.GetType().Name ?? "null", result);
        return result;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[ComboBox] CreateContainerForItemOverride called with item type {ItemType}", item?.GetType().Name ?? "null");
        var container = new ComboBoxItem();
        ConfigureContainerFromItem(container, item);
        Log.Debug("[ComboBox] CreateContainerForItemOverride returning new ComboBoxItem");
        return container;
    }

    protected override void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[ComboBox] PrepareContainerForItemOverride called with element type {ElementType}, item type {ItemType}, index={Index}", element?.GetType().Name ?? "null", item?.GetType().Name ?? "null", index);
        base.PrepareContainerForItemOverride(element, item, index);

        if (element is not ComboBoxItem comboBoxItem)
        {
            Log.Debug("[ComboBox] PrepareContainerForItemOverride early return: element is not ComboBoxItem");
            return;
        }

        if (!ReferenceEquals(comboBoxItem, item))
        {
            Log.Debug("[ComboBox] PrepareContainerForItemOverride calling ConfigureContainerFromItem for different item");
            ConfigureContainerFromItem(comboBoxItem, item);
        }
        else
        {
            Log.Debug("[ComboBox] PrepareContainerForItemOverride calling SyncContainerTypography for same item");
            SyncContainerTypography(comboBoxItem);
        }

        var wasSelected = comboBoxItem.IsSelected;
        comboBoxItem.IsSelected = index == SelectedIndex;
        Log.Debug("[ComboBox] PrepareContainerForItemOverride ComboBoxItem.IsSelected changed from {WasSelected} to {IsSelected} (index={Index}, SelectedIndex={SelectedIndex})", wasSelected, comboBoxItem.IsSelected, index, SelectedIndex);
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[ComboBox] OnDependencyPropertyChanged called for property {PropertyName}", args.Property.Name);
        base.OnDependencyPropertyChanged(args);

        if (args.Property == ItemContainerStyleProperty ||
            args.Property == ItemContainerStyleSelectorProperty ||
            args.Property == DisplayMemberPathProperty ||
            args.Property == ItemsPanelProperty ||
            args.Property == ItemStringFormatProperty ||
            args.Property == ForegroundProperty ||
            args.Property == FontSizeProperty ||
            args.Property == FontFamilyProperty ||
            args.Property == FontWeightProperty ||
            args.Property == FontStyleProperty)
        {
            Log.Information("[ComboBox] OnDependencyPropertyChanged triggering RefreshDropDownItems due to property change: {PropertyName}", args.Property.Name);
            RefreshDropDownItems();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ComboBox] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[ComboBox] MeasureOverride base desired={Desired}", desired);

        var padding = Padding;
        var border = BorderThickness * 2f;
        Log.Debug("[ComboBox] MeasureOverride padding={Padding}, border={Border}", padding, border);

        var text = GetDisplayText(SelectedItem);
        var textWidth = 0f;
        var textHeight = UiTextRenderer.GetLineHeight(this, FontSize);
        if (!string.IsNullOrEmpty(text))
        {
            textWidth = UiTextRenderer.MeasureWidth(this, text, FontSize);
            Log.Debug("[ComboBox] MeasureOverride text=\"{Text}\", textWidth={TextWidth}, textHeight={TextHeight}", text, textWidth, textHeight);
        }
        else
        {
            Log.Debug("[ComboBox] MeasureOverride text is null or empty, textWidth=0, textHeight={TextHeight}", textHeight);
        }

        desired.X = MathF.Max(desired.X, padding.Horizontal + border + textWidth + 20f);
        desired.Y = MathF.Max(desired.Y, padding.Vertical + border + MathF.Max(textHeight, 16f));
        Log.Debug("[ComboBox] MeasureOverride returning desired={Desired}", desired);
        return desired;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[ComboBox] OnRender called");
        var slot = LayoutSlot;
        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);
        Log.Debug("[ComboBox] OnRender drew background at slot={Slot}", slot);

        if (BorderThickness > 0f)
        {
            UiDrawing.DrawRectStroke(spriteBatch, slot, BorderThickness, BorderBrush, Opacity);
            Log.Debug("[ComboBox] OnRender drew border stroke at slot={Slot}, thickness={Thickness}", slot, BorderThickness);
        }

        var arrowWidth = 16f;
        var arrowRect = new LayoutRect(slot.X + slot.Width - arrowWidth - 6f, slot.Y + 4f, arrowWidth, MathF.Max(0f, slot.Height - 8f));
        UiDrawing.DrawRectStroke(spriteBatch, arrowRect, 1f, BorderBrush, Opacity);
        var arrowColor = Foreground * Opacity;
        var centerX = arrowRect.X + (arrowRect.Width / 2f);
        var centerY = arrowRect.Y + (arrowRect.Height / 2f);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(centerX - 3f, centerY - 1f, 6f, 1f), arrowColor, 1f);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(centerX - 2f, centerY, 4f, 1f), arrowColor, 1f);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(centerX - 1f, centerY + 1f, 2f, 1f), arrowColor, 1f);
        Log.Debug("[ComboBox] OnRender drew dropdown arrow at arrowRect={ArrowRect}", arrowRect);

        var text = GetDisplayText(SelectedItem);
        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[ComboBox] OnRender early return: display text is null or empty");
            return;
        }

        var textX = slot.X + Padding.Left + BorderThickness;
        var textY = slot.Y + ((slot.Height - UiTextRenderer.GetLineHeight(this, FontSize)) / 2f);
        Log.Debug("[ComboBox] OnRender drawing text=\"{Text}\" at ({TextX}, {TextY})", text, textX, textY);
        UiTextRenderer.DrawString(spriteBatch, this, text, new Vector2(textX, textY), Foreground * Opacity, FontSize, opaqueBackground: true);
    }

    private void OnIsDropDownOpenChanged(bool isOpen)
    {
        Log.Debug("[ComboBox] OnIsDropDownOpenChanged called with isOpen={IsOpen}", isOpen);

        if (_isSynchronizingDropDown)
        {
            Log.Debug("[ComboBox] OnIsDropDownOpenChanged early return: _isSynchronizingDropDown is true, skipping to prevent recursion");
            return;
        }

        if (isOpen)
        {
            Log.Information("[ComboBox] OnIsDropDownOpenChanged opening dropdown");
            OpenDropDown();
            return;
        }

        Log.Information("[ComboBox] OnIsDropDownOpenChanged closing dropdown");
        CloseDropDown();
    }

    private void OpenDropDown()
    {
        Log.Debug("[ComboBox] OpenDropDown called");
        var host = FindHostPanel();
        Log.Debug("[ComboBox] OpenDropDown FindHostPanel returned host={Host}", host != null);

        if (host == null)
        {
            Log.Warning("[ComboBox] OpenDropDown early return: no host panel found");
            _isSynchronizingDropDown = true;
            try
            {
                Log.Debug("[ComboBox] OpenDropDown setting IsDropDownOpen=false due to no host");
                IsDropDownOpen = false;
            }
            finally
            {
                _isSynchronizingDropDown = false;
            }

            return;
        }

        Log.Debug("[ComboBox] OpenDropDown calling EnsureDropDownControls");
        EnsureDropDownControls();
        Log.Debug("[ComboBox] OpenDropDown calling RefreshDropDownItems");
        RefreshDropDownItems();

        if (_dropDownPopup == null || _dropDownList == null)
        {
            Log.Warning("[ComboBox] OpenDropDown early return: _dropDownPopup or _dropDownList is null (_dropDownPopup={PopupNull}, _dropDownList={ListNull})", _dropDownPopup == null, _dropDownList == null);
            return;
        }

        Log.Debug("[ComboBox] OpenDropDown synchronizing dropdown list to SelectedIndex={SelectedIndex}", SelectedIndex);
        _isSynchronizingDropDown = true;
        try
        {
            RefreshDropDownItems();
            _dropDownList.SelectedIndex = SelectedIndex;
        }
        finally
        {
            _isSynchronizingDropDown = false;
        }

        _dropDownPopup.PlacementTarget = this;
        _dropDownPopup.PlacementMode = PopupPlacementMode.Bottom;
        _dropDownPopup.HorizontalOffset = 0f;
        _dropDownPopup.VerticalOffset = 2f;
        _dropDownPopup.Width = Math.Max(ActualWidth > 0f ? ActualWidth : Width, 80f);
        _dropDownPopup.Height = MaxDropDownHeight;
        Log.Debug("[ComboBox] OpenDropDown configuring popup: Width={Width}, Height={Height}, MaxDropDownHeight={MaxDropDownHeight}", _dropDownPopup.Width, _dropDownPopup.Height, MaxDropDownHeight);

        Log.Information("[ComboBox] OpenDropDown calling Show on popup");
        _dropDownPopup.Show(host);
    }

    private void CloseDropDown()
    {
        Log.Debug("[ComboBox] CloseDropDown called");
        _dropDownPopup?.Close();
        Log.Information("[ComboBox] CloseDropDown closed dropdown popup");
    }

    private void EnsureDropDownControls()
    {
        Log.Debug("[ComboBox] EnsureDropDownControls called");

        if (_dropDownList == null)
        {
            Log.Debug("[ComboBox] EnsureDropDownControls creating new ListBox for _dropDownList");
            _dropDownList = new ListBox
            {
                SelectionMode = SelectionMode.Single
            };
            _dropDownList.SelectionChanged += OnDropDownSelectionChanged;
            Log.Information("[ComboBox] EnsureDropDownControls created _dropDownList with Single selection mode");
        }
        else
        {
            Log.Debug("[ComboBox] EnsureDropDownControls _dropDownList already exists");
        }

        if (_dropDownPopup != null)
        {
            Log.Debug("[ComboBox] EnsureDropDownControls early return: _dropDownPopup already exists");
            return;
        }

        Log.Debug("[ComboBox] EnsureDropDownControls creating new Popup");
        _dropDownPopup = new Popup
        {
            Title = string.Empty,
            TitleBarHeight = 0f,
            CanClose = false,
            CanDragMove = false,
            DismissOnOutsideClick = true,
            Content = _dropDownList,
            BorderThickness = 1f,
            Padding = new Thickness(0f)
        };
        Log.Information("[ComboBox] EnsureDropDownControls created _dropDownPopup");

        _dropDownPopup.Closed += (_, _) =>
        {
            Log.Debug("[ComboBox] EnsureDropDownControls popup Closed event fired");

            if (!IsDropDownOpen)
            {
                Log.Debug("[ComboBox] EnsureDropDownControls popup Closed handler early return: IsDropDownOpen is false");
                return;
            }

            Log.Debug("[ComboBox] EnsureDropDownControls popup Closed handler synchronizing: setting IsDropDownOpen=false");
            _isSynchronizingDropDown = true;
            try
            {
                IsDropDownOpen = false;
            }
            finally
            {
                _isSynchronizingDropDown = false;
            }
        };
    }

    private void OnDropDownSelectionChanged(object? sender, SelectionChangedEventArgs args)
    {
        Log.Debug("[ComboBox] OnDropDownSelectionChanged called with {AddedCount} added, {RemovedCount} removed", args.AddedItems.Count, args.RemovedItems.Count);

        if (_dropDownList == null || _isSynchronizingDropDown)
        {
            Log.Debug("[ComboBox] OnDropDownSelectionChanged early return: _dropDownList={DropDownListNull}, _isSynchronizingDropDown={IsSyncing}", _dropDownList == null, _isSynchronizingDropDown);
            return;
        }

        var selectedIndex = _dropDownList.SelectedIndex;
        Log.Debug("[ComboBox] OnDropDownSelectionChanged selectedIndex={SelectedIndex}", selectedIndex);

        _isSynchronizingDropDown = true;
        try
        {
            Log.Debug("[ComboBox] OnDropDownSelectionChanged calling SetSelectedIndexInternal({SelectedIndex})", selectedIndex);
            SetSelectedIndexInternal(selectedIndex);
        }
        finally
        {
            _isSynchronizingDropDown = false;
        }

        Log.Information("[ComboBox] OnDropDownSelectionChanged closing dropdown after selection");
        IsDropDownOpen = false;
    }

    private void RefreshDropDownItems()
    {
        Log.Debug("[ComboBox] RefreshDropDownItems called");

        if (_dropDownList == null)
        {
            Log.Debug("[ComboBox] RefreshDropDownItems early return: _dropDownList is null");
            return;
        }

        Log.Debug("[ComboBox] RefreshDropDownItems synchronizing: setting _isSynchronizingDropDown=true");
        _isSynchronizingDropDown = true;
        try
        {
            Log.Debug("[ComboBox] RefreshDropDownItems applying ItemContainerStyle and ItemsPanel");
            _dropDownList.ItemContainerStyle = ItemContainerStyle;
            _dropDownList.ItemsPanel = ItemsPanel;

            Log.Debug("[ComboBox] RefreshDropDownItems clearing items");
            _dropDownList.Items.Clear();

            Log.Debug("[ComboBox] RefreshDropDownItems iterating {Count} ItemContainers to populate dropdown", ItemContainers.Count);
            for (var i = 0; i < ItemContainers.Count; i++)
            {
                var container = ItemContainers[i];
                var item = ItemFromContainer(container);
                var dropdownContainer = BuildDropDownContainer(item, i);
                _dropDownList.Items.Add(dropdownContainer);
                Log.Debug("[ComboBox] RefreshDropDownItems added item {Index} to dropdown", i);
            }

            Log.Debug("[ComboBox] RefreshDropDownItems setting SelectedIndex to {SelectedIndex}", SelectedIndex);
            _dropDownList.SelectedIndex = SelectedIndex;
        }
        finally
        {
            _isSynchronizingDropDown = false;
        }
    }

    private Panel? FindHostPanel()
    {
        Log.Debug("[ComboBox] FindHostPanel called");
        var result = Popup.ResolveOverlayHost(this);
        Log.Debug("[ComboBox] FindHostPanel returning {Result}", result != null ? "Panel" : "null");
        return result;
    }

    private string GetDisplayText(object? item)
    {
        Log.Debug("[ComboBox] GetDisplayText called with item type {ItemType}", item?.GetType().Name ?? "null");

        if (item is ComboBoxItem comboBoxItem)
        {
            Log.Debug("[ComboBox] GetDisplayText item is ComboBoxItem");
            if (!string.IsNullOrEmpty(comboBoxItem.Text))
            {
                Log.Debug("[ComboBox] GetDisplayText returning ComboBoxItem.Text=\"{Text}\"", comboBoxItem.Text);
                return comboBoxItem.Text;
            }

            if (comboBoxItem.Content is Label label)
            {
                var text = Label.ExtractAutomationText(label.Content);
                Log.Debug("[ComboBox] GetDisplayText returning Label extracted text=\"{Text}\"", text);
                return text;
            }

            var contentString = comboBoxItem.Content?.ToString() ?? string.Empty;
            Log.Debug("[ComboBox] GetDisplayText returning ComboBoxItem.Content.ToString()=\"{Text}\"", contentString);
            return contentString;
        }

        if (item is ListBoxItem listBoxItem &&
            listBoxItem.Content is Label listBoxLabel)
        {
            var text = Label.ExtractAutomationText(listBoxLabel.Content);
            Log.Debug("[ComboBox] GetDisplayText returning ListBoxItem Label extracted text=\"{Text}\"", text);
            return text;
        }

        if (item is Label itemLabel)
        {
            var text = Label.ExtractAutomationText(itemLabel.Content);
            Log.Debug("[ComboBox] GetDisplayText returning Label extracted text=\"{Text}\"", text);
            return text;
        }

        var result = this.ResolveDisplayTextForItem(item);
        Log.Debug("[ComboBox] GetDisplayText returning ResolveDisplayTextForItem result=\"{Text}\"", result);
        return result;
    }

    private ComboBoxItem BuildDropDownContainer(object? item, int index)
    {
        Log.Debug("[ComboBox] BuildDropDownContainer called with item type {ItemType}, index={Index}", item?.GetType().Name ?? "null", index);
        var container = new ComboBoxItem();
        ConfigureContainerFromItem(container, item);
        container.IsSelected = index == SelectedIndex;
        Log.Debug("[ComboBox] BuildDropDownContainer returning ComboBoxItem with IsSelected={IsSelected}", container.IsSelected);
        return container;
    }

    private void ConfigureContainerFromItem(ComboBoxItem container, object? item)
    {
        Log.Debug("[ComboBox] ConfigureContainerFromItem called with container, item type {ItemType}", item?.GetType().Name ?? "null");
        container.ClearValue(ContentControl.ContentProperty);
        container.Text = GetDisplayText(item);
        Log.Debug("[ComboBox] ConfigureContainerFromItem set container.Text=\"{Text}\"", container.Text);
        SyncContainerTypography(container);
    }

    private void SyncContainerTypography(ComboBoxItem container)
    {
        Log.Debug("[ComboBox] SyncContainerTypography called with container");

        if (ItemContainerStyle != null)
        {
            Log.Debug("[ComboBox] SyncContainerTypography early return: ItemContainerStyle is set");
            return;
        }

        if (container.GetValueSource(ComboBoxItem.ForegroundProperty) == DependencyPropertyValueSource.Default)
        {
            container.Foreground = Foreground;
            Log.Debug("[ComboBox] SyncContainerTypography set container.Foreground={Foreground}", Foreground);
        }

        if (container.GetValueSource(FrameworkElement.FontFamilyProperty) == DependencyPropertyValueSource.Default)
        {
            container.FontFamily = FontFamily;
            Log.Debug("[ComboBox] SyncContainerTypography set container.FontFamily={FontFamily}", FontFamily);
        }

        if (container.GetValueSource(FrameworkElement.FontSizeProperty) == DependencyPropertyValueSource.Default)
        {
            container.FontSize = FontSize;
            Log.Debug("[ComboBox] SyncContainerTypography set container.FontSize={FontSize}", FontSize);
        }

        if (container.GetValueSource(FrameworkElement.FontWeightProperty) == DependencyPropertyValueSource.Default)
        {
            container.FontWeight = FontWeight;
            Log.Debug("[ComboBox] SyncContainerTypography set container.FontWeight={FontWeight}", FontWeight);
        }

        if (container.GetValueSource(FrameworkElement.FontStyleProperty) == DependencyPropertyValueSource.Default)
        {
            container.FontStyle = FontStyle;
            Log.Debug("[ComboBox] SyncContainerTypography set container.FontStyle={FontStyle}", FontStyle);
        }
    }
}
