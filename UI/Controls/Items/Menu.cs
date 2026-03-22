using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Menu : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Menu>();

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(Menu),
            new FrameworkPropertyMetadata(new Color(22, 30, 44), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(Menu),
            new FrameworkPropertyMetadata(new Color(62, 87, 117), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(Menu),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(Menu),
            new FrameworkPropertyMetadata(
                new Thickness(4f, 2f, 4f, 2f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemSpacingProperty =
        DependencyProperty.Register(
            nameof(ItemSpacing),
            typeof(float),
            typeof(Menu),
            new FrameworkPropertyMetadata(
                2f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    private Panel? _hostPanel;
    private bool _isMenuMode;
    private bool _hostZRaised;
    private int _hostOriginalZIndex;
    private UIElement? _focusBeforeMenuMode;
    private UIElement? _pendingFocusRestore;
    private MenuItem? _activeTopLevelItem;

    public Menu()
    {
        Log.Debug("[Menu] Menu constructed");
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

    public float ItemSpacing
    {
        get => GetValue<float>(ItemSpacingProperty);
        set => SetValue(ItemSpacingProperty, value);
    }

    internal bool IsMenuMode => _isMenuMode;

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        Log.Debug("[Menu] IsItemItsOwnContainerOverride called with item={Item}", item);
        var result = item is MenuItem;
        Log.Debug("[Menu] IsItemItsOwnContainerOverride returning {Result}", result);
        return result;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[Menu] CreateContainerForItemOverride called with item={Item}", item);
        var result = new MenuItem
        {
            Header = item?.ToString() ?? string.Empty
        };
        Log.Debug("[Menu] CreateContainerForItemOverride created MenuItem with Header={Header}", result.Header);
        return result;
    }

    protected override void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[Menu] PrepareContainerForItemOverride called with element={Element}, item={Item}, index={Index}", element, item, index);
        base.PrepareContainerForItemOverride(element, item, index);

        if (element is MenuItem menuItem)
        {
            Log.Debug("[Menu] PrepareContainerForItemOverride setting owner menu on MenuItem");
            menuItem.SetOwnerMenu(this);
        }
        else
        {
            Log.Warning("[Menu] PrepareContainerForItemOverride element is not MenuItem, type={ElementType}", element?.GetType().Name);
        }
    }

    protected override void ClearContainerForItemOverride(UIElement element, object item)
    {
        Log.Debug("[Menu] ClearContainerForItemOverride called with element={Element}, item={Item}", element, item);
        if (element is MenuItem menuItem)
        {
            Log.Debug("[Menu] ClearContainerForItemOverride clearing owner menu on MenuItem");
            menuItem.SetOwnerMenu(null);
        }
        else
        {
            Log.Warning("[Menu] ClearContainerForItemOverride element is not MenuItem, type={ElementType}", element?.GetType().Name);
        }

        base.ClearContainerForItemOverride(element, item);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Menu] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var padding = Padding;
        var border = BorderThickness * 2f;
        var innerWidth = MathF.Max(0f, availableSize.X - padding.Horizontal - border);
        var innerHeight = MathF.Max(0f, availableSize.Y - padding.Vertical - border);

        var totalWidth = 0f;
        var maxHeight = 0f;
        var first = true;
        var topLevelItems = GetTopLevelItems();
        Log.Debug("[Menu] MeasureOverride processing {Count} top-level items", topLevelItems.Count);

        foreach (var child in topLevelItems)
        {
            child.Measure(new Vector2(innerWidth, innerHeight));
            if (!first)
            {
                totalWidth += ItemSpacing;
                Log.Debug("[Menu] MeasureOverride added ItemSpacing={ItemSpacing}, totalWidth now {TotalWidth}", ItemSpacing, totalWidth);
            }

            totalWidth += child.DesiredSize.X;
            maxHeight = MathF.Max(maxHeight, child.DesiredSize.Y);
            first = false;
            Log.Debug("[Menu] MeasureOverride child desiredSize={DesiredSize}, totalWidth={TotalWidth}, maxHeight={MaxHeight}", child.DesiredSize, totalWidth, maxHeight);
        }

        var result = new Vector2(
            totalWidth + padding.Horizontal + border,
            maxHeight + padding.Vertical + border);
        Log.Debug("[Menu] MeasureOverride returning {Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[Menu] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        var padding = Padding;
        var border = BorderThickness;
        var x = LayoutSlot.X + border + padding.Left;
        var y = LayoutSlot.Y + border + padding.Top;
        var height = MathF.Max(0f, finalSize.Y - (border * 2f) - padding.Vertical);

        var topLevelItems = GetTopLevelItems();
        Log.Debug("[Menu] ArrangeOverride arranging {Count} top-level items at x={X}, y={Y}, height={Height}", topLevelItems.Count, x, y, height);

        foreach (var child in topLevelItems)
        {
            var childWidth = child.DesiredSize.X;
            child.Arrange(new LayoutRect(x, y, childWidth, height));
            x += childWidth + ItemSpacing;
            Log.Debug("[Menu] ArrangeOverride arranged child at x={ChildX}, width={ChildWidth}", x - (childWidth + ItemSpacing), childWidth);
        }

        Log.Debug("[Menu] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Menu] OnRender called with LayoutSlot={LayoutSlot}, Background={Background}, Opacity={Opacity}", LayoutSlot, Background, Opacity);
        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);

        if (BorderThickness > 0f)
        {
            Log.Debug("[Menu] OnRender drawing border with thickness={BorderThickness}, brush={BorderBrush}", BorderThickness, BorderBrush);
            UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, BorderThickness, BorderBrush, Opacity);
        }
    }


    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[Menu] OnVisualParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent, newParent);
        base.OnVisualParentChanged(oldParent, newParent);
        RefreshHostSubscriptions();
        Log.Debug("[Menu] OnVisualParentChanged completed, hostPanel={HostPanel}", _hostPanel);
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[Menu] OnLogicalParentChanged called with oldParent={OldParent}, newParent={NewParent}", oldParent, newParent);
        base.OnLogicalParentChanged(oldParent, newParent);
        RefreshHostSubscriptions();
        Log.Debug("[Menu] OnLogicalParentChanged completed, hostPanel={HostPanel}", _hostPanel);
    }

    internal IReadOnlyList<MenuItem> GetTopLevelItems()
    {
        Log.Debug("[Menu] GetTopLevelItems called");
        var result = new List<MenuItem>();
        foreach (var child in ItemContainers)
        {
            if (child is MenuItem menuItem)
            {
                result.Add(menuItem);
            }
        }

        Log.Debug("[Menu] GetTopLevelItems returning {Count} items", result.Count);
        return result;
    }

    internal void EnterMenuMode(MenuItem source, UIElement? previousFocus = null)
    {
        Log.Information("[Menu] EnterMenuMode called with source={Source}, previousFocus={PreviousFocus}", source, previousFocus);
        var topLevel = source.GetTopLevelAncestor();
        var enteredMenuMode = !_isMenuMode;
        Log.Debug("[Menu] EnterMenuMode topLevel={TopLevel}, enteredMenuMode={EnteredMenuMode}, _isMenuMode={IsMenuMode}", topLevel, enteredMenuMode, _isMenuMode);

        if (!_isMenuMode)
        {
            _focusBeforeMenuMode = previousFocus;
            Log.Debug("[Menu] EnterMenuMode storing _focusBeforeMenuMode={FocusBeforeMenuMode}", previousFocus);
        }

        _isMenuMode = true;
        EnsureOnTopOfHost();

        if (enteredMenuMode)
        {
            Log.Information("[Menu] EnterMenuMode triggering menu state mutation notification");
            UiRoot.Current?.NotifyMenuStateMutation();
        }

        _activeTopLevelItem = topLevel;
        Log.Debug("[Menu] EnterMenuMode set _activeTopLevelItem={ActiveTopLevelItem}", topLevel);

        foreach (var item in GetTopLevelItems())
        {
            if (!ReferenceEquals(item, topLevel))
            {
                Log.Debug("[Menu] EnterMenuMode closing submenu for item={Item}", item);
                item.CloseSubmenuRecursive(clearHighlight: true);
            }
        }

        topLevel.IsHighlighted = true;
        Log.Information("[Menu] EnterMenuMode completed, _isMenuMode={IsMenuMode}", _isMenuMode);
    }

    internal void ExitMenuMode()
    {
        Log.Information("[Menu] ExitMenuMode called");
        var exitedMenuMode = _isMenuMode;
        Log.Debug("[Menu] ExitMenuMode exitedMenuMode={ExitedMenuMode}, _isMenuMode={IsMenuMode}", exitedMenuMode, _isMenuMode);

        _isMenuMode = false;
        _activeTopLevelItem = null;
        RestoreHostZIndex();

        if (exitedMenuMode)
        {
            Log.Information("[Menu] ExitMenuMode triggering menu state mutation notification");
            UiRoot.Current?.NotifyMenuStateMutation();
        }

        Log.Information("[Menu] ExitMenuMode completed");
    }

    internal void CloseAllSubmenus(bool restoreFocus)
    {
        Log.Information("[Menu] CloseAllSubmenus called with restoreFocus={RestoreFocus}", restoreFocus);
        var exitedMenuMode = _isMenuMode;
        Log.Debug("[Menu] CloseAllSubmenus exitedMenuMode={ExitedMenuMode}", exitedMenuMode);

        foreach (var item in GetTopLevelItems())
        {
            Log.Debug("[Menu] CloseAllSubmenus closing submenu for item={Item}", item);
            item.CloseSubmenuRecursive(clearHighlight: true);
        }

        _isMenuMode = false;
        _activeTopLevelItem = null;
        RestoreHostZIndex();

        if (restoreFocus)
        {
            _pendingFocusRestore = _focusBeforeMenuMode;
            Log.Debug("[Menu] CloseAllSubmenus setting _pendingFocusRestore={PendingFocusRestore}", _pendingFocusRestore);
        }

        _focusBeforeMenuMode = null;

        if (exitedMenuMode)
        {
            Log.Information("[Menu] CloseAllSubmenus triggering menu state mutation notification");
            UiRoot.Current?.NotifyMenuStateMutation();
        }

        Log.Information("[Menu] CloseAllSubmenus completed");
    }

    internal void CloseAllSubmenus()
    {
        Log.Debug("[Menu] CloseAllSubmenus (no-arg) called");
        CloseAllSubmenus(restoreFocus: false);
    }

    internal void NotifyLeafInvoked(MenuItem source)
    {
        Log.Information("[Menu] NotifyLeafInvoked called with source={Source}", source);
        CloseAllSubmenus(restoreFocus: true);

        if (source.GetTopLevelAncestor() is { } topLevel)
        {
            topLevel.IsHighlighted = false;
            Log.Debug("[Menu] NotifyLeafInvoked cleared highlight on topLevel={TopLevel}", topLevel);
        }

        Log.Information("[Menu] NotifyLeafInvoked completed");
    }

    internal bool MoveAcrossTopLevel(MenuItem current, int delta, bool openSubmenu)
    {
        Log.Information("[Menu] MoveAcrossTopLevel called with current={Current}, delta={Delta}, openSubmenu={OpenSubmenu}", current, delta, openSubmenu);

        var topLevelItems = GetTopLevelItems();
        Log.Debug("[Menu] MoveAcrossTopLevel topLevelItems count={Count}", topLevelItems.Count);

        if (topLevelItems.Count == 0)
        {
            Log.Warning("[Menu] MoveAcrossTopLevel no top-level items, returning false");
            return false;
        }

        var currentTopLevel = current.GetTopLevelAncestor();
        var currentIndex = -1;
        for (var i = 0; i < topLevelItems.Count; i++)
        {
            if (ReferenceEquals(topLevelItems[i], currentTopLevel))
            {
                currentIndex = i;
                Log.Debug("[Menu] MoveAcrossTopLevel found currentIndex={CurrentIndex}", currentIndex);
                break;
            }
        }

        if (currentIndex < 0)
        {
            currentIndex = 0;
            Log.Debug("[Menu] MoveAcrossTopLevel currentIndex was < 0, resetting to 0");
        }

        var nextIndex = (currentIndex + delta) % topLevelItems.Count;
        Log.Debug("[Menu] MoveAcrossTopLevel calculated nextIndex={NextIndex} before wrap fix", nextIndex);

        if (nextIndex < 0)
        {
            nextIndex += topLevelItems.Count;
            Log.Debug("[Menu] MoveAcrossTopLevel wrapped nextIndex to {NextIndex}", nextIndex);
        }

        var target = topLevelItems[nextIndex];
        _activeTopLevelItem = target;
        target.IsHighlighted = true;
        Log.Debug("[Menu] MoveAcrossTopLevel selected target={Target} at index={NextIndex}", target, nextIndex);

        foreach (var item in topLevelItems)
        {
            if (!ReferenceEquals(item, target))
            {
                Log.Debug("[Menu] MoveAcrossTopLevel closing submenu for non-target item={Item}", item);
                item.CloseSubmenuRecursive(clearHighlight: true);
            }
        }

        if (openSubmenu)
        {
            Log.Debug("[Menu] MoveAcrossTopLevel opening submenu on target");
            target.OpenSubmenu(focusFirstItem: false);
            EnterMenuMode(target, _focusBeforeMenuMode);
        }

        Log.Information("[Menu] MoveAcrossTopLevel returning true");
        return true;
    }

    internal void OpenFromHover(MenuItem topLevelItem)
    {
        Log.Debug("[Menu] OpenFromHover called with topLevelItem={TopLevelItem}", topLevelItem);

        if (!_isMenuMode)
        {
            Log.Debug("[Menu] OpenFromHover early return: not in menu mode");
            return;
        }

        foreach (var item in GetTopLevelItems())
        {
            if (ReferenceEquals(item, topLevelItem))
            {
                Log.Debug("[Menu] OpenFromHover highlighting matching item={Item}", item);
                item.IsHighlighted = true;
                _activeTopLevelItem = item;

                var childItems = item.GetChildItemContainersForTraversal();
                Log.Debug("[Menu] OpenFromHover child items count={ChildCount}", childItems.Count);

                if (childItems.Count > 0)
                {
                    item.IsSubmenuOpen = true;
                    Log.Debug("[Menu] OpenFromHover opened submenu");
                }

                continue;
            }

            Log.Debug("[Menu] OpenFromHover closing submenu for non-matching item={Item}", item);
            item.CloseSubmenuRecursive(clearHighlight: true);
        }
    }

    private void RefreshHostSubscriptions()
    {
        Log.Debug("[Menu] RefreshHostSubscriptions called, current _hostPanel={HostPanel}", _hostPanel);

        if (_hostPanel != null)
        {
            Log.Debug("[Menu] RefreshHostSubscriptions restoring host Z index and clearing reference");
            RestoreHostZIndex();
            _hostPanel = null;
        }

        _hostPanel = FindHostPanel();
        Log.Debug("[Menu] RefreshHostSubscriptions found new hostPanel={HostPanel}", _hostPanel);

        if (_hostPanel == null)
        {
            Log.Debug("[Menu] RefreshHostSubscriptions early return: no host panel found");
            return;
        }
    }



    private Panel? FindHostPanel()
    {
        Log.Debug("[Menu] FindHostPanel called, searching from VisualParent={VisualParent}, LogicalParent={LogicalParent}", VisualParent, LogicalParent);

        for (var current = VisualParent ?? LogicalParent;
             current != null;
             current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is Panel panel)
            {
                Log.Debug("[Menu] FindHostPanel found Panel={Panel}", panel);
                return panel;
            }
        }

        Log.Debug("[Menu] FindHostPanel exhausted hierarchy without finding Panel");
        return null;
    }

    private bool IsSelfOrDescendant(UIElement element)
    {
        Log.Debug("[Menu] IsSelfOrDescendant called with element={Element}", element);

        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (ReferenceEquals(current, this))
            {
                Log.Debug("[Menu] IsSelfOrDescendant returning true: element is self or descendant");
                return true;
            }
        }

        Log.Debug("[Menu] IsSelfOrDescendant returning false: element is not self or descendant");
        return false;
    }

    private void EnsureOnTopOfHost()
    {
        Log.Debug("[Menu] EnsureOnTopOfHost called, _hostPanel={HostPanel}, _hostZRaised={HostZRaised}", _hostPanel, _hostZRaised);

        if (_hostPanel == null || _hostZRaised)
        {
            Log.Debug("[Menu] EnsureOnTopOfHost early return: _hostPanel is null or already raised");
            return;
        }

        _hostOriginalZIndex = Panel.GetZIndex(this);
        var topZ = _hostOriginalZIndex;

        foreach (var child in _hostPanel.Children)
        {
            var childZ = Panel.GetZIndex(child);
            topZ = Math.Max(topZ, childZ);
        }

        Log.Debug("[Menu] EnsureOnTopOfHost _hostOriginalZIndex={OriginalZIndex}, topZ={TopZ}", _hostOriginalZIndex, topZ);

        var raisedZ = topZ + 1;
        if (raisedZ != _hostOriginalZIndex)
        {
            Panel.SetZIndex(this, raisedZ);
            _hostZRaised = true;
            Log.Information("[Menu] EnsureOnTopOfHost raised Z index to {RaisedZ}", raisedZ);
        }
        else
        {
            Log.Debug("[Menu] EnsureOnTopOfHost Z index unchanged at {ZIndex}", raisedZ);
        }
    }

    private void RestoreHostZIndex()
    {
        Log.Debug("[Menu] RestoreHostZIndex called, _hostZRaised={HostZRaised}", _hostZRaised);

        if (!_hostZRaised)
        {
            Log.Debug("[Menu] RestoreHostZIndex early return: not raised");
            return;
        }

        Panel.SetZIndex(this, _hostOriginalZIndex);
        _hostZRaised = false;
        Log.Information("[Menu] RestoreHostZIndex restored Z index to {OriginalZIndex}", _hostOriginalZIndex);
    }

    private MenuItem? FindTopLevelAccessKeyTarget(char accessKey)
    {
        Log.Debug("[Menu] FindTopLevelAccessKeyTarget called with accessKey={AccessKey}", accessKey);

        foreach (var item in GetTopLevelItems())
        {
            if (MenuAccessText.TryExtractAccessKey(item.Header, out var key) && key == accessKey)
            {
                Log.Debug("[Menu] FindTopLevelAccessKeyTarget found matching item={Item} with key={Key}", item, key);
                return item;
            }
        }

        Log.Debug("[Menu] FindTopLevelAccessKeyTarget no match found");
        return null;
    }

    internal bool TryHandleAccessKeyFromInput(char accessKey, UIElement? previousFocus)
    {
        Log.Information("[Menu] TryHandleAccessKeyFromInput called with accessKey={AccessKey}, previousFocus={PreviousFocus}", accessKey, previousFocus);

        var target = FindTopLevelAccessKeyTarget(char.ToUpperInvariant(accessKey));
        Log.Debug("[Menu] TryHandleAccessKeyFromInput target={Target}", target);

        if (target == null)
        {
            Log.Debug("[Menu] TryHandleAccessKeyFromInput no target found, returning false");
            return false;
        }

        EnterMenuMode(target, previousFocus);
        target.OpenSubmenu(focusFirstItem: false);
        Log.Information("[Menu] TryHandleAccessKeyFromInput returning true");
        return true;
    }

    internal bool TryHandleKeyDownFromInput(Keys key, ModifierKeys modifiers)
    {
        Log.Debug("[Menu] TryHandleKeyDownFromInput called with key={Key}, modifiers={Modifiers}", key, modifiers);

        if (!_isMenuMode)
        {
            Log.Debug("[Menu] TryHandleKeyDownFromInput early return: not in menu mode");
            return false;
        }

        _ = modifiers;
        var currentTop = GetHighlightedTopLevelItem();
        Log.Debug("[Menu] TryHandleKeyDownFromInput currentTop={CurrentTop}, _activeTopLevelItem={ActiveTopLevelItem}", currentTop, _activeTopLevelItem);

        if (currentTop == null && _activeTopLevelItem != null)
        {
            currentTop = _activeTopLevelItem;
            currentTop.IsHighlighted = true;
            Log.Debug("[Menu] TryHandleKeyDownFromInput adopted _activeTopLevelItem as currentTop");
        }

        currentTop ??= GetFirstTopLevelItem();
        Log.Debug("[Menu] TryHandleKeyDownFromInput after fallback currentTop={CurrentTop}", currentTop);

        if (currentTop == null)
        {
            Log.Warning("[Menu] TryHandleKeyDownFromInput no currentTop available, returning false");
            return false;
        }

        var current = GetDeepestHighlightedItem(currentTop);
        Log.Debug("[Menu] TryHandleKeyDownFromInput deepest highlighted item={Current}", current);

        switch (key)
        {
            case Keys.Escape:
                Log.Information("[Menu] TryHandleKeyDownFromInput handling Escape key");
                CloseAllSubmenus(restoreFocus: true);
                return true;

            case Keys.Left:
                Log.Debug("[Menu] TryHandleKeyDownFromInput handling Left key");
                if (!ReferenceEquals(current, currentTop))
                {
                    if (current.GetParentMenuItem() is { } firstLevelParent &&
                        ReferenceEquals(firstLevelParent, currentTop))
                    {
                        Log.Debug("[Menu] TryHandleKeyDownFromInput Left: moving across top level from submenu");
                        return MoveAcrossTopLevel(currentTop, -1, openSubmenu: true);
                    }

                    return TryMoveLeftWithinSubmenu(current);
                }

                return MoveAcrossTopLevel(currentTop, -1, openSubmenu: true);

            case Keys.Right:
                Log.Debug("[Menu] TryHandleKeyDownFromInput handling Right key");
                if (!ReferenceEquals(current, currentTop))
                {
                    if (current.HasChildItems)
                    {
                        Log.Debug("[Menu] TryHandleKeyDownFromInput Right: opening submenu on current");
                        current.OpenSubmenu(focusFirstItem: true);
                        return true;
                    }

                    if (current.GetParentMenuItem() is { } firstLevelParent &&
                        ReferenceEquals(firstLevelParent, currentTop))
                    {
                        Log.Debug("[Menu] TryHandleKeyDownFromInput Right: moving across top level from submenu");
                        return MoveAcrossTopLevel(currentTop, 1, openSubmenu: true);
                    }

                    Log.Debug("[Menu] TryHandleKeyDownFromInput Right: falling through to MoveAcrossTopLevel");
                    return false;
                }

                return MoveAcrossTopLevel(currentTop, 1, openSubmenu: true);

            case Keys.Down:
                Log.Debug("[Menu] TryHandleKeyDownFromInput handling Down key");
                if (ReferenceEquals(current, currentTop))
                {
                    Log.Debug("[Menu] TryHandleKeyDownFromInput Down: at top level, opening submenu");
                    currentTop.OpenSubmenu(focusFirstItem: true);
                    return true;
                }

                return current.MoveSibling(1);

            case Keys.Up:
                Log.Debug("[Menu] TryHandleKeyDownFromInput handling Up key");
                if (ReferenceEquals(current, currentTop))
                {
                    currentTop.OpenSubmenu(focusFirstItem: false);
                    if (currentTop.GetLastChildMenuItem() is { } last)
                    {
                        last.IsHighlighted = true;
                        Log.Debug("[Menu] TryHandleKeyDownFromInput Up: at top level, opened submenu and highlighted last child");
                        return true;
                    }

                    Log.Debug("[Menu] TryHandleKeyDownFromInput Up: at top level, opened submenu but no last child found");
                    return false;
                }

                return current.MoveSibling(-1);

            case Keys.Enter:
            case Keys.Space:
                Log.Debug("[Menu] TryHandleKeyDownFromInput handling Enter/Space key");
                if (ReferenceEquals(current, currentTop))
                {
                    Log.Debug("[Menu] TryHandleKeyDownFromInput Enter/Space: at top level, opening submenu");
                    currentTop.OpenSubmenu(focusFirstItem: true);
                    return true;
                }

                if (current.HasChildItems)
                {
                    Log.Debug("[Menu] TryHandleKeyDownFromInput Enter/Space: current has children, opening submenu");
                    current.OpenSubmenu(focusFirstItem: true);
                    return true;
                }

                if (current.InvokeLeaf())
                {
                    Log.Debug("[Menu] TryHandleKeyDownFromInput Enter/Space: invoking leaf");
                    NotifyLeafInvoked(current);
                    return true;
                }

                Log.Debug("[Menu] TryHandleKeyDownFromInput Enter/Space: leaf invocation returned false");
                return true;

            default:
                Log.Debug("[Menu] TryHandleKeyDownFromInput unhandled key={Key}, returning false", key);
                return false;
        }
    }

    internal bool TryActivateMenuBarFromKeyboard(UIElement? previousFocus)
    {
        Log.Information("[Menu] TryActivateMenuBarFromKeyboard called with previousFocus={PreviousFocus}", previousFocus);

        var first = GetFirstTopLevelItem();
        Log.Debug("[Menu] TryActivateMenuBarFromKeyboard first={First}", first);

        if (first == null)
        {
            Log.Warning("[Menu] TryActivateMenuBarFromKeyboard no first item, returning false");
            return false;
        }

        EnterMenuMode(first, previousFocus);

        foreach (var item in GetTopLevelItems())
        {
            Log.Debug("[Menu] TryActivateMenuBarFromKeyboard closing submenu for item={Item}", item);
            item.CloseSubmenuRecursive(clearHighlight: true);
        }

        first.IsHighlighted = true;
        _activeTopLevelItem = first;
        Log.Information("[Menu] TryActivateMenuBarFromKeyboard returning true, activated first={First}", first);
        return true;
    }

    internal bool ContainsElement(UIElement element)
    {
        Log.Debug("[Menu] ContainsElement called with element={Element}", element);
        var result = IsSelfOrDescendant(element);
        Log.Debug("[Menu] ContainsElement returning {Result}", result);
        return result;
    }

    internal bool TryConsumePendingFocusRestore(out UIElement? element)
    {
        Log.Debug("[Menu] TryConsumePendingFocusRestore called");
        element = _pendingFocusRestore;
        _pendingFocusRestore = null;
        var result = element != null;
        Log.Debug("[Menu] TryConsumePendingFocusRestore consumed element={Element}, returning {Result}", element, result);
        return result;
    }

    private MenuItem? GetHighlightedTopLevelItem()
    {
        Log.Debug("[Menu] GetHighlightedTopLevelItem called");
        var items = GetTopLevelItems();
        for (var i = 0; i < items.Count; i++)
        {
            if (items[i].IsHighlighted)
            {
                Log.Debug("[Menu] GetHighlightedTopLevelItem found highlighted item={Item} at index={Index}", items[i], i);
                return items[i];
            }
        }

        Log.Debug("[Menu] GetHighlightedTopLevelItem no highlighted item found");
        return null;
    }

    private MenuItem? GetFirstTopLevelItem()
    {
        Log.Debug("[Menu] GetFirstTopLevelItem called");
        var items = GetTopLevelItems();
        var result = items.Count > 0 ? items[0] : null;
        Log.Debug("[Menu] GetFirstTopLevelItem returning {Result}", result);
        return result;
    }

    private static MenuItem GetDeepestHighlightedItem(MenuItem root)
    {
        Log.Debug("[Menu] GetDeepestHighlightedItem called with root={Root}", root);
        var current = root;

        while (current.GetHighlightedChild() is { } child)
        {
            Log.Debug("[Menu] GetDeepestHighlightedItem descending to child={Child}", child);
            current = child;
        }

        Log.Debug("[Menu] GetDeepestHighlightedItem returning {Result}", current);
        return current;
    }

    private bool TryMoveLeftWithinSubmenu(MenuItem current)
    {
        Log.Debug("[Menu] TryMoveLeftWithinSubmenu called with current={Current}", current);

        var parent = current.GetParentMenuItem();
        Log.Debug("[Menu] TryMoveLeftWithinSubmenu parent={Parent}", parent);

        if (parent == null)
        {
            Log.Debug("[Menu] TryMoveLeftWithinSubmenu no parent, returning false");
            return false;
        }

        Log.Debug("[Menu] TryMoveLeftWithinSubmenu closing submenu and highlighting parent");
        current.CloseSubmenuRecursive(clearHighlight: true);
        parent.IsHighlighted = true;
        return true;
    }

}
