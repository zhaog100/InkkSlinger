using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class MenuItem : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MenuItem>();

    public static readonly RoutedEvent ClickEvent =
        new(nameof(Click), RoutingStrategy.Bubble);

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(string),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty InputGestureTextProperty =
        DependencyProperty.Register(
            nameof(InputGestureText),
            typeof(string),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(new Color(0, 0, 0, 0), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HighlightBackgroundProperty =
        DependencyProperty.Register(
            nameof(HighlightBackground),
            typeof(Color),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(new Color(51, 84, 124), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty OpenBackgroundProperty =
        DependencyProperty.Register(
            nameof(OpenBackground),
            typeof(Color),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(new Color(44, 70, 103), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(
                new Thickness(10f, 6f, 10f, 6f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty SubmenuBackgroundProperty =
        DependencyProperty.Register(
            nameof(SubmenuBackground),
            typeof(Color),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(new Color(25, 34, 48), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SubmenuBorderBrushProperty =
        DependencyProperty.Register(
            nameof(SubmenuBorderBrush),
            typeof(Color),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(new Color(62, 87, 117), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SubmenuBorderThicknessProperty =
        DependencyProperty.Register(
            nameof(SubmenuBorderThickness),
            typeof(float),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public static readonly DependencyProperty IsSubmenuOpenProperty =
        DependencyProperty.Register(
            nameof(IsSubmenuOpen),
            typeof(bool),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is MenuItem menuItem)
                    {
                        menuItem.OnIsSubmenuOpenChanged(args.NewValue is bool value && value);
                    }
                }));

    public static readonly DependencyProperty IsHighlightedProperty =
        DependencyProperty.Register(
            nameof(IsHighlighted),
            typeof(bool),
            typeof(MenuItem),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    private float _submenuWidth;
    private float _submenuContentHeight;
    private float _submenuVisibleHeight;
    private LayoutRect _submenuBounds;
    private float _submenuScrollOffset;
    private bool _submenuOpensLeft;
    private bool? _submenuDirectionBiasLeft;

    public MenuItem()
    {
        Log.Debug("[MenuItem] MenuItem constructed, RecognizesAccessKey=True");
        RecognizesAccessKey = true;
    }

    public event EventHandler<RoutedSimpleEventArgs> Click
    {
        add { Log.Debug("[MenuItem] Click event handler added"); AddHandler(ClickEvent, value); }
        remove { Log.Debug("[MenuItem] Click event handler removed"); RemoveHandler(ClickEvent, value); }
    }

    public string Header
    {
        get => GetValue<string>(HeaderProperty) ?? string.Empty;
        set
        {
            Log.Debug("[MenuItem] Header set to=\"{Header}\"", value);
            SetValue(HeaderProperty, value);
        }
    }

    public string InputGestureText
    {
        get => GetValue<string>(InputGestureTextProperty) ?? string.Empty;
        set
        {
            Log.Debug("[MenuItem] InputGestureText set to=\"{InputGestureText}\"", value);
            SetValue(InputGestureTextProperty, value);
        }
    }

    public new Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set
        {
            Log.Debug("[MenuItem] Foreground set to={Foreground}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set
        {
            Log.Debug("[MenuItem] Background set to={Background}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public Color HighlightBackground
    {
        get => GetValue<Color>(HighlightBackgroundProperty);
        set
        {
            Log.Debug("[MenuItem] HighlightBackground set to={HighlightBackground}", value);
            SetValue(HighlightBackgroundProperty, value);
        }
    }

    public Color OpenBackground
    {
        get => GetValue<Color>(OpenBackgroundProperty);
        set
        {
            Log.Debug("[MenuItem] OpenBackground set to={OpenBackground}", value);
            SetValue(OpenBackgroundProperty, value);
        }
    }

    public new Thickness Padding
    {
        get => GetValue<Thickness>(PaddingProperty);
        set
        {
            Log.Debug("[MenuItem] Padding set to={Padding}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public Color SubmenuBackground
    {
        get => GetValue<Color>(SubmenuBackgroundProperty);
        set
        {
            Log.Debug("[MenuItem] SubmenuBackground set to={SubmenuBackground}", value);
            SetValue(SubmenuBackgroundProperty, value);
        }
    }

    public Color SubmenuBorderBrush
    {
        get => GetValue<Color>(SubmenuBorderBrushProperty);
        set
        {
            Log.Debug("[MenuItem] SubmenuBorderBrush set to={SubmenuBorderBrush}", value);
            SetValue(SubmenuBorderBrushProperty, value);
        }
    }

    public float SubmenuBorderThickness
    {
        get => GetValue<float>(SubmenuBorderThicknessProperty);
        set
        {
            Log.Debug("[MenuItem] SubmenuBorderThickness set to={SubmenuBorderThickness}", value);
            SetValue(SubmenuBorderThicknessProperty, value);
        }
    }

    public bool IsSubmenuOpen
    {
        get => GetValue<bool>(IsSubmenuOpenProperty);
        set
        {
            Log.Debug("[MenuItem] IsSubmenuOpen set to={IsSubmenuOpen}", value);
            SetValue(IsSubmenuOpenProperty, value);
        }
    }

    public bool IsHighlighted
    {
        get => GetValue<bool>(IsHighlightedProperty);
        internal set
        {
            Log.Debug("[MenuItem] IsHighlighted set to={IsHighlighted}", value);
            SetValue(IsHighlightedProperty, value);
        }
    }

    internal Menu? OwnerMenu { get; private set; }

    internal ContextMenu? OwnerContextMenu { get; private set; }

    internal bool HasChildItems => ItemContainers.Count > 0;

    protected override bool IncludeGeneratedChildrenInVisualTree => IsSubmenuOpen;

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        var result = item is MenuItem;
        Log.Debug("[MenuItem] IsItemItsOwnContainerOverride item={Item} result={Result}", item, result);
        return result;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[MenuItem] CreateContainerForItemOverride item={Item}", item);
        var container = new MenuItem
        {
            Header = item?.ToString() ?? string.Empty
        };
        Log.Debug("[MenuItem] CreateContainerForItemOverride created container with Header=\"{Header}\"", container.Header);
        return container;
    }

    protected override void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[MenuItem] PrepareContainerForItemOverride element={Element} item={Item} index={Index}", element, item, index);
        base.PrepareContainerForItemOverride(element, item, index);

        if (element is MenuItem menuItem)
        {
            Log.Debug("[MenuItem] PrepareContainerForItemOverride setting owner menu, OwnerMenu={OwnerMenu}", OwnerMenu);
            menuItem.SetOwnerMenu(OwnerMenu);
        }
    }

    protected override void ClearContainerForItemOverride(UIElement element, object item)
    {
        Log.Debug("[MenuItem] ClearContainerForItemOverride element={Element} item={Item}", element, item);
        if (element is MenuItem menuItem)
        {
            Log.Debug("[MenuItem] ClearContainerForItemOverride clearing owner menu");
            menuItem.SetOwnerMenu(null);
        }

        base.ClearContainerForItemOverride(element, item);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[MenuItem] MeasureOverride availableSize={AvailableSize}", availableSize);
        var padding = Padding;
        var headerTextWidth = MeasureTextWidth(GetDisplayHeaderText());
        var gestureText = GetEffectiveInputGestureText();
        var gestureTextWidth = string.IsNullOrWhiteSpace(gestureText) ? 0f : MeasureTextWidth(gestureText) + 14f;
        var glyphWidth = HasChildItems ? 12f : 0f;

        var rowWidth = MathF.Max(20f, headerTextWidth + gestureTextWidth + glyphWidth + padding.Horizontal);
        var rowHeight = MathF.Max(20f, GetLineHeight() + padding.Vertical);

        Log.Debug("[MenuItem] MeasureOverride headerTextWidth={HeaderTextWidth} gestureTextWidth={GestureTextWidth} glyphWidth={GlyphWidth} rowWidth={RowWidth} rowHeight={RowHeight}",
            headerTextWidth, gestureTextWidth, glyphWidth, rowWidth, rowHeight);

        _submenuWidth = 0f;
        _submenuContentHeight = 0f;
        _submenuVisibleHeight = 0f;

        var childCount = 0;
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is not MenuItem child)
            {
                continue;
            }

            child.Measure(availableSize);
            _submenuWidth = MathF.Max(_submenuWidth, child.DesiredSize.X);
            _submenuContentHeight += child.DesiredSize.Y;
            childCount++;
        }

        Log.Debug("[MenuItem] MeasureOverride measured {ChildCount} child MenuItems, _submenuWidth={SubmenuWidth} _submenuContentHeight={SubmenuContentHeight}",
            childCount, _submenuWidth, _submenuContentHeight);

        _submenuWidth = MathF.Max(_submenuWidth, rowWidth);
        Log.Debug("[MenuItem] MeasureOverride returning rowWidth={RowWidth} rowHeight={RowHeight}", rowWidth, rowHeight);
        return new Vector2(rowWidth, rowHeight);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[MenuItem] ArrangeOverride finalSize={FinalSize} IsSubmenuOpen={IsSubmenuOpen} HasChildItems={HasChildItems}", finalSize, IsSubmenuOpen, HasChildItems);
        if (!IsSubmenuOpen || !HasChildItems)
        {
            Log.Debug("[MenuItem] ArrangeOverride early exit: submenu closed or no children");
            _submenuBounds = default;
            _submenuVisibleHeight = 0f;
            return finalSize;
        }

        var workArea = ResolveWorkAreaBounds();
        Log.Debug("[MenuItem] ArrangeOverride workArea={WorkArea}", workArea);
        var isTopLevelItem = IsTopLevelItem();
        Log.Debug("[MenuItem] ArrangeOverride isTopLevelItem={IsTopLevelItem}", isTopLevelItem);
        var preferredRightX = isTopLevelItem
            ? LayoutSlot.X
            : LayoutSlot.X + LayoutSlot.Width;
        var preferredLeftX = LayoutSlot.X - _submenuWidth;
        var preferredY = isTopLevelItem
            ? LayoutSlot.Y + LayoutSlot.Height
            : LayoutSlot.Y;

        var parentItem = GetParentMenuItem();
        var inheritedDirectionLeft = !isTopLevelItem &&
                                     ((parentItem?._submenuDirectionBiasLeft).GetValueOrDefault(parentItem?._submenuOpensLeft == true));
        var preferLeftFromParentDirection = inheritedDirectionLeft;
        _submenuOpensLeft = preferLeftFromParentDirection;
        Log.Debug("[MenuItem] ArrangeOverride inheritedDirectionLeft={InheritedDirectionLeft} _submenuOpensLeft={SubmenuOpensLeft}",
            inheritedDirectionLeft, _submenuOpensLeft);

        var primaryX = preferLeftFromParentDirection ? preferredLeftX : preferredRightX;
        var secondaryX = preferLeftFromParentDirection ? preferredRightX : preferredLeftX;
        var submenuX = primaryX;

        if (!isTopLevelItem)
        {
            var primaryOverflow = ComputeHorizontalOverflow(primaryX, _submenuWidth, workArea);
            var secondaryOverflow = ComputeHorizontalOverflow(secondaryX, _submenuWidth, workArea);
            Log.Debug("[MenuItem] ArrangeOverride non-top-level primaryOverflow={PrimaryOverflow} secondaryOverflow={SecondaryOverflow}",
                primaryOverflow, secondaryOverflow);
            if (primaryOverflow > 0f && secondaryOverflow <= primaryOverflow)
            {
                submenuX = secondaryX;
                _submenuOpensLeft = !preferLeftFromParentDirection;
                Log.Debug("[MenuItem] ArrangeOverride switched to secondaryX, _submenuOpensLeft={SubmenuOpensLeft}", _submenuOpensLeft);
            }

            var rightSpace = MathF.Max(0f, (workArea.X + workArea.Width) - (LayoutSlot.X + LayoutSlot.Width));
            var leftSpace = MathF.Max(0f, LayoutSlot.X - workArea.X);
            Log.Debug("[MenuItem] ArrangeOverride rightSpace={RightSpace} leftSpace={LeftSpace}", rightSpace, leftSpace);
            if (!_submenuOpensLeft &&
                rightSpace + 0.5f < _submenuWidth &&
                leftSpace > rightSpace)
            {
                submenuX = preferredLeftX;
                _submenuOpensLeft = true;
                Log.Debug("[MenuItem] ArrangeOverride flipped to left due to space check, _submenuOpensLeft={SubmenuOpensLeft}", _submenuOpensLeft);
            }
            else if (_submenuOpensLeft &&
                     leftSpace + 0.5f < _submenuWidth &&
                     rightSpace > leftSpace)
            {
                submenuX = preferredRightX;
                _submenuOpensLeft = false;
                Log.Debug("[MenuItem] ArrangeOverride flipped to right due to space check, _submenuOpensLeft={SubmenuOpensLeft}", _submenuOpensLeft);
            }
        }

        var overflowAdjustedX = false;
        if (submenuX + _submenuWidth > workArea.X + workArea.Width)
        {
            submenuX = MathF.Max(workArea.X, (workArea.X + workArea.Width) - _submenuWidth);
            overflowAdjustedX = true;
            Log.Debug("[MenuItem] ArrangeOverride adjusted X to fit workArea, submenuX={SubmenuX}", submenuX);
        }
        else if (submenuX < workArea.X)
        {
            submenuX = workArea.X;
            overflowAdjustedX = true;
            Log.Debug("[MenuItem] ArrangeOverride adjusted X to workArea.X, submenuX={SubmenuX}", submenuX);
        }

        _submenuVisibleHeight = MathF.Min(_submenuContentHeight, workArea.Height);
        var maxSubmenuY = workArea.Y + MathF.Max(0f, workArea.Height - _submenuVisibleHeight);
        var submenuY = Math.Clamp(preferredY, workArea.Y, maxSubmenuY);
        var overflowAdjustedY = MathF.Abs(submenuY - preferredY) > 0.01f;

        var maxX = workArea.X + MathF.Max(0f, workArea.Width - _submenuWidth);
        var overflowAdjusted = overflowAdjustedX || overflowAdjustedY;
        var obstaclesForInitialPlacement = GatherOpenAncestorSubmenuBounds();
        var overlapsExistingOpenPanels = HasPanelOverlap(
            new LayoutRect(submenuX, submenuY, _submenuWidth, _submenuVisibleHeight),
            obstaclesForInitialPlacement);
        Log.Debug("[MenuItem] ArrangeOverride overflowAdjusted={OverflowAdjusted} overlapsExistingOpenPanels={OverlapsExistingOpenPanels}",
            overflowAdjusted, overlapsExistingOpenPanels);

        if (!isTopLevelItem &&
            (overflowAdjusted || overlapsExistingOpenPanels) &&
            parentItem is { } parentMenuItem)
        {
            Log.Information("[MenuItem] ArrangeOverride entering overflow/collision branch");
            // Overflow/collision rule:
            // 1) Keep a sticky branch direction, with hard edge-based flips.
            // 2) Start from one row below the expanding item.
            // 3) If still overlapping ancestor open panels, step down by row height.
            var branchPrefersLeft = _submenuDirectionBiasLeft ?? inheritedDirectionLeft;
            var rightSpace = MathF.Max(0f, (workArea.X + workArea.Width) - (LayoutSlot.X + LayoutSlot.Width));
            var leftSpace = MathF.Max(0f, LayoutSlot.X - workArea.X);
            Log.Debug("[MenuItem] ArrangeOverride branchPrefersLeft={BranchPrefersLeft} rightSpace={RightSpace} leftSpace={LeftSpace}",
                branchPrefersLeft, rightSpace, leftSpace);
            if (!branchPrefersLeft &&
                rightSpace + 0.5f < _submenuWidth &&
                leftSpace > rightSpace)
            {
                branchPrefersLeft = true;
            }
            else if (branchPrefersLeft &&
                     leftSpace + 0.5f < _submenuWidth &&
                     rightSpace > leftSpace)
            {
                branchPrefersLeft = false;
            }

            // If current direction still collides while opposite doesn't, flip branch.
            var sameDirRawX = branchPrefersLeft ? preferredLeftX : preferredRightX;
            var oppositeDirRawX = branchPrefersLeft ? preferredRightX : preferredLeftX;
            var sameDirX = Math.Clamp(sameDirRawX, workArea.X, maxX);
            var oppositeDirX = Math.Clamp(oppositeDirRawX, workArea.X, maxX);
            var underRowYProbe = Math.Clamp(LayoutSlot.Y + LayoutSlot.Height, workArea.Y, maxSubmenuY);
            var obstacles = GatherOpenAncestorSubmenuBounds();
            var sameCollides = HasPanelOverlap(new LayoutRect(sameDirX, underRowYProbe, _submenuWidth, _submenuVisibleHeight), obstacles);
            var oppositeCollides = HasPanelOverlap(new LayoutRect(oppositeDirX, underRowYProbe, _submenuWidth, _submenuVisibleHeight), obstacles);
            Log.Debug("[MenuItem] ArrangeOverride sameCollides={SameCollides} oppositeCollides={OppositeCollides}", sameCollides, oppositeCollides);
            if (sameCollides && !oppositeCollides)
            {
                branchPrefersLeft = !branchPrefersLeft;
                Log.Debug("[MenuItem] ArrangeOverride flipped branch direction due to collision check");
            }

            var branchRawX = branchPrefersLeft ? preferredLeftX : preferredRightX;
            submenuX = Math.Clamp(branchRawX, workArea.X, maxX);
            _submenuOpensLeft = branchPrefersLeft;
            _submenuDirectionBiasLeft = branchPrefersLeft;

            var stepY = MathF.Max(1f, LayoutSlot.Height);
            submenuY = Math.Clamp(LayoutSlot.Y + LayoutSlot.Height, workArea.Y, maxSubmenuY);
            const int maxSteps = 6;
            var stepCount = 0;
            while (stepCount < maxSteps &&
                   HasPanelOverlap(new LayoutRect(submenuX, submenuY, _submenuWidth, _submenuVisibleHeight), obstacles))
            {
                var nextY = MathF.Min(maxSubmenuY, submenuY + stepY);
                if (nextY <= submenuY + 0.01f)
                {
                    Log.Debug("[MenuItem] ArrangeOverride step loop early exit at stepCount={StepCount}", stepCount);
                    break;
                }

                submenuY = nextY;
                stepCount++;
                Log.Debug("[MenuItem] ArrangeOverride stepped submenuY={SubmenuY} stepCount={StepCount}", submenuY, stepCount);
            }
            Log.Debug("[MenuItem] ArrangeOverride overflow branch complete: submenuX={SubmenuX} submenuY={SubmenuY} _submenuOpensLeft={SubmenuOpensLeft}",
                submenuX, submenuY, _submenuOpensLeft);
        }
        else
        {
            _submenuDirectionBiasLeft = null;
            Log.Debug("[MenuItem] ArrangeOverride cleared _submenuDirectionBiasLeft");
        }

        submenuX = Math.Clamp(submenuX, workArea.X, maxX);
        submenuY = Math.Clamp(submenuY, workArea.Y, maxSubmenuY);
        var maxScroll = MathF.Max(0f, _submenuContentHeight - _submenuVisibleHeight);
        _submenuScrollOffset = Math.Clamp(_submenuScrollOffset, 0f, maxScroll);

        var currentY = submenuY - _submenuScrollOffset;
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is not MenuItem child)
            {
                continue;
            }

            var childHeight = child.DesiredSize.Y;
            child.Arrange(new LayoutRect(submenuX, currentY, _submenuWidth, childHeight));
            currentY += childHeight;
        }

        _submenuBounds = new LayoutRect(submenuX, submenuY, _submenuWidth, _submenuVisibleHeight);
        Log.Debug("[MenuItem] ArrangeOverride complete, _submenuBounds={SubmenuBounds}", _submenuBounds);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[MenuItem] OnRender called");
        var hasStyleDrivenBackground = GetValueSource(BackgroundProperty) != DependencyPropertyValueSource.Default;
        var rowBackground = hasStyleDrivenBackground
            ? Background
            : (IsSubmenuOpen
                ? OpenBackground
                : (IsHighlighted ? HighlightBackground : Background));

        if (rowBackground.A > 0)
        {
            UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, rowBackground, Opacity);
        }

        if (IsSubmenuOpen && HasChildItems)
        {
            Log.Debug("[MenuItem] OnRender drawing submenu background and border, SubmenuBorderThickness={SubmenuBorderThickness}",
                SubmenuBorderThickness);
            UiDrawing.DrawFilledRect(spriteBatch, _submenuBounds, SubmenuBackground, Opacity);
            if (SubmenuBorderThickness > 0f)
            {
                UiDrawing.DrawRectStroke(spriteBatch, _submenuBounds, SubmenuBorderThickness, SubmenuBorderBrush, Opacity);
            }

            if (HasScrollableSubmenu)
            {
                Log.Debug("[MenuItem] OnRender drawing submenu scroll hints");
                DrawSubmenuScrollHints(spriteBatch);
            }
        }

        var padding = Padding;
        var textX = LayoutSlot.X + padding.Left;
        var textY = LayoutSlot.Y + ((LayoutSlot.Height - GetLineHeight()) / 2f);
        var displayText = GetDisplayHeaderText();
        Log.Debug("[MenuItem] OnRender drawing header text=\"{DisplayText}\" at ({TextX},{TextY})", displayText, textX, textY);
        UiTextRenderer.DrawString(spriteBatch, this, displayText, new Vector2(textX, textY), Foreground * Opacity, FontSize, opaqueBackground: true);

        var gestureText = GetEffectiveInputGestureText();
        if (!string.IsNullOrWhiteSpace(gestureText) && !IsTopLevelItem())
        {
            var gestureWidth = MeasureTextWidth(gestureText);
            var gestureX = LayoutSlot.X + LayoutSlot.Width - padding.Right - gestureWidth - (HasChildItems ? 12f : 0f);
            Log.Debug("[MenuItem] OnRender drawing gesture text=\"{GestureText}\" at ({GestureX},{TextY})", gestureText, gestureX, textY);
            UiTextRenderer.DrawString(spriteBatch, this, gestureText, new Vector2(gestureX, textY), Foreground * Opacity, FontSize, opaqueBackground: true);
        }

        if (HasChildItems && !IsTopLevelItem())
        {
            var arrowCenter = new Vector2(LayoutSlot.X + LayoutSlot.Width - padding.Right - 6f, LayoutSlot.Y + (LayoutSlot.Height / 2f));
            Log.Debug("[MenuItem] OnRender drawing submenu arrow at {ArrowCenter}, _submenuOpensLeft={SubmenuOpensLeft}",
                arrowCenter, _submenuOpensLeft);
            DrawSubmenuArrow(spriteBatch, arrowCenter);
        }
    }

    internal void SetOwnerMenu(Menu? ownerMenu)
    {
        Log.Debug("[MenuItem] SetOwnerMenu called with ownerMenu={OwnerMenu}", ownerMenu != null ? "Menu" : "null");
        OwnerMenu = ownerMenu;
        OwnerContextMenu = null;

        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is MenuItem child)
            {
                child.SetOwnerMenu(ownerMenu);
            }
        }
        Log.Debug("[MenuItem] SetOwnerMenu propagated to {Count} children", ItemContainers.Count);
    }

    internal void SetOwnerContextMenu(ContextMenu? ownerContextMenu)
    {
        Log.Debug("[MenuItem] SetOwnerContextMenu called with ownerContextMenu={OwnerContextMenu}",
            ownerContextMenu != null ? "ContextMenu" : "null");
        OwnerContextMenu = ownerContextMenu;
        OwnerMenu = null;

        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is MenuItem child)
            {
                child.SetOwnerContextMenu(ownerContextMenu);
            }
        }
        Log.Debug("[MenuItem] SetOwnerContextMenu propagated to {Count} children", ItemContainers.Count);
    }

    internal void OpenSubmenu(bool focusFirstItem)
    {
        Log.Debug("[MenuItem] OpenSubmenu focusFirstItem={FocusFirstItem} HasChildItems={HasChildItems}", focusFirstItem, HasChildItems);
        if (!HasChildItems)
        {
            Log.Debug("[MenuItem] OpenSubmenu early exit: no child items");
            return;
        }

        if (GetParentMenuItem() is { } parent)
        {
            Log.Debug("[MenuItem] OpenSubmenu opening from parent hover");
            parent.OpenChildFromHover(this);
        }

        IsSubmenuOpen = true;
        IsHighlighted = true;
        Log.Information("[MenuItem] OpenSubmenu opened, IsSubmenuOpen=True IsHighlighted=True");

        if (focusFirstItem)
        {
            var firstChildFound = false;
            for (var i = 0; i < ItemContainers.Count; i++)
            {
                if (ItemContainers[i] is not MenuItem child)
                {
                    continue;
                }

                if (!firstChildFound)
                {
                    child.IsHighlighted = true;
                    firstChildFound = true;
                    Log.Debug("[MenuItem] OpenSubmenu highlighted first child at index {Index}", i);
                    continue;
                }

                child.IsHighlighted = false;
            }
        }
    }

    internal void CloseSubmenuRecursive(bool clearHighlight)
    {
        Log.Debug("[MenuItem] CloseSubmenuRecursive clearHighlight={ClearHighlight} ItemContainers.Count={Count}",
            clearHighlight, ItemContainers.Count);
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is not MenuItem child)
            {
                continue;
            }

            child.CloseSubmenuRecursive(clearHighlight);
            if (clearHighlight)
            {
                child.IsHighlighted = false;
            }
        }

        IsSubmenuOpen = false;
        Log.Debug("[MenuItem] CloseSubmenuRecursive closed this item, IsSubmenuOpen=False");
        if (clearHighlight)
        {
            IsHighlighted = false;
            Log.Debug("[MenuItem] CloseSubmenuRecursive cleared highlight");
        }
    }

    internal MenuItem GetTopLevelAncestor()
    {
        Log.Debug("[MenuItem] GetTopLevelAncestor called");
        var current = this;
        var iterations = 0;
        while (current.GetParentMenuItem() is { } parent)
        {
            current = parent;
            iterations++;
        }
        Log.Debug("[MenuItem] GetTopLevelAncestor found ancestor after {Iterations} iterations", iterations);
        return current;
    }

    private bool IsTopLevelItem()
    {
        var result = (VisualParent is Menu || LogicalParent is Menu) &&
               OwnerContextMenu == null;
        Log.Debug("[MenuItem] IsTopLevelItem result={Result} VisualParent={VisualParent} LogicalParent={LogicalParent} OwnerContextMenu={OwnerContextMenu}",
            result, VisualParent?.GetType().Name ?? "null", LogicalParent?.GetType().Name ?? "null", OwnerContextMenu != null ? "ContextMenu" : "null");
        return result;
    }

    private void OnIsSubmenuOpenChanged(bool isOpen)
    {
        Log.Debug("[MenuItem] OnIsSubmenuOpenChanged isOpen={IsOpen}", isOpen);
        if (!isOpen)
        {
            for (var i = 0; i < ItemContainers.Count; i++)
            {
                if (ItemContainers[i] is MenuItem child)
                {
                    child.CloseSubmenuRecursive(clearHighlight: true);
                }
            }

            _submenuScrollOffset = 0f;
            _submenuDirectionBiasLeft = null;
            Log.Debug("[MenuItem] OnIsSubmenuOpenChanged closed all children, reset scroll and direction bias");
        }
    }

    internal MenuItem? GetParentMenuItem()
    {
        var result = VisualParent as MenuItem ?? LogicalParent as MenuItem;
        Log.Debug("[MenuItem] GetParentMenuItem result={Result}", result != null ? "MenuItem" : "null");
        return result;
    }

    internal IReadOnlyList<MenuItem> GetChildMenuItems()
    {
        var children = new List<MenuItem>();
        var count = 0;
        foreach (var child in ItemContainers)
        {
            if (child is MenuItem menuItem)
            {
                children.Add(menuItem);
                count++;
            }
        }
        Log.Debug("[MenuItem] GetChildMenuItems returning {Count} children", count);
        return children;
    }

    internal bool MoveSibling(int delta)
    {
        Log.Debug("[MenuItem] MoveSibling delta={Delta}", delta);
        var parent = GetParentMenuItem();
        if (parent == null)
        {
            Log.Debug("[MenuItem] MoveSibling early exit: no parent");
            return false;
        }

        var siblings = parent.GetChildMenuItems();
        if (siblings.Count == 0)
        {
            Log.Debug("[MenuItem] MoveSibling early exit: no siblings");
            return false;
        }

        var index = -1;
        for (var i = 0; i < siblings.Count; i++)
        {
            if (ReferenceEquals(siblings[i], this))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
        {
            Log.Warning("[MenuItem] MoveSibling this item not found in siblings list");
            return false;
        }

        var nextIndex = (index + delta) % siblings.Count;
        if (nextIndex < 0)
        {
            nextIndex += siblings.Count;
        }

        Log.Debug("[MenuItem] MoveSibling from index={Index} to nextIndex={NextIndex}", index, nextIndex);
        var target = siblings[nextIndex];
        foreach (var sibling in siblings)
        {
            if (!ReferenceEquals(sibling, target))
            {
                sibling.CloseSubmenuRecursive(clearHighlight: true);
            }
        }

        target.IsHighlighted = true;
        Log.Information("[MenuItem] MoveSibling highlighted target at index {NextIndex}", nextIndex);
        return true;
    }

    internal void OpenChildFromHover(MenuItem hoveredChild)
    {
        Log.Debug("[MenuItem] OpenChildFromHover hoveredChild={HoveredChild}", hoveredChild != null ? "MenuItem" : "null");
        if (ReferenceEquals(GetHighlightedChild(), hoveredChild) &&
            (!hoveredChild.HasChildItems || hoveredChild.IsSubmenuOpen))
        {
            Log.Debug("[MenuItem] OpenChildFromHover early exit: child already highlighted or has open submenu");
            return;
        }

        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is not MenuItem child)
            {
                continue;
            }

            if (ReferenceEquals(child, hoveredChild))
            {
                child.IsHighlighted = true;
                Log.Debug("[MenuItem] OpenChildFromHover highlighted hoveredChild");
                if (child.HasChildItems)
                {
                    child.IsSubmenuOpen = true;
                    Log.Information("[MenuItem] OpenChildFromHover opened submenu for hoveredChild");
                }

                continue;
            }

            if (child.IsSubmenuOpen || child.IsHighlighted)
            {
                Log.Debug("[MenuItem] OpenChildFromHover closing child at index {Index} IsSubmenuOpen={IsSubmenuOpen} IsHighlighted={IsHighlighted}",
                    i, child.IsSubmenuOpen, child.IsHighlighted);
                child.CloseSubmenuRecursive(clearHighlight: true);
            }
        }
    }

    private void RaiseClick()
    {
        Log.Debug("[MenuItem] RaiseClick raising ClickEvent");
        RaiseRoutedEvent(ClickEvent, new RoutedSimpleEventArgs(ClickEvent));
    }

    internal bool InvokeLeaf()
    {
        Log.Debug("[MenuItem] InvokeLeaf called");
        RaiseClick();
        UiRoot.Current?.Automation.NotifyInvoke(this);

        if (Command == null)
        {
            Log.Debug("[MenuItem] InvokeLeaf early exit: no command");
            return true;
        }

        var result = CommandSourceExecution.TryExecute(this, this);
        Log.Information("[MenuItem] InvokeLeaf command executed, result={Result}", result);
        return result;
    }

    private float MeasureTextWidth(string text)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            Log.Debug("[MenuItem] MeasureTextWidth early exit: text is null/empty/whitespace");
            return 0f;
        }

        var result = UiTextRenderer.MeasureWidth(this, text, FontSize);
        Log.Debug("[MenuItem] MeasureTextWidth text=\"{Text}\" result={Result}", text, result);
        return result;
    }

    private float GetLineHeight()
    {
        var result = UiTextRenderer.GetLineHeight(this, FontSize);
        Log.Debug("[MenuItem] GetLineHeight result={Result}", result);
        return result;
    }

    private void DrawSubmenuArrow(SpriteBatch spriteBatch, Vector2 center)
    {
        var color = Foreground * Opacity;
        Log.Debug("[MenuItem] DrawSubmenuArrow center={Center} _submenuOpensLeft={SubmenuOpensLeft}", center, _submenuOpensLeft);
        if (_submenuOpensLeft)
        {
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X + 2f, center.Y - 3f, 1f, 7f), color, 1f);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X + 1f, center.Y - 2f, 1f, 5f), color, 1f);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X, center.Y - 1f, 1f, 3f), color, 1f);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - 1f, center.Y, 1f, 1f), color, 1f);
            Log.Debug("[MenuItem] DrawSubmenuArrow drew arrow pointing left");
            return;
        }

        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - 2f, center.Y - 3f, 1f, 7f), color, 1f);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - 1f, center.Y - 2f, 1f, 5f), color, 1f);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X, center.Y - 1f, 1f, 3f), color, 1f);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X + 1f, center.Y, 1f, 1f), color, 1f);
        Log.Debug("[MenuItem] DrawSubmenuArrow drew arrow pointing right");
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        if (IsSubmenuOpen && HasScrollableSubmenu)
        {
            clipRect = UnionRects(LayoutSlot, _submenuBounds);
            Log.Debug("[MenuItem] TryGetClipRect returning true with clipRect={ClipRect}", clipRect);
            return true;
        }

        var result = base.TryGetClipRect(out clipRect);
        Log.Debug("[MenuItem] TryGetClipRect falling back to base, result={Result} clipRect={ClipRect}", result, clipRect);
        return result;
    }

    private LayoutRect ResolveWorkAreaBounds()
    {
        if (OwnerContextMenu != null)
        {
            var bounds = OwnerContextMenu.GetWorkAreaBounds();
            Log.Debug("[MenuItem] ResolveWorkAreaBounds from OwnerContextMenu bounds={Bounds}", bounds);
            return bounds;
        }

        if (OwnerMenu?.VisualParent is FrameworkElement host)
        {
            var bounds = host.LayoutSlot;
            Log.Debug("[MenuItem] ResolveWorkAreaBounds from OwnerMenu host bounds={Bounds}", bounds);
            return bounds;
        }

        var defaultBounds = new LayoutRect(0f, 0f, MathF.Max(1f, LayoutSlot.Width), MathF.Max(1f, LayoutSlot.Height));
        Log.Debug("[MenuItem] ResolveWorkAreaBounds using default bounds={Bounds}", defaultBounds);
        return defaultBounds;
    }

    private bool HasScrollableSubmenu => IsSubmenuOpen && HasChildItems && _submenuContentHeight - _submenuVisibleHeight > 0.5f;

    private bool IsPointInsideOpenSubmenu(Vector2 point)
    {
        var result = point.X >= _submenuBounds.X &&
               point.X <= _submenuBounds.X + _submenuBounds.Width &&
               point.Y >= _submenuBounds.Y &&
               point.Y <= _submenuBounds.Y + _submenuBounds.Height;
        Log.Debug("[MenuItem] IsPointInsideOpenSubmenu point={Point} result={Result}", point, result);
        return result;
    }

    private bool TryAdjustSubmenuScrollOffset(float delta)
    {
        var maxScroll = MathF.Max(0f, _submenuContentHeight - _submenuVisibleHeight);
        if (maxScroll <= 0f)
        {
            Log.Debug("[MenuItem] TryAdjustSubmenuScrollOffset early exit: maxScroll={MaxScroll}", maxScroll);
            return false;
        }

        var next = Math.Clamp(_submenuScrollOffset + delta, 0f, maxScroll);
        if (MathF.Abs(next - _submenuScrollOffset) < 0.01f)
        {
            Log.Debug("[MenuItem] TryAdjustSubmenuScrollOffset early exit: delta too small next={Next} _submenuScrollOffset={SubmenuScrollOffset}",
                next, _submenuScrollOffset);
            return false;
        }

        _submenuScrollOffset = next;
        InvalidateArrange();
        Log.Information("[MenuItem] TryAdjustSubmenuScrollOffset adjusted scroll to {SubmenuScrollOffset}", _submenuScrollOffset);
        return true;
    }

    private float GetScrollLineHeight()
    {
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is MenuItem child && child.DesiredSize.Y > 0f)
            {
                Log.Debug("[MenuItem] GetScrollLineHeight found child at index {Index} with height={Height}", i, child.DesiredSize.Y);
                return child.DesiredSize.Y;
            }
        }

        var result = MathF.Max(20f, GetLineHeight() + Padding.Vertical);
        Log.Debug("[MenuItem] GetScrollLineHeight using default line height={Result}", result);
        return result;
    }

    private void DrawSubmenuScrollHints(SpriteBatch spriteBatch)
    {
        var hintColor = Foreground * Opacity;
        if (_submenuScrollOffset > 0.01f)
        {
            var topHint = new LayoutRect(_submenuBounds.X + 2f, _submenuBounds.Y + 1f, _submenuBounds.Width - 4f, 2f);
            UiDrawing.DrawFilledRect(spriteBatch, topHint, hintColor, 0.6f);
            Log.Debug("[MenuItem] DrawSubmenuScrollHints drew top hint at {TopHint}", topHint);
        }

        var maxScroll = MathF.Max(0f, _submenuContentHeight - _submenuVisibleHeight);
        if (_submenuScrollOffset < maxScroll - 0.01f)
        {
            var bottomHint = new LayoutRect(_submenuBounds.X + 2f, _submenuBounds.Y + _submenuBounds.Height - 3f, _submenuBounds.Width - 4f, 2f);
            UiDrawing.DrawFilledRect(spriteBatch, bottomHint, hintColor, 0.6f);
            Log.Debug("[MenuItem] DrawSubmenuScrollHints drew bottom hint at {BottomHint}", bottomHint);
        }
    }

    private static LayoutRect UnionRects(LayoutRect a, LayoutRect b)
    {
        var minX = MathF.Min(a.X, b.X);
        var minY = MathF.Min(a.Y, b.Y);
        var maxX = MathF.Max(a.X + a.Width, b.X + b.Width);
        var maxY = MathF.Max(a.Y + a.Height, b.Y + b.Height);
        var result = new LayoutRect(minX, minY, MathF.Max(0f, maxX - minX), MathF.Max(0f, maxY - minY));
        Log.Debug("[MenuItem] UnionRects a={A} b={B} result={Result}", a, b, result);
        return result;
    }

    private List<LayoutRect> GatherOpenAncestorSubmenuBounds()
    {
        var bounds = new List<LayoutRect>();
        var count = 0;
        for (var current = GetParentMenuItem(); current != null; current = current.GetParentMenuItem())
        {
            if (current.TryGetOpenSubmenuBounds(out var currentBounds))
            {
                bounds.Add(currentBounds);
                count++;
            }
        }

        if (OwnerContextMenu != null)
        {
            bounds.Add(OwnerContextMenu.LayoutSlot);
            count++;
        }

        Log.Debug("[MenuItem] GatherOpenAncestorSubmenuBounds found {Count} ancestor bounds", count);
        return bounds;
    }

    private static bool HasPanelOverlap(LayoutRect candidate, List<LayoutRect> obstacles)
    {
        for (var i = 0; i < obstacles.Count; i++)
        {
            if (ComputeOverlapArea(candidate, obstacles[i]) > 0.5f)
            {
                Log.Debug("[MenuItem] HasPanelOverlap candidate={Candidate} overlaps obstacle[{Index}]={Obstacle}", candidate, i, obstacles[i]);
                return true;
            }
        }

        return false;
    }

    private static float ComputeHorizontalOverflow(float candidateX, float width, LayoutRect workArea)
    {
        var leftOverflow = MathF.Max(0f, workArea.X - candidateX);
        var rightOverflow = MathF.Max(0f, (candidateX + width) - (workArea.X + workArea.Width));
        var result = leftOverflow + rightOverflow;
        Log.Debug("[MenuItem] ComputeHorizontalOverflow candidateX={CandidateX} width={Width} workArea={WorkArea} result={Result}",
            candidateX, width, workArea, result);
        return result;
    }

    private static float ComputeOverlapArea(LayoutRect a, LayoutRect b)
    {
        var overlapX = MathF.Max(0f, MathF.Min(a.X + a.Width, b.X + b.Width) - MathF.Max(a.X, b.X));
        var overlapY = MathF.Max(0f, MathF.Min(a.Y + a.Height, b.Y + b.Height) - MathF.Max(a.Y, b.Y));
        var result = overlapX * overlapY;
        Log.Debug("[MenuItem] ComputeOverlapArea a={A} b={B} result={Result}", a, b, result);
        return result;
    }

    private string GetEffectiveInputGestureText()
    {
        if (!string.IsNullOrWhiteSpace(InputGestureText))
        {
            Log.Debug("[MenuItem] GetEffectiveInputGestureText returning InputGestureText=\"{InputGestureText}\"", InputGestureText);
            return InputGestureText;
        }

        if (Command == null)
        {
            Log.Debug("[MenuItem] GetEffectiveInputGestureText early exit: no Command");
            return string.Empty;
        }

        var routeStart = ResolveCommandTarget();
        var result = InputGestureService.TryGetFirstGestureTextForCommand(Command, routeStart, out var gestureText)
            ? gestureText
            : string.Empty;
        Log.Debug("[MenuItem] GetEffectiveInputGestureText resolved gestureText=\"{GestureText}\"", result);
        return result;
    }

    internal MenuItem? GetFirstChildMenuItem()
    {
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is MenuItem child)
            {
                Log.Debug("[MenuItem] GetFirstChildMenuItem returning child at index {Index}", i);
                return child;
            }
        }

        Log.Debug("[MenuItem] GetFirstChildMenuItem returning null");
        return null;
    }

    internal MenuItem? GetLastChildMenuItem()
    {
        for (var i = ItemContainers.Count - 1; i >= 0; i--)
        {
            if (ItemContainers[i] is MenuItem child)
            {
                Log.Debug("[MenuItem] GetLastChildMenuItem returning child at index {Index}", i);
                return child;
            }
        }

        Log.Debug("[MenuItem] GetLastChildMenuItem returning null");
        return null;
    }

    internal MenuItem? GetHighlightedChild()
    {
        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is MenuItem child &&
                child.IsHighlighted)
            {
                Log.Debug("[MenuItem] GetHighlightedChild returning highlighted child at index {Index}", i);
                return child;
            }
        }

        Log.Debug("[MenuItem] GetHighlightedChild returning null");
        return null;
    }

    internal IReadOnlyList<UIElement> GetChildItemContainersForTraversal()
    {
        Log.Debug("[MenuItem] GetChildItemContainersForTraversal returning {Count} containers", ItemContainers.Count);
        return ItemContainers;
    }

    internal bool HitTestRowFast(Vector2 point)
    {
        var slot = LayoutSlot;
        if (slot.Width <= 0f || slot.Height <= 0f)
        {
            Log.Debug("[MenuItem] HitTestRowFast early exit: invalid slot={Slot}", slot);
            return false;
        }

        var result = point.X >= slot.X &&
               point.X <= slot.X + slot.Width &&
               point.Y >= slot.Y &&
               point.Y <= slot.Y + slot.Height;
        Log.Debug("[MenuItem] HitTestRowFast point={Point} slot={Slot} result={Result}", point, slot, result);
        return result;
    }

    internal bool HitTestOpenSubmenuBoundsFast(Vector2 point)
    {
        if (!IsSubmenuOpen || !HasChildItems)
        {
            Log.Debug("[MenuItem] HitTestOpenSubmenuBoundsFast early exit: submenu not open or no children");
            return false;
        }

        // If bounds are not initialized yet in this frame, do not block recursive probing.
        if (_submenuBounds.Width <= 0f || _submenuBounds.Height <= 0f)
        {
            Log.Debug("[MenuItem] HitTestOpenSubmenuBoundsFast using uninitialized bounds fallback, returning true");
            return true;
        }

        var result = point.X >= _submenuBounds.X &&
               point.X <= _submenuBounds.X + _submenuBounds.Width &&
               point.Y >= _submenuBounds.Y &&
               point.Y <= _submenuBounds.Y + _submenuBounds.Height;
        Log.Debug("[MenuItem] HitTestOpenSubmenuBoundsFast point={Point} result={Result}", point, result);
        return result;
    }

    internal bool HitTestOpenSubmenuBoundsFast(Vector2 point, out bool usedUninitializedBoundsFallback)
    {
        usedUninitializedBoundsFallback = false;
        if (!IsSubmenuOpen || !HasChildItems)
        {
            Log.Debug("[MenuItem] HitTestOpenSubmenuBoundsFast(2) early exit: submenu not open or no children");
            return false;
        }

        if (_submenuBounds.Width <= 0f || _submenuBounds.Height <= 0f)
        {
            usedUninitializedBoundsFallback = true;
            Log.Debug("[MenuItem] HitTestOpenSubmenuBoundsFast(2) using uninitialized bounds fallback");
            return true;
        }

        var result = point.X >= _submenuBounds.X &&
               point.X <= _submenuBounds.X + _submenuBounds.Width &&
               point.Y >= _submenuBounds.Y &&
               point.Y <= _submenuBounds.Y + _submenuBounds.Height;
        Log.Debug("[MenuItem] HitTestOpenSubmenuBoundsFast(2) point={Point} result={Result}", point, result);
        return result;
    }

    internal bool TryGetOpenSubmenuBounds(out LayoutRect bounds)
    {
        if (!IsSubmenuOpen || !HasChildItems || _submenuBounds.Width <= 0f || _submenuBounds.Height <= 0f)
        {
            bounds = default;
            Log.Debug("[MenuItem] TryGetOpenSubmenuBounds early exit: conditions not met, returning false");
            return false;
        }

        bounds = _submenuBounds;
        Log.Debug("[MenuItem] TryGetOpenSubmenuBounds returning bounds={Bounds}", bounds);
        return true;
    }

    internal bool TryHandleWheelForOpenSubmenus(Vector2 pointerPosition, int wheelDelta)
    {
        if (!IsSubmenuOpen)
        {
            Log.Debug("[MenuItem] TryHandleWheelForOpenSubmenus early exit: submenu not open");
            return false;
        }

        for (var i = 0; i < ItemContainers.Count; i++)
        {
            if (ItemContainers[i] is MenuItem child &&
                child.TryHandleWheelForOpenSubmenus(pointerPosition, wheelDelta))
            {
                Log.Debug("[MenuItem] TryHandleWheelForOpenSubmenus child at index {Index} handled wheel", i);
                return true;
            }
        }

        if (!IsPointInsideOpenSubmenu(pointerPosition) || !HasScrollableSubmenu)
        {
            Log.Debug("[MenuItem] TryHandleWheelForOpenSubmenus early exit: point not inside submenu or not scrollable");
            return false;
        }

        var notchCount = Math.Max(1, Math.Abs(wheelDelta) / 120);
        var scrollDelta = wheelDelta < 0
            ? GetScrollLineHeight() * notchCount
            : -GetScrollLineHeight() * notchCount;
        Log.Debug("[MenuItem] TryHandleWheelForOpenSubmenus wheelDelta={WheelDelta} notchCount={NotchCount} scrollDelta={ScrollDelta}",
            wheelDelta, notchCount, scrollDelta);
        return TryAdjustSubmenuScrollOffset(scrollDelta);
    }

    internal bool HandlePointerDownFromInput()
    {
        Log.Debug("[MenuItem] HandlePointerDownFromInput OwnerContextMenu={HasContextMenu} OwnerMenu={HasMenu}",
            OwnerContextMenu != null, OwnerMenu != null);
        if (OwnerContextMenu != null)
        {
            var result = OwnerContextMenu.HandlePointerDownFromInput(this);
            Log.Debug("[MenuItem] HandlePointerDownFromInput delegating to ContextMenu, result={Result}", result);
            return result;
        }

        if (OwnerMenu == null)
        {
            Log.Debug("[MenuItem] HandlePointerDownFromInput early exit: no OwnerMenu");
            return false;
        }

        if (IsTopLevelItem())
        {
            Log.Debug("[MenuItem] HandlePointerDownFromInput top-level item");
            if (OwnerMenu.IsMenuMode && IsSubmenuOpen)
            {
                Log.Debug("[MenuItem] HandlePointerDownFromInput closing all submenus");
                OwnerMenu.CloseAllSubmenus(restoreFocus: true);
            }
            else
            {
                OwnerMenu.EnterMenuMode(this, FocusManager.GetFocusedElement());
                if (HasChildItems)
                {
                    OpenSubmenu(focusFirstItem: false);
                    Log.Information("[MenuItem] HandlePointerDownFromInput opened submenu");
                }
            }

            return true;
        }

        if (OwnerMenu.IsMenuMode)
        {
            Log.Debug("[MenuItem] HandlePointerDownFromInput in menu mode, non-top-level");
            if (GetParentMenuItem() is { } parent)
            {
                parent.OpenChildFromHover(this);
            }
            else
            {
                IsHighlighted = true;
            }

            if (HasChildItems)
            {
                OpenSubmenu(focusFirstItem: false);
            }

            return true;
        }

        return false;
    }

    internal bool HandlePointerUpFromInput()
    {
        Log.Debug("[MenuItem] HandlePointerUpFromInput OwnerContextMenu={HasContextMenu} OwnerMenu={HasMenu} OwnerMenu.IsMenuMode={IsMenuMode}",
            OwnerContextMenu != null, OwnerMenu != null, OwnerMenu?.IsMenuMode);
        if (OwnerContextMenu != null)
        {
            var result = OwnerContextMenu.HandlePointerUpFromInput(this);
            Log.Debug("[MenuItem] HandlePointerUpFromInput delegating to ContextMenu, result={Result}", result);
            return result;
        }

        if (OwnerMenu == null || !OwnerMenu.IsMenuMode)
        {
            Log.Debug("[MenuItem] HandlePointerUpFromInput early exit: no menu or not in menu mode");
            return false;
        }

        if (HasChildItems)
        {
            OpenSubmenu(focusFirstItem: false);
            Log.Information("[MenuItem] HandlePointerUpFromInput opened submenu");
            return true;
        }

        var invoked = InvokeLeaf();
        if (invoked)
        {
            OwnerMenu.NotifyLeafInvoked(this);
            Log.Information("[MenuItem] HandlePointerUpFromInput leaf invoked and notified");
        }

        return invoked;
    }

    internal void HandlePointerMoveFromInput()
    {
        Log.Debug("[MenuItem] HandlePointerMoveFromInput OwnerContextMenu={HasContextMenu} OwnerMenu={HasMenu} OwnerMenu.IsMenuMode={IsMenuMode}",
            OwnerContextMenu != null, OwnerMenu != null, OwnerMenu?.IsMenuMode);
        if (OwnerContextMenu != null)
        {
            OwnerContextMenu.HandlePointerMoveFromInput(this);
            return;
        }

        if (OwnerMenu == null || !OwnerMenu.IsMenuMode)
        {
            return;
        }

        if (IsTopLevelItem())
        {
            OwnerMenu.OpenFromHover(this);
            Log.Debug("[MenuItem] HandlePointerMoveFromInput top-level opened from hover");
            return;
        }

        if (GetParentMenuItem() is { } parent)
        {
            parent.OpenChildFromHover(this);
        }
    }

    private string GetDisplayHeaderText()
    {
        var header = Header;
        if (string.IsNullOrWhiteSpace(header) &&
            Command is RoutedUICommand routedUiCommand &&
            !string.IsNullOrWhiteSpace(routedUiCommand.Text))
        {
            header = routedUiCommand.Text;
            Log.Debug("[MenuItem] GetDisplayHeaderText using routedUICommand.Text=\"{Text}\"", header);
        }

        var result = MenuAccessText.StripAccessMarkers(header);
        Log.Debug("[MenuItem] GetDisplayHeaderText header=\"{Header}\" result=\"{Result}\"", header, result);
        return result;
    }
}
