using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ContextMenu : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ContextMenu>();

    internal readonly record struct ContextMenuHitTestStats(
        int NodesVisited,
        int OpenBranchesVisited,
        int RootItemsVisited,
        int RowChecks,
        int BoundsChecks,
        int MaxDepth,
        int UninitializedBoundsFallbackCount,
        double InternalElapsedMs);

    public static readonly DependencyProperty IsOpenProperty =
        DependencyProperty.Register(nameof(IsOpen), typeof(bool), typeof(ContextMenu), new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty StaysOpenProperty =
        DependencyProperty.Register(nameof(StaysOpen), typeof(bool), typeof(ContextMenu), new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty PlacementModeProperty =
        DependencyProperty.Register(nameof(PlacementMode), typeof(PopupPlacementMode), typeof(ContextMenu), new FrameworkPropertyMetadata(PopupPlacementMode.Absolute, FrameworkPropertyMetadataOptions.AffectsArrange));

    // Alias for WPF-style naming.
    public static readonly DependencyProperty PlacementProperty = PlacementModeProperty;

    public static readonly DependencyProperty PlacementTargetProperty =
        DependencyProperty.Register(nameof(PlacementTarget), typeof(UIElement), typeof(ContextMenu), new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HorizontalOffsetProperty =
        DependencyProperty.Register(nameof(HorizontalOffset), typeof(float), typeof(ContextMenu), new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty VerticalOffsetProperty =
        DependencyProperty.Register(nameof(VerticalOffset), typeof(float), typeof(ContextMenu), new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty LeftProperty =
        DependencyProperty.Register(nameof(Left), typeof(float), typeof(ContextMenu), new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty TopProperty =
        DependencyProperty.Register(nameof(Top), typeof(float), typeof(ContextMenu), new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsArrange));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(nameof(Background), typeof(Color), typeof(ContextMenu), new FrameworkPropertyMetadata(new Color(22, 30, 44), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(nameof(BorderBrush), typeof(Color), typeof(ContextMenu), new FrameworkPropertyMetadata(new Color(62, 87, 117), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(ContextMenu),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(ContextMenu),
            new FrameworkPropertyMetadata(
                new Thickness(2f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ContextMenuProperty =
        DependencyProperty.RegisterAttached("ContextMenu", typeof(ContextMenu), typeof(ContextMenu), new FrameworkPropertyMetadata(null));

    private Panel? _host;
    private UIElement? _focusBeforeOpen;
    private UIElement? _pendingFocusRestore;

    public ContextMenu()
    {
        Log.Debug("[ContextMenu] ContextMenu constructed");
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        Width = float.NaN;
        Height = float.NaN;
    }

    public event EventHandler? Opened;

    public event EventHandler? Closed;

    public bool IsOpen
    {
        get => GetValue<bool>(IsOpenProperty);
        set => SetValue(IsOpenProperty, value);
    }

    public bool StaysOpen
    {
        get => GetValue<bool>(StaysOpenProperty);
        set => SetValue(StaysOpenProperty, value);
    }

    public PopupPlacementMode PlacementMode
    {
        get => GetValue<PopupPlacementMode>(PlacementModeProperty);
        set => SetValue(PlacementModeProperty, value);
    }

    public PopupPlacementMode Placement
    {
        get => GetValue<PopupPlacementMode>(PlacementProperty);
        set => SetValue(PlacementProperty, value);
    }

    public UIElement? PlacementTarget
    {
        get => GetValue<UIElement>(PlacementTargetProperty);
        set => SetValue(PlacementTargetProperty, value);
    }

    public float HorizontalOffset
    {
        get => GetValue<float>(HorizontalOffsetProperty);
        set => SetValue(HorizontalOffsetProperty, value);
    }

    public float VerticalOffset
    {
        get => GetValue<float>(VerticalOffsetProperty);
        set => SetValue(VerticalOffsetProperty, value);
    }

    public float Left
    {
        get => GetValue<float>(LeftProperty);
        set => SetValue(LeftProperty, value);
    }

    public float Top
    {
        get => GetValue<float>(TopProperty);
        set => SetValue(TopProperty, value);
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

    public new Thickness Padding
    {
        get => GetValue<Thickness>(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    internal bool IsMenuMode => IsOpen;

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        Log.Debug("[ContextMenu] IsItemItsOwnContainerOverride called with item={Item}", item);
        var result = item is MenuItem || item is Separator;
        Log.Debug("[ContextMenu] IsItemItsOwnContainerOverride returning={Result}, item={Item}", result, item);
        return result;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[ContextMenu] CreateContainerForItemOverride called with item={Item}", item);
        UIElement container;
        if (item is Label label)
        {
            Log.Debug("[ContextMenu] CreateContainerForItemOverride creating MenuItem from Label with header={Header}", Label.ExtractAutomationText(label.Content));
            container = new MenuItem
            {
                Header = Label.ExtractAutomationText(label.Content)
            };
        }
        else
        {
            Log.Debug("[ContextMenu] CreateContainerForItemOverride creating MenuItem from object with ToString={ToString}", item?.ToString() ?? "null");
            container = new MenuItem
            {
                Header = item?.ToString() ?? string.Empty
            };
        }

        Log.Debug("[ContextMenu] CreateContainerForItemOverride returning container={Container}", container);
        return container;
    }

    protected override void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[ContextMenu] PrepareContainerForItemOverride called with element={Element}, item={Item}, index={Index}", element, item, index);
        base.PrepareContainerForItemOverride(element, item, index);

        if (element is MenuItem menuItem)
        {
            Log.Debug("[ContextMenu] PrepareContainerForItemOverride setting owner context menu on MenuItem");
            menuItem.SetOwnerContextMenu(this);
        }
        else
        {
            Log.Debug("[ContextMenu] PrepareContainerForItemOverride element is not MenuItem, skipping owner assignment");
        }
    }

    protected override void ClearContainerForItemOverride(UIElement element, object item)
    {
        Log.Debug("[ContextMenu] ClearContainerForItemOverride called with element={Element}, item={Item}", element, item);
        if (element is MenuItem menuItem)
        {
            Log.Debug("[ContextMenu] ClearContainerForItemOverride clearing owner context menu on MenuItem");
            menuItem.SetOwnerContextMenu(null);
        }
        else
        {
            Log.Debug("[ContextMenu] ClearContainerForItemOverride element is not MenuItem, skipping owner clear");
        }

        base.ClearContainerForItemOverride(element, item);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ContextMenu] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var padding = Padding;
        var border = BorderThickness * 2f;
        var innerWidth = MathF.Max(0f, availableSize.X - border - padding.Horizontal);
        var innerHeight = MathF.Max(0f, availableSize.Y - border - padding.Vertical);

        Log.Debug("[ContextMenu] MeasureOverride innerSize={InnerWidth}x{InnerHeight}, border={Border}, padding={Padding}", innerWidth, innerHeight, border, padding);

        var maxItemWidth = 0f;
        var totalItemHeight = 0f;

        foreach (var element in ItemContainers)
        {
            if (element is not FrameworkElement child)
            {
                Log.Debug("[ContextMenu] MeasureOverride skipping non-FrameworkElement container={Element}", element);
                continue;
            }

            child.Measure(new Vector2(innerWidth, innerHeight));
            maxItemWidth = MathF.Max(maxItemWidth, child.DesiredSize.X);
            totalItemHeight += child.DesiredSize.Y;
            Log.Debug("[ContextMenu] MeasureOverride measured child desiredSize={DesiredSize}, maxItemWidth={MaxItemWidth}, totalItemHeight={TotalItemHeight}", child.DesiredSize, maxItemWidth, totalItemHeight);
        }

        var result = new Vector2(
            maxItemWidth + border + padding.Horizontal,
            totalItemHeight + border + padding.Vertical);
        Log.Debug("[ContextMenu] MeasureOverride returning={Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ContextMenu] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        var border = BorderThickness;
        var padding = Padding;
        var x = LayoutSlot.X + border + padding.Left;
        var y = LayoutSlot.Y + border + padding.Top;
        var width = MathF.Max(0f, finalSize.X - (border * 2f) - padding.Horizontal);

        Log.Debug("[ContextMenu] ArrangeOverride layout: x={X}, y={Y}, width={Width}, border={Border}, padding={Padding}", x, y, width, border, padding);

        foreach (var element in ItemContainers)
        {
            if (element is not FrameworkElement child)
            {
                Log.Debug("[ContextMenu] ArrangeOverride skipping non-FrameworkElement container={Element}", element);
                continue;
            }

            var height = child.DesiredSize.Y;
            child.Arrange(new LayoutRect(x, y, width, height));
            Log.Debug("[ContextMenu] ArrangeOverride arranged child at ({X},{Y}) size ({Width},{Height})", x, y, width, height);
            y += height;
        }

        Log.Debug("[ContextMenu] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[ContextMenu] OnRender called with spriteBatch={SpriteBatch}, LayoutSlot={LayoutSlot}, Background={Background}, Opacity={Opacity}, BorderThickness={BorderThickness}", spriteBatch, LayoutSlot, Background, Opacity, BorderThickness);
        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);
        if (BorderThickness > 0f)
        {
            Log.Debug("[ContextMenu] OnRender drawing border with thickness={BorderThickness}, brush={BorderBrush}", BorderThickness, BorderBrush);
            UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, BorderThickness, BorderBrush, Opacity);
        }
    }

    public void Open(Panel host)
    {
        Log.Information("[ContextMenu] Open called with host={Host}", host);
        _host = host;
        _focusBeforeOpen = FocusManager.GetFocusedElement();
        Log.Debug("[ContextMenu] Open stored focusBeforeOpen={FocusBeforeOpen}", _focusBeforeOpen);

        if (VisualParent == null)
        {
            Log.Debug("[ContextMenu] Open adding ContextMenu to host");
            host.AddChild(this);
        }
        else
        {
            Log.Debug("[ContextMenu] Open ContextMenu already has VisualParent, skipping AddChild");
        }

        var contentSize = MeasureContentSizeFromItems();
        Log.Debug("[ContextMenu] Open contentSize={ContentSize}", contentSize);
        var width = ResolveOpenSize(Width, contentSize.X, minSize: 120f, MathF.Max(1f, host.LayoutSlot.Width));
        var height = ResolveOpenSize(Height, contentSize.Y, minSize: 24f, MathF.Max(1f, host.LayoutSlot.Height));
        Log.Debug("[ContextMenu] Open resolved size: width={Width}, height={Height}", width, height);

        Width = width;
        Height = height;

        ApplyPlacement(width, height);
        PrimeLayoutForImmediateInteraction(width, height);

        if (!IsOpen)
        {
            Log.Information("[ContextMenu] Open setting IsOpen=true and raising Opened event");
            IsOpen = true;
            UiRoot.Current?.NotifyOverlayOpened(this);
            Opened?.Invoke(this, EventArgs.Empty);
        }
        else
        {
            Log.Debug("[ContextMenu] Open IsOpen is already true, skipping event raise");
        }

        HighlightFirstRootItem();
    }

    private void PrimeLayoutForImmediateInteraction(float width, float height)
    {
        Log.Debug("[ContextMenu] PrimeLayoutForImmediateInteraction called with width={Width}, height={Height}", width, height);
        if (_host == null)
        {
            Log.Debug("[ContextMenu] PrimeLayoutForImmediateInteraction early return: _host is null");
            return;
        }

        var hostSize = new Vector2(
            MathF.Max(0f, _host.LayoutSlot.Width),
            MathF.Max(0f, _host.LayoutSlot.Height));
        Log.Debug("[ContextMenu] PrimeLayoutForImmediateInteraction hostSize={HostSize}", hostSize);
        Measure(hostSize);
        Arrange(new LayoutRect(Left, Top, width, height));
        Log.Debug("[ContextMenu] PrimeLayoutForImmediateInteraction completed measure and arrange");
    }

    public void OpenAt(Panel host, float left, float top, UIElement? placementTarget = null)
    {
        Log.Information("[ContextMenu] OpenAt called with host={Host}, left={Left}, top={Top}, placementTarget={PlacementTarget}", host, left, top, placementTarget);
        PlacementMode = PopupPlacementMode.Absolute;
        PlacementTarget = placementTarget;
        Left = left;
        Top = top;
        Open(host);
    }

    internal void OpenAtPointer(Panel host, Vector2 pointerPosition, UIElement? placementTarget)
    {
        Log.Information("[ContextMenu] OpenAtPointer called with host={Host}, pointerPosition={PointerPosition}, placementTarget={PlacementTarget}", host, pointerPosition, placementTarget);
        PlacementMode = PopupPlacementMode.Absolute;
        PlacementTarget = placementTarget;
        Left = pointerPosition.X;
        Top = pointerPosition.Y;
        Open(host);
    }

    public void Close()
    {
        Log.Information("[ContextMenu] Close called");
        if (!IsOpen)
        {
            Log.Debug("[ContextMenu] Close early return: IsOpen is false");
            return;
        }

        Log.Debug("[ContextMenu] Close setting IsOpen=false");
        IsOpen = false;

        foreach (var item in GetRootItems())
        {
            Log.Debug("[ContextMenu] Close closing submenu for root item={Item}", item);
            item.CloseSubmenuRecursive(clearHighlight: true);
        }

        if (_host != null && VisualParent != null)
        {
            Log.Debug("[ContextMenu] Close removing ContextMenu from host");
            _host.RemoveChild(this);
        }
        else
        {
            Log.Debug("[ContextMenu] Close skipping RemoveChild: _host={Host}, VisualParent={VisualParent}", _host, VisualParent);
        }

        _host = null;
        _pendingFocusRestore = _focusBeforeOpen;
        _focusBeforeOpen = null;
        Log.Debug("[ContextMenu] Close stored pendingFocusRestore={PendingFocusRestore}", _pendingFocusRestore);
        UiRoot.Current?.NotifyOverlayClosed(this);
        Closed?.Invoke(this, EventArgs.Empty);
        Log.Information("[ContextMenu] Close completed, Closed event raised");
    }

    public static void SetContextMenu(UIElement element, ContextMenu? value)
    {
        Log.Debug("[ContextMenu] SetContextMenu called with element={Element}, value={Value}", element, value);
        element.SetValue(ContextMenuProperty, value);
    }

    public static ContextMenu? GetContextMenu(UIElement element)
    {
        Log.Debug("[ContextMenu] GetContextMenu called with element={Element}", element);
        var result = element.GetValue<ContextMenu>(ContextMenuProperty);
        Log.Debug("[ContextMenu] GetContextMenu returning={Result}", result);
        return result;
    }

    internal bool ContainsElement(UIElement element)
    {
        Log.Debug("[ContextMenu] ContainsElement called with element={Element}", element);
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (ReferenceEquals(current, this))
            {
                Log.Debug("[ContextMenu] ContainsElement returning=true, element found in tree", element);
                return true;
            }
        }

        Log.Debug("[ContextMenu] ContainsElement returning=false, element not in tree", element);
        return false;
    }

    internal bool TryConsumePendingFocusRestore(out UIElement? element)
    {
        Log.Debug("[ContextMenu] TryConsumePendingFocusRestore called");
        element = _pendingFocusRestore;
        _pendingFocusRestore = null;
        var result = element != null;
        Log.Debug("[ContextMenu] TryConsumePendingFocusRestore returning={Result}, element={Element}", result, element);
        return result;
    }

    internal bool HandlePointerDownFromInput(MenuItem source)
    {
        Log.Debug("[ContextMenu] HandlePointerDownFromInput called with source={Source}, IsOpen={IsOpen}", source, IsOpen);
        var result = IsOpen;
        Log.Debug("[ContextMenu] HandlePointerDownFromInput returning={Result}", result);
        return result;
    }

    internal bool HandlePointerUpFromInput(MenuItem source)
    {
        Log.Debug("[ContextMenu] HandlePointerUpFromInput called with source={Source}, IsOpen={IsOpen}, StaysOpen={StaysOpen}", source, IsOpen, StaysOpen);
        if (!IsOpen)
        {
            Log.Debug("[ContextMenu] HandlePointerUpFromInput returning=false, IsOpen is false");
            return false;
        }

        if (source.HasChildItems)
        {
            Log.Debug("[ContextMenu] HandlePointerUpFromInput returning=true, source has child items");
            return true;
        }

        var invoked = source.InvokeLeaf();
        Log.Debug("[ContextMenu] HandlePointerUpFromInput invoked={Invoked}, StaysOpen={StaysOpen}", invoked, StaysOpen);
        if (invoked && !StaysOpen)
        {
            Log.Debug("[ContextMenu] HandlePointerUpFromInput invoking Close");
            Close();
        }

        Log.Debug("[ContextMenu] HandlePointerUpFromInput returning={Result}", invoked);
        return invoked;
    }

    internal void HandlePointerMoveFromInput(MenuItem source)
    {
        Log.Debug("[ContextMenu] HandlePointerMoveFromInput called with source={Source}, IsOpen={IsOpen}", source, IsOpen);
        if (!IsOpen)
        {
            Log.Debug("[ContextMenu] HandlePointerMoveFromInput early return: IsOpen is false");
            return;
        }

        if (source.GetParentMenuItem() == null)
        {
            Log.Debug("[ContextMenu] HandlePointerMoveFromInput source is root item");
            if (ReferenceEquals(GetHighlightedRootItem(), source))
            {
                Log.Debug("[ContextMenu] HandlePointerMoveFromInput source is currently highlighted root");
                if (source.HasChildItems && !source.IsSubmenuOpen)
                {
                    Log.Debug("[ContextMenu] HandlePointerMoveFromInput opening submenu for highlighted root");
                    source.OpenSubmenu(focusFirstItem: false);
                }

                Log.Debug("[ContextMenu] HandlePointerMoveFromInput early return: source already highlighted");
                return;
            }

            HighlightRoot(source);
            if (source.HasChildItems)
            {
                Log.Debug("[ContextMenu] HandlePointerMoveFromInput highlighting new root and opening submenu");
                source.OpenSubmenu(focusFirstItem: false);
            }
            else
            {
                Log.Debug("[ContextMenu] HandlePointerMoveFromInput highlighting new root, no submenu");
            }

            return;
        }

        if (source.GetParentMenuItem() is { } parent)
        {
            Log.Debug("[ContextMenu] HandlePointerMoveFromInput source has parent={Parent}", parent);
            if (ReferenceEquals(parent.GetHighlightedChild(), source) &&
                (!source.HasChildItems || source.IsSubmenuOpen))
            {
                Log.Debug("[ContextMenu] HandlePointerMoveFromInput early return: source is already highlighted child");
                return;
            }

            Log.Debug("[ContextMenu] HandlePointerMoveFromInput opening child from hover");
            parent.OpenChildFromHover(source);
        }
    }

    internal bool TryHandleKeyDownFromInput(Keys key, ModifierKeys modifiers)
    {
        Log.Debug("[ContextMenu] TryHandleKeyDownFromInput called with key={Key}, modifiers={Modifiers}, IsOpen={IsOpen}", key, modifiers, IsOpen);
        if (!IsOpen)
        {
            Log.Debug("[ContextMenu] TryHandleKeyDownFromInput returning=false, IsOpen is false");
            return false;
        }

        _ = modifiers;

        var root = GetHighlightedRootItem() ?? GetFirstRootItem();
        if (root == null)
        {
            Log.Debug("[ContextMenu] TryHandleKeyDownFromInput returning=false, no root item available");
            return false;
        }

        root.IsHighlighted = true;
        var current = GetDeepestHighlightedItem(root);
        Log.Debug("[ContextMenu] TryHandleKeyDownFromInput highlighted root={Root}, deepest={Current}", root, current);

        switch (key)
        {
            case Keys.Escape:
                Log.Information("[ContextMenu] TryHandleKeyDownFromInput Escape key, closing");
                Close();
                return true;
            case Keys.Down:
                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Down key");
                if (ReferenceEquals(current, root) && !root.HasChildItems)
                {
                    var moveResult = MoveRootSibling(root, 1);
                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Down on root without children, MoveRootSibling result={Result}", moveResult);
                    return moveResult;
                }

                if (ReferenceEquals(current, root))
                {
                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Down on root with children, opening submenu");
                    root.OpenSubmenu(focusFirstItem: true);
                    return true;
                }

                var siblingResult = current.MoveSibling(1);
                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Down moving sibling, result={Result}", siblingResult);
                return siblingResult;
            case Keys.Up:
                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Up key");
                if (ReferenceEquals(current, root) && !root.HasChildItems)
                {
                    var moveResult = MoveRootSibling(root, -1);
                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Up on root without children, MoveRootSibling result={Result}", moveResult);
                    return moveResult;
                }

                if (ReferenceEquals(current, root))
                {
                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Up on root with children, opening submenu");
                    root.OpenSubmenu(focusFirstItem: false);
                    if (root.GetLastChildMenuItem() is { } last)
                    {
                        last.IsHighlighted = true;
                        Log.Debug("[ContextMenu] TryHandleKeyDownFromInput highlighting last child={Last}", last);
                        return true;
                    }

                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput no last child found, returning false");
                    return false;
                }

                var upResult = current.MoveSibling(-1);
                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Up moving sibling, result={Result}", upResult);
                return upResult;
            case Keys.Right:
                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Right key");
                if (current.HasChildItems)
                {
                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Right opening submenu");
                    current.OpenSubmenu(focusFirstItem: true);
                    return true;
                }

                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Right returning=false, no children");
                return false;
            case Keys.Left:
                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Left key");
                if (current.GetParentMenuItem() is { } parent)
                {
                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Left closing submenu and highlighting parent={Parent}", parent);
                    current.CloseSubmenuRecursive(clearHighlight: true);
                    parent.IsSubmenuOpen = false;
                    parent.IsHighlighted = true;
                    return true;
                }

                Log.Information("[ContextMenu] TryHandleKeyDownFromInput Left with no parent, closing entire menu");
                Close();
                return true;
            case Keys.Enter:
            case Keys.Space:
                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Enter/Space key");
                if (current.HasChildItems)
                {
                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput Enter/Space opening submenu");
                    current.OpenSubmenu(focusFirstItem: true);
                    return true;
                }

                if (current.InvokeLeaf())
                {
                    Log.Debug("[ContextMenu] TryHandleKeyDownFromInput leaf invoked, StaysOpen={StaysOpen}", StaysOpen);
                    if (!StaysOpen)
                    {
                        Log.Debug("[ContextMenu] TryHandleKeyDownFromInput closing menu");
                        Close();
                    }

                    return true;
                }

                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput returning=false, invoke failed");
                return false;
            default:
                Log.Debug("[ContextMenu] TryHandleKeyDownFromInput unhandled key={Key}, returning=false", key);
                return false;
        }
    }

    private static float ResolveOpenSize(float requested, float content, float minSize, float maxSize)
    {
        Log.Debug("[ContextMenu] ResolveOpenSize called with requested={Requested}, content={Content}, minSize={MinSize}, maxSize={MaxSize}", requested, content, minSize, maxSize);
        if (!float.IsFinite(requested) || requested <= 0f)
        {
            var result = MathF.Min(maxSize, MathF.Max(minSize, content));
            Log.Debug("[ContextMenu] ResolveOpenSize using content-based size={Result}, requested={Requested} not finite or <= 0", result, requested);
            return result;
        }

        var clampedResult = MathF.Min(maxSize, MathF.Max(1f, requested));
        Log.Debug("[ContextMenu] ResolveOpenSize using requested size={Result}, clamped from {Requested}", clampedResult, requested);
        return clampedResult;
    }

    private void ApplyPlacement(float width, float height)
    {
        Log.Debug("[ContextMenu] ApplyPlacement called with width={Width}, height={Height}", width, height);
        if (_host == null)
        {
            Log.Debug("[ContextMenu] ApplyPlacement early return: _host is null");
            return;
        }

        var (x, y) = ResolvePlacement(width, height);
        Log.Debug("[ContextMenu] ApplyPlacement initial placement=({X},{Y})", x, y);

        var workArea = GetWorkAreaBounds();
        Log.Debug("[ContextMenu] ApplyPlacement workArea={WorkArea}", workArea);
        var maxX = workArea.X + MathF.Max(0f, workArea.Width - width);
        var maxY = workArea.Y + MathF.Max(0f, workArea.Height - height);
        x = Math.Clamp(x, workArea.X, maxX);
        y = Math.Clamp(y, workArea.Y, maxY);
        Log.Debug("[ContextMenu] ApplyPlacement clamped placement=({X},{Y})", x, y);

        Left = x;
        Top = y;

        if (_host is Canvas)
        {
            Log.Debug("[ContextMenu] ApplyPlacement host is Canvas, using Canvas.SetLeft/SetTop");
            Canvas.SetLeft(this, x);
            Canvas.SetTop(this, y);
            return;
        }

        Margin = new Thickness(x, y, 0f, 0f);
        Log.Debug("[ContextMenu] ApplyPlacement using Margin={Margin}", Margin);
    }

    internal LayoutRect GetWorkAreaBounds()
    {
        Log.Debug("[ContextMenu] GetWorkAreaBounds called, _host={Host}", _host);
        if (_host == null)
        {
            var result = new LayoutRect(0f, 0f, MathF.Max(1f, LayoutSlot.Width), MathF.Max(1f, LayoutSlot.Height));
            Log.Debug("[ContextMenu] GetWorkAreaBounds _host is null, returning fallback result={Result}", result);
            return result;
        }

        var slot = _host.LayoutSlot;
        if (slot.Width <= 0f || slot.Height <= 0f)
        {
            var result = new LayoutRect(slot.X, slot.Y, MathF.Max(1f, slot.Width), MathF.Max(1f, slot.Height));
            Log.Debug("[ContextMenu] GetWorkAreaBounds slot has invalid dimensions, returning fallback result={Result}", result);
            return result;
        }

        Log.Debug("[ContextMenu] GetWorkAreaBounds returning slot={Slot}", slot);
        return slot;
    }

    internal bool HandleMouseWheelFromInput(Vector2 pointerPosition, int delta)
    {
        Log.Debug("[ContextMenu] HandleMouseWheelFromInput called with pointerPosition={PointerPosition}, delta={Delta}, IsOpen={IsOpen}", pointerPosition, delta, IsOpen);
        if (!IsOpen)
        {
            Log.Debug("[ContextMenu] HandleMouseWheelFromInput returning=false, IsOpen is false");
            return false;
        }

        foreach (var root in GetRootItems())
        {
            Log.Debug("[ContextMenu] HandleMouseWheelFromInput checking root={Root}", root);
            if (root.TryHandleWheelForOpenSubmenus(pointerPosition, delta))
            {
                Log.Debug("[ContextMenu] HandleMouseWheelFromInput root handled wheel, returning=true");
                return true;
            }
        }

        Log.Debug("[ContextMenu] HandleMouseWheelFromInput no root handled wheel, returning=false");
        return false;
    }

    private (float X, float Y) ResolvePlacement(float width, float height)
    {
        Log.Debug("[ContextMenu] ResolvePlacement called with width={Width}, height={Height}, Left={Left}, Top={Top}, HorizontalOffset={HorizontalOffset}, VerticalOffset={VerticalOffset}", width, height, Left, Top, HorizontalOffset, VerticalOffset);
        var x = Left;
        var y = Top;

        switch (PlacementMode)
        {
            case PopupPlacementMode.Bottom:
                Log.Debug("[ContextMenu] ResolvePlacement PlacementMode=Bottom");
                if (TryGetPlacementTargetRect(out var bottomRect))
                {
                    x = bottomRect.X;
                    y = bottomRect.Y + bottomRect.Height;
                    Log.Debug("[ContextMenu] ResolvePlacement Bottom resolved to ({X},{Y}) from rect={Rect}", x, y, bottomRect);
                }
                else
                {
                    Log.Debug("[ContextMenu] ResolvePlacement Bottom could not get target rect");
                }

                break;
            case PopupPlacementMode.Right:
                Log.Debug("[ContextMenu] ResolvePlacement PlacementMode=Right");
                if (TryGetPlacementTargetRect(out var rightRect))
                {
                    x = rightRect.X + rightRect.Width;
                    y = rightRect.Y;
                    Log.Debug("[ContextMenu] ResolvePlacement Right resolved to ({X},{Y}) from rect={Rect}", x, y, rightRect);
                }
                else
                {
                    Log.Debug("[ContextMenu] ResolvePlacement Right could not get target rect");
                }

                break;
            case PopupPlacementMode.Center:
                Log.Debug("[ContextMenu] ResolvePlacement PlacementMode=Center");
                if (_host != null)
                {
                    x = _host.LayoutSlot.X + ((_host.LayoutSlot.Width - width) / 2f);
                    y = _host.LayoutSlot.Y + ((_host.LayoutSlot.Height - height) / 2f);
                    Log.Debug("[ContextMenu] ResolvePlacement Center resolved to ({X},{Y})", x, y);
                }

                break;
            case PopupPlacementMode.Absolute:
            default:
                Log.Debug("[ContextMenu] ResolvePlacement PlacementMode=Absolute (or default), using Left/Top offsets");
                break;
        }

        x += HorizontalOffset;
        y += VerticalOffset;
        var result = (x, y);
        Log.Debug("[ContextMenu] ResolvePlacement returning={Result} after offsets", result);
        return result;
    }

    private bool TryGetPlacementTargetRect(out LayoutRect rect)
    {
        Log.Debug("[ContextMenu] TryGetPlacementTargetRect called, PlacementTarget={PlacementTarget}", PlacementTarget);
        if (PlacementTarget == null)
        {
            rect = default;
            Log.Debug("[ContextMenu] TryGetPlacementTargetRect returning=false, PlacementTarget is null");
            return false;
        }

        var slot = PlacementTarget.LayoutSlot;
        if (slot.Width > 0f || slot.Height > 0f)
        {
            rect = slot;
            Log.Debug("[ContextMenu] TryGetPlacementTargetRect returning=true with slot={Slot}", slot);
            return true;
        }

        if (PlacementTarget is FrameworkElement element &&
            element.VisualParent is Canvas)
        {
            rect = new LayoutRect(
                Canvas.GetLeft(element),
                Canvas.GetTop(element),
                element.Width,
                element.Height);
            Log.Debug("[ContextMenu] TryGetPlacementTargetRect returning=true from Canvas-hosted element rect={Rect}", rect);
            return true;
        }

        rect = default;
        Log.Debug("[ContextMenu] TryGetPlacementTargetRect returning=false, could not resolve rect");
        return false;
    }

    private Vector2 MeasureContentSizeFromItems()
    {
        Log.Debug("[ContextMenu] MeasureContentSizeFromItems called");
        var maxWidth = 0f;
        var totalHeight = 0f;
        foreach (var container in ItemContainers)
        {
            if (container is not FrameworkElement element)
            {
                Log.Debug("[ContextMenu] MeasureContentSizeFromItems skipping non-FrameworkElement container={Container}", container);
                continue;
            }

            element.Measure(new Vector2(float.PositiveInfinity, float.PositiveInfinity));
            maxWidth = MathF.Max(maxWidth, element.DesiredSize.X);
            totalHeight += element.DesiredSize.Y;
            Log.Debug("[ContextMenu] MeasureContentSizeFromItems element desiredSize={DesiredSize}, maxWidth={MaxWidth}, totalHeight={TotalHeight}", element.DesiredSize, maxWidth, totalHeight);
        }

        var border = BorderThickness * 2f;
        var padding = Padding;
        var result = new Vector2(
            maxWidth + border + padding.Horizontal,
            totalHeight + border + padding.Vertical);
        Log.Debug("[ContextMenu] MeasureContentSizeFromItems returning={Result}", result);
        return result;
    }

    private IReadOnlyList<MenuItem> GetRootItems()
    {
        Log.Debug("[ContextMenu] GetRootItems called");
        var items = new List<MenuItem>();
        foreach (var container in ItemContainers)
        {
            if (container is MenuItem menuItem)
            {
                items.Add(menuItem);
                Log.Debug("[ContextMenu] GetRootItems added MenuItem={MenuItem}", menuItem);
            }
            else
            {
                Log.Debug("[ContextMenu] GetRootItems skipped non-MenuItem container={Container}", container);
            }
        }

        Log.Debug("[ContextMenu] GetRootItems returning {Count} items", items.Count);
        return items;
    }

    private void HighlightFirstRootItem()
    {
        Log.Debug("[ContextMenu] HighlightFirstRootItem called");
        if (GetFirstRootItem() is not { } first)
        {
            Log.Debug("[ContextMenu] HighlightFirstRootItem early return: no first root item");
            return;
        }

        Log.Debug("[ContextMenu] HighlightFirstRootItem highlighting first={First}", first);
        HighlightRoot(first);
    }

    private MenuItem? GetFirstRootItem()
    {
        Log.Debug("[ContextMenu] GetFirstRootItem called");
        var roots = GetRootItems();
        var result = roots.Count > 0 ? roots[0] : null;
        Log.Debug("[ContextMenu] GetFirstRootItem returning={Result}, rootCount={RootCount}", result, roots.Count);
        return result;
    }

    private MenuItem? GetHighlightedRootItem()
    {
        Log.Debug("[ContextMenu] GetHighlightedRootItem called");
        foreach (var root in GetRootItems())
        {
            if (root.IsHighlighted)
            {
                Log.Debug("[ContextMenu] GetHighlightedRootItem found highlighted root={Root}", root);
                return root;
            }
        }

        Log.Debug("[ContextMenu] GetHighlightedRootItem no highlighted root found");
        return null;
    }

    private void HighlightRoot(MenuItem target)
    {
        Log.Debug("[ContextMenu] HighlightRoot called with target={Target}", target);
        var currentHighlighted = GetHighlightedRootItem();
        if (ReferenceEquals(currentHighlighted, target))
        {
            Log.Debug("[ContextMenu] HighlightRoot early return: target already highlighted");
            return;
        }

        Log.Debug("[ContextMenu] HighlightRoot current highlighted={CurrentHighlighted}, switching to target={Target}", currentHighlighted, target);
        foreach (var root in GetRootItems())
        {
            if (ReferenceEquals(root, target))
            {
                root.IsHighlighted = true;
                Log.Debug("[ContextMenu] HighlightRoot highlighted target={Root}", root);
                continue;
            }

            Log.Debug("[ContextMenu] HighlightRoot closing submenu for root={Root}", root);
            root.CloseSubmenuRecursive(clearHighlight: true);
        }
    }

    private bool MoveRootSibling(MenuItem current, int delta)
    {
        Log.Debug("[ContextMenu] MoveRootSibling called with current={Current}, delta={Delta}", current, delta);
        var roots = GetRootItems();
        if (roots.Count == 0)
        {
            Log.Debug("[ContextMenu] MoveRootSibling returning=false, no root items");
            return false;
        }

        var index = -1;
        for (var i = 0; i < roots.Count; i++)
        {
            if (ReferenceEquals(roots[i], current))
            {
                index = i;
                Log.Debug("[ContextMenu] MoveRootSibling found current at index={Index}", index);
                break;
            }
        }

        if (index < 0)
        {
            index = 0;
            Log.Debug("[ContextMenu] MoveRootSibling current not found in roots, defaulting index to 0");
        }

        var next = (index + delta) % roots.Count;
        if (next < 0)
        {
            next += roots.Count;
        }

        Log.Debug("[ContextMenu] MoveRootSibling moving from index={Index} to next={Next}", index, next);
        HighlightRoot(roots[next]);
        Log.Debug("[ContextMenu] MoveRootSibling returning=true");
        return true;
    }

    private static MenuItem GetDeepestHighlightedItem(MenuItem root)
    {
        Log.Debug("[ContextMenu] GetDeepestHighlightedItem called with root={Root}", root);
        var current = root;
        while (current.GetHighlightedChild() is { } child)
        {
            Log.Debug("[ContextMenu] GetDeepestHighlightedItem descending to child={Child}", child);
            current = child;
        }

        Log.Debug("[ContextMenu] GetDeepestHighlightedItem returning={Result}", current);
        return current;
    }

    internal bool TryHitTestMenuItem(Vector2 point, out MenuItem menuItem)
    {
        Log.Debug("[ContextMenu] TryHitTestMenuItem called with point={Point}", point);
        return TryHitTestMenuItem(point, out menuItem, out _, out _);
    }

    internal bool TryHitTestMenuItem(Vector2 point, out MenuItem menuItem, out int nodesVisited, out int openBranchCount)
    {
        var resolved = TryHitTestMenuItem(point, out menuItem, out var stats);
        nodesVisited = stats.NodesVisited;
        openBranchCount = stats.OpenBranchesVisited;
        Log.Debug("[ContextMenu] TryHitTestMenuItem (with stats) returning={Result}, nodesVisited={NodesVisited}, openBranchCount={OpenBranchCount}", resolved, nodesVisited, openBranchCount);
        return resolved;
    }

    internal bool TryHitTestMenuItem(Vector2 point, out MenuItem menuItem, out ContextMenuHitTestStats hitTestStats)
    {
        var hitTestStart = Stopwatch.GetTimestamp();
        var nodesVisited = 0;
        var openBranchCount = 0;
        var rootsVisited = 0;
        var rowChecks = 0;
        var boundsChecks = 0;
        var maxDepth = 0;
        var uninitializedBoundsFallbackCount = 0;
        Log.Debug("[ContextMenu] TryHitTestMenuItem (full) starting hit test at point={Point}", point);
        foreach (var container in ItemContainers)
        {
            if (container is not MenuItem root)
            {
                Log.Debug("[ContextMenu] TryHitTestMenuItem skipping non-MenuItem container={Container}", container);
                continue;
            }

            rootsVisited++;
            Log.Debug("[ContextMenu] TryHitTestMenuItem visiting root={Root}, rootsVisited={RootsVisited}", root, rootsVisited);
            if (TryHitTestMenuItemRecursive(
                    root,
                    point,
                    out menuItem,
                    ref nodesVisited,
                    ref openBranchCount,
                    depth: 1,
                    ref maxDepth,
                    ref rowChecks,
                    ref boundsChecks,
                    ref uninitializedBoundsFallbackCount))
            {
                hitTestStats = new ContextMenuHitTestStats(
                    NodesVisited: nodesVisited,
                    OpenBranchesVisited: openBranchCount,
                    RootItemsVisited: rootsVisited,
                    RowChecks: rowChecks,
                    BoundsChecks: boundsChecks,
                    MaxDepth: maxDepth,
                    UninitializedBoundsFallbackCount: uninitializedBoundsFallbackCount,
                    InternalElapsedMs: Stopwatch.GetElapsedTime(hitTestStart).TotalMilliseconds);
                Log.Information("[ContextMenu] TryHitTestMenuItem hit found menuItem={MenuItem}, stats={Stats}", menuItem, hitTestStats);
                return true;
            }
        }

        hitTestStats = new ContextMenuHitTestStats(
            NodesVisited: nodesVisited,
            OpenBranchesVisited: openBranchCount,
            RootItemsVisited: rootsVisited,
            RowChecks: rowChecks,
            BoundsChecks: boundsChecks,
            MaxDepth: maxDepth,
            UninitializedBoundsFallbackCount: uninitializedBoundsFallbackCount,
            InternalElapsedMs: Stopwatch.GetElapsedTime(hitTestStart).TotalMilliseconds);
        menuItem = null!;
        Log.Information("[ContextMenu] TryHitTestMenuItem no hit, stats={Stats}", hitTestStats);
        return false;
    }

    private static bool TryHitTestMenuItemRecursive(
        MenuItem candidate,
        Vector2 point,
        out MenuItem hit,
        ref int nodesVisited,
        ref int openBranchCount,
        int depth,
        ref int maxDepth,
        ref int rowChecks,
        ref int boundsChecks,
        ref int uninitializedBoundsFallbackCount)
    {
        nodesVisited++;
        Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive candidate={Candidate}, point={Point}, depth={Depth}, nodesVisited={NodesVisited}", candidate, point, depth, nodesVisited);
        if (depth > maxDepth)
        {
            maxDepth = depth;
            Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive updated maxDepth={MaxDepth}", maxDepth);
        }

        if (candidate.IsSubmenuOpen)
        {
            openBranchCount++;
            Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive candidate submenu is open, openBranchCount={OpenBranchCount}", openBranchCount);
            MenuItem? rowMatch = null;
            var children = candidate.GetChildItemContainersForTraversal();
            Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive checking {ChildCount} children for row match", children.Count);
            for (var i = 0; i < children.Count; i++)
            {
                if (children[i] is not MenuItem child)
                {
                    Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive skipping non-MenuItem child={Child}", children[i]);
                    continue;
                }

                rowChecks++;
                if (child.HitTestRowFast(point))
                {
                    rowMatch = child;
                    Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive found row match={RowMatch} at index={Index}", rowMatch, i);
                    break;
                }
            }

            if (rowMatch != null &&
                TryHitTestMenuItemRecursive(
                    rowMatch,
                    point,
                    out hit,
                    ref nodesVisited,
                    ref openBranchCount,
                    depth + 1,
                    ref maxDepth,
                    ref rowChecks,
                    ref boundsChecks,
                    ref uninitializedBoundsFallbackCount))
            {
                Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive row match hit, returning true");
                return true;
            }

            for (var i = 0; i < children.Count; i++)
            {
                if (children[i] is not MenuItem child || ReferenceEquals(child, rowMatch))
                {
                    Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive skipping child={Child}, isRowMatch={IsRowMatch}", children[i], ReferenceEquals(children[i], rowMatch));
                    continue;
                }

                if (!child.IsSubmenuOpen)
                {
                    boundsChecks++;
                    Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive bounds checking closed submenu child={Child}", child);
                    if (!child.HitTestOpenSubmenuBoundsFast(point, out var usedUninitializedBoundsFallback))
                    {
                        Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive child bounds check failed, skipping");
                        continue;
                    }

                    if (usedUninitializedBoundsFallback)
                    {
                        uninitializedBoundsFallbackCount++;
                        Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive used uninitialized bounds fallback, uninitializedBoundsFallbackCount={Count}", uninitializedBoundsFallbackCount);
                    }
                }

                Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive recursing into child={Child} at depth={Depth}", child, depth + 1);
                if (TryHitTestMenuItemRecursive(
                        child,
                        point,
                        out hit,
                        ref nodesVisited,
                        ref openBranchCount,
                        depth + 1,
                        ref maxDepth,
                        ref rowChecks,
                        ref boundsChecks,
                        ref uninitializedBoundsFallbackCount))
                {
                    Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive recursive hit, returning true");
                    return true;
                }
            }
        }

        rowChecks++;
        Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive checking candidate row, rowChecks={RowChecks}", rowChecks);
        if (candidate.HitTestRowFast(point))
        {
            hit = candidate;
            Log.Information("[ContextMenu] TryHitTestMenuItemRecursive hit candidate={Candidate}", hit);
            return true;
        }

        hit = null!;
        Log.Debug("[ContextMenu] TryHitTestMenuItemRecursive no hit, returning false");
        return false;
    }
}
