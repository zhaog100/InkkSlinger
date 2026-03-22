using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Popup : ContentControl
{
    private static readonly List<Popup> OpenPopups = [];
    private static readonly Serilog.ILogger Log = Logger.GetFor<Popup>();

    public static readonly DependencyProperty PlacementModeProperty =
        DependencyProperty.Register(
            nameof(PlacementMode),
            typeof(PopupPlacementMode),
            typeof(Popup),
            new FrameworkPropertyMetadata(PopupPlacementMode.Absolute, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty PlacementTargetProperty =
        DependencyProperty.Register(
            nameof(PlacementTarget),
            typeof(UIElement),
            typeof(Popup),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HorizontalOffsetProperty =
        DependencyProperty.Register(
            nameof(HorizontalOffset),
            typeof(float),
            typeof(Popup),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty VerticalOffsetProperty =
        DependencyProperty.Register(
            nameof(VerticalOffset),
            typeof(float),
            typeof(Popup),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty TitleProperty =
        DependencyProperty.Register(
            nameof(Title),
            typeof(string),
            typeof(Popup),
            new FrameworkPropertyMetadata("Popup", FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LeftProperty =
        DependencyProperty.Register(
            nameof(Left),
            typeof(float),
            typeof(Popup),
            new FrameworkPropertyMetadata(100f, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty TopProperty =
        DependencyProperty.Register(
            nameof(Top),
            typeof(float),
            typeof(Popup),
            new FrameworkPropertyMetadata(100f, FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty TitleBarHeightProperty =
        DependencyProperty.Register(
            nameof(TitleBarHeight),
            typeof(float),
            typeof(Popup),
            new FrameworkPropertyMetadata(34f, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender),
            static value => value is float v && v >= 0f);

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(Popup),
            new FrameworkPropertyMetadata(new Color(18, 23, 32), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TitleBarBackgroundProperty =
        DependencyProperty.Register(
            nameof(TitleBarBackground),
            typeof(Color),
            typeof(Popup),
            new FrameworkPropertyMetadata(new Color(39, 54, 73), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(Popup),
            new FrameworkPropertyMetadata(new Color(107, 182, 232), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(Popup),
            new FrameworkPropertyMetadata(2f, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender),
            static value => value is float v && v >= 0f);

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(Popup),
            new FrameworkPropertyMetadata(new Thickness(8f), FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty TitleForegroundProperty =
        DependencyProperty.Register(
            nameof(TitleForeground),
            typeof(Color),
            typeof(Popup),
            new FrameworkPropertyMetadata(new Color(236, 244, 255), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CloseButtonBackgroundProperty =
        DependencyProperty.Register(
            nameof(CloseButtonBackground),
            typeof(Color),
            typeof(Popup),
            new FrameworkPropertyMetadata(new Color(165, 70, 70), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CloseButtonForegroundProperty =
        DependencyProperty.Register(
            nameof(CloseButtonForeground),
            typeof(Color),
            typeof(Popup),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty CanDragMoveProperty =
        DependencyProperty.Register(
            nameof(CanDragMove),
            typeof(bool),
            typeof(Popup),
            new FrameworkPropertyMetadata(true));

    public static readonly DependencyProperty CanCloseProperty =
        DependencyProperty.Register(
            nameof(CanClose),
            typeof(bool),
            typeof(Popup),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty DismissOnOutsideClickProperty =
        DependencyProperty.Register(
            nameof(DismissOnOutsideClick),
            typeof(bool),
            typeof(Popup),
            new FrameworkPropertyMetadata(false));

    public event EventHandler? Opened;
    public event EventHandler? Closed;

    private Panel? _host;
    private UIElement? _focusBeforeOpen;
    private UIElement? _pendingFocusRestore;
    private bool _isOpen;
    private bool _isCloseHovered;
    private bool _isClosePressed;
    private bool _isDragging;
    private Vector2 _dragPointerOffset;
    private bool _updatingPlacement;
    private bool _coercingPlacement;

    public string Title
    {
        get => GetValue<string>(TitleProperty) ?? string.Empty;
        set => SetValue(TitleProperty, value);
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

    public float TitleBarHeight
    {
        get => GetValue<float>(TitleBarHeightProperty);
        set => SetValue(TitleBarHeightProperty, value);
    }

    public new Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public Color TitleBarBackground
    {
        get => GetValue<Color>(TitleBarBackgroundProperty);
        set => SetValue(TitleBarBackgroundProperty, value);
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

    public Color TitleForeground
    {
        get => GetValue<Color>(TitleForegroundProperty);
        set => SetValue(TitleForegroundProperty, value);
    }

    public Color CloseButtonBackground
    {
        get => GetValue<Color>(CloseButtonBackgroundProperty);
        set => SetValue(CloseButtonBackgroundProperty, value);
    }

    public Color CloseButtonForeground
    {
        get => GetValue<Color>(CloseButtonForegroundProperty);
        set => SetValue(CloseButtonForegroundProperty, value);
    }

    public bool CanDragMove
    {
        get => GetValue<bool>(CanDragMoveProperty);
        set => SetValue(CanDragMoveProperty, value);
    }

    public bool CanClose
    {
        get => GetValue<bool>(CanCloseProperty);
        set => SetValue(CanCloseProperty, value);
    }

    public PopupPlacementMode PlacementMode
    {
        get => GetValue<PopupPlacementMode>(PlacementModeProperty);
        set => SetValue(PlacementModeProperty, value);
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

    public bool DismissOnOutsideClick
    {
        get => GetValue<bool>(DismissOnOutsideClickProperty);
        set => SetValue(DismissOnOutsideClickProperty, value);
    }

    public bool IsOpen => _isOpen;

    internal static Panel? ResolveOverlayHost(UIElement owner)
    {
        Log.Debug("[Popup] ResolveOverlayHost called with owner={Owner}", owner);
        ArgumentNullException.ThrowIfNull(owner);

        Panel? fallbackHost = null;
        for (var current = owner;
             current != null;
             current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is Panel panel)
            {
                Log.Debug("[Popup] Found panel candidate: {Panel}", panel);
                fallbackHost = panel;
            }
        }

        Log.Debug("[Popup] ResolveOverlayHost returning fallbackHost={FallbackHost}", fallbackHost);
        return fallbackHost;
    }

    internal static void CloseAnchoredPopupsWithin(UIElement ancestor)
    {
        Log.Debug("[Popup] CloseAnchoredPopupsWithin called with ancestor={Ancestor}", ancestor);
        ArgumentNullException.ThrowIfNull(ancestor);

        if (OpenPopups.Count == 0)
        {
            Log.Debug("[Popup] CloseAnchoredPopupsWithin early return, OpenPopups is empty");
            return;
        }

        Popup[] snapshot;
        lock (OpenPopups)
        {
            snapshot = OpenPopups.ToArray();
        }

        Log.Debug("[Popup] CloseAnchoredPopupsWithin snapshot count={Count}", snapshot.Length);

        for (var i = 0; i < snapshot.Length; i++)
        {
            var popup = snapshot[i];
            if (!popup._isOpen || popup.PlacementMode == PopupPlacementMode.Absolute)
            {
                Log.Debug("[Popup] Skipping popup id={PopupId}, _isOpen={IsOpen}, PlacementMode={PlacementMode}",
                    popup.GetHashCode(), popup._isOpen, popup.PlacementMode);
                continue;
            }

            var placementTarget = popup.PlacementTarget;
            if (placementTarget == null || !IsElementDescendantOf(placementTarget, ancestor))
            {
                Log.Debug("[Popup] Skipping popup id={PopupId}, placementTarget={PlacementTarget}", popup.GetHashCode(), placementTarget);
                continue;
            }

            Log.Information("[Popup] Closing popup id={PopupId} within ancestor", popup.GetHashCode());
            popup.Close();
        }
    }

    public Popup()
    {
        Log.Debug("[Popup] Popup constructing");
        HorizontalAlignment = HorizontalAlignment.Left;
        VerticalAlignment = VerticalAlignment.Top;
        SyncMarginFromPlacement();
        Log.Debug("[Popup] Popup constructed");
    }

    public void Open(Panel host)
    {
        Log.Debug("[Popup] Open called with host={Host}", host);
        Dispatcher.VerifyAccess();
        if (_isOpen)
        {
            Log.Debug("[Popup] Open early return, already open, calling Activate");
            Activate();
            return;
        }

        _focusBeforeOpen = FocusManager.GetFocusedElement();
        Log.Debug("[Popup] Stored focusBeforeOpen={FocusBeforeOpen}", _focusBeforeOpen);
        _host = host;
        _host.LayoutUpdated += OnHostLayoutUpdated;
        Log.Debug("[Popup] Added OnHostLayoutUpdated handler to host");
        host.AddChild(this);
        _isOpen = true;
        Log.Information("[Popup] Popup opened, adding to OpenPopups");
        lock (OpenPopups)
        {
            OpenPopups.Add(this);
        }

        Activate();
        UpdatePlacement();
        UiRoot.Current?.NotifyOverlayOpened(this);
        Opened?.Invoke(this, EventArgs.Empty);
    }

    public void Show(Panel host)
    {
        Log.Debug("[Popup] Show called with host={Host}, delegating to Open", host);
        Open(host);
    }

    public void ShowCentered(Panel host, float width, float height)
    {
        Log.Debug("[Popup] ShowCentered called with host={Host}, width={Width}, height={Height}", host, width, height);
        Width = width;
        Height = height;
        Left = MathF.Max(0f, (host.LayoutSlot.Width - width) / 2f);
        Top = MathF.Max(0f, (host.LayoutSlot.Height - height) / 2f);
        Log.Debug("[Popup] ShowCentered computed Left={Left}, Top={Top}", Left, Top);
        Open(host);
    }

    public void Close()
    {
        Log.Debug("[Popup] Close called");
        Dispatcher.VerifyAccess();
        if (!_isOpen || _host == null)
        {
            Log.Debug("[Popup] Close early return, not open or host is null, _isOpen={IsOpen}", _isOpen);
            return;
        }

        Log.Debug("[Popup] Closing popup, resetting state flags");
        _isCloseHovered = false;
        _isClosePressed = false;
        _isDragging = false;
        _host.RemoveChild(this);
        _host.LayoutUpdated -= OnHostLayoutUpdated;
        _host = null;
        _isOpen = false;
        Log.Information("[Popup] Popup closed, removing from OpenPopups");
        lock (OpenPopups)
        {
            OpenPopups.Remove(this);
        }

        _pendingFocusRestore = _focusBeforeOpen;
        _focusBeforeOpen = null;
        UiRoot.Current?.NotifyOverlayClosed(this);

        Closed?.Invoke(this, EventArgs.Empty);
    }

    public void Activate()
    {
        Log.Debug("[Popup] Activate called");
        Dispatcher.VerifyAccess();
        if (_host == null)
        {
            Log.Debug("[Popup] Activate early return, host is null");
            return;
        }

        var topZ = 0;
        foreach (var child in _host.Children)
        {
            topZ = Math.Max(topZ, Panel.GetZIndex(child));
        }

        Log.Debug("[Popup] Activate found topZ={TopZ}, setting zindex to {NewZIndex}", topZ, topZ + 1);
        Panel.SetZIndex(this, topZ + 1);
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[Popup] OnDependencyPropertyChanged property={Property}, oldValue={OldValue}, newValue={NewValue}",
            args.Property.Name, args.OldValue, args.NewValue);

        if (args.Property == ContentProperty &&
            args.NewValue != null &&
            args.NewValue is not UIElement)
        {
            Log.Error("[Popup] Popup.Content must be a UIElement, got {ContentType}", args.NewValue.GetType());
            throw new InvalidOperationException("Popup.Content must be a UIElement.");
        }

        if (!_updatingPlacement &&
            (args.Property == LeftProperty || args.Property == TopProperty) &&
            PlacementMode == PopupPlacementMode.Absolute)
        {
            Log.Debug("[Popup] Syncing margin from placement, Left={Left}, Top={Top}", Left, Top);
            SyncMarginFromPlacement();
        }

        base.OnDependencyPropertyChanged(args);

        if (_host == null)
        {
            Log.Debug("[Popup] OnDependencyPropertyChanged early return, host is null");
            return;
        }

        if (args.Property == LeftProperty ||
            args.Property == TopProperty ||
            args.Property == PlacementModeProperty ||
            args.Property == PlacementTargetProperty ||
            args.Property == HorizontalOffsetProperty ||
            args.Property == VerticalOffsetProperty ||
            args.Property == WidthProperty ||
            args.Property == HeightProperty)
        {
            Log.Debug("[Popup] Property change triggers placement update: {Property}", args.Property.Name);
            UpdatePlacement();
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Popup] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        if (HasTemplateRoot)
        {
            Log.Debug("[Popup] MeasureOverride returning desired={Desired} (has template root)", desired);
            return desired;
        }

        var border = BorderThickness;
        var padding = Padding;
        var chromeHorizontal = (border * 2f) + padding.Horizontal;
        var chromeVertical = (border * 2f) + TitleBarHeight + padding.Vertical;
        Log.Debug("[Popup] MeasureOverride chrome: horizontal={ChromeH}, vertical={ChromeV}", chromeHorizontal, chromeVertical);

        var measured = Vector2.Zero;
        if (ContentElement is FrameworkElement content)
        {
            content.Measure(new Vector2(
                MathF.Max(0f, availableSize.X - chromeHorizontal),
                MathF.Max(0f, availableSize.Y - chromeVertical)));
            measured = content.DesiredSize;
            Log.Debug("[Popup] MeasureOverride content measured={Measured}", measured);
        }

        var minTitleWidth = !string.IsNullOrWhiteSpace(Title)
            ? TextLayout.Layout(Title, UiTextRenderer.ResolveTypography(this, FontSize), FontSize, float.PositiveInfinity, TextWrapping.NoWrap).Size.X + 96f
            : 120f;

        var desiredWidth = MathF.Max(minTitleWidth, measured.X + chromeHorizontal);
        var desiredHeight = measured.Y + chromeVertical;
        var result = new Vector2(desiredWidth, desiredHeight);
        Log.Debug("[Popup] MeasureOverride returning {Result}, minTitleWidth={MinTitleWidth}", result, minTitleWidth);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[Popup] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        base.ArrangeOverride(finalSize);
        if (HasTemplateRoot)
        {
            Log.Debug("[Popup] ArrangeOverride returning finalSize={FinalSize} (has template root)", finalSize);
            return finalSize;
        }

        var border = BorderThickness;
        var padding = Padding;

        if (ContentElement is FrameworkElement content)
        {
            var contentX = LayoutSlot.X + border + padding.Left;
            var contentY = LayoutSlot.Y + border + TitleBarHeight + padding.Top;
            var contentWidth = MathF.Max(0f, finalSize.X - (border * 2f) - padding.Horizontal);
            var contentHeight = MathF.Max(0f, finalSize.Y - (border * 2f) - TitleBarHeight - padding.Vertical);
            var contentRect = new LayoutRect(contentX, contentY, contentWidth, contentHeight);
            Log.Debug("[Popup] ArrangeOverride content rect={ContentRect}", contentRect);
            content.Arrange(contentRect);
        }

        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Popup] OnRender called, HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot);
        base.OnRender(spriteBatch);
        if (HasTemplateRoot)
        {
            return;
        }

        var slot = LayoutSlot;
        var border = BorderThickness;

        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);
        UiDrawing.DrawFilledRect(
            spriteBatch,
            new LayoutRect(slot.X, slot.Y, slot.Width, TitleBarHeight),
            TitleBarBackground,
            Opacity);

        if (border > 0f)
        {
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y, slot.Width, border), BorderBrush, Opacity);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X, slot.Y + slot.Height - border, slot.Width, border),
                BorderBrush,
                Opacity);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y, border, slot.Height), BorderBrush, Opacity);
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X + slot.Width - border, slot.Y, border, slot.Height),
                BorderBrush,
                Opacity);
        }

        if (CanClose && TitleBarHeight > 0f)
        {
            var closeRect = GetCloseButtonRect();
            var closeColor = _isClosePressed
                ? Blend(CloseButtonBackground, Color.Black, 0.18f)
                : _isCloseHovered
                ? Blend(CloseButtonBackground, Color.White, 0.2f)
                : CloseButtonBackground;
            Log.Debug("[Popup] OnRender closeButton: isClosePressed={IsClosePressed}, isCloseHovered={IsCloseHovered}",
                _isClosePressed, _isCloseHovered);
            UiDrawing.DrawFilledRect(spriteBatch, closeRect, closeColor, Opacity);

            var text = "X";
            var closeLayout = TextLayout.Layout(text, UiTextRenderer.ResolveTypography(this, FontSize), FontSize, float.PositiveInfinity, TextWrapping.NoWrap);
            var textX = closeRect.X + ((closeRect.Width - closeLayout.Size.X) / 2f);
            var textY = closeRect.Y + ((closeRect.Height - closeLayout.Size.Y) / 2f);
            UiTextRenderer.DrawString(spriteBatch, this, text, new Vector2(textX, textY), CloseButtonForeground * Opacity, FontSize);
        }

        if (!string.IsNullOrWhiteSpace(Title))
        {
            var titleLayout = TextLayout.Layout(Title, UiTextRenderer.ResolveTypography(this, FontSize), FontSize, MathF.Max(0f, slot.Width - 72f), TextWrapping.WrapWithOverflow);
            var textPosition = new Vector2(slot.X + 10f, slot.Y + MathF.Max(4f, (TitleBarHeight - titleLayout.Size.Y) / 2f));
            Log.Debug("[Popup] OnRender title={Title}, lineCount={LineCount}", Title, titleLayout.Lines.Count);
            for (var i = 0; i < titleLayout.Lines.Count; i++)
            {
                var line = titleLayout.Lines[i];
                if (line.Length == 0)
                {
                    continue;
                }

                var linePosition = new Vector2(textPosition.X, textPosition.Y + (i * UiTextRenderer.GetLineHeight(this, FontSize)));
                UiTextRenderer.DrawString(spriteBatch, this, line, linePosition, TitleForeground * Opacity, FontSize);
            }
        }
    }






    private bool IsInTitleBar(Vector2 point)
    {
        Log.Debug("[Popup] IsInTitleBar called with point={Point}", point);
        if (!Contains(LayoutSlot, point.X, point.Y))
        {
            Log.Debug("[Popup] IsInTitleBar returning false, point not in LayoutSlot");
            return false;
        }

        if (TitleBarHeight <= 0f || point.Y > LayoutSlot.Y + TitleBarHeight)
        {
            Log.Debug("[Popup] IsInTitleBar returning false, TitleBarHeight={TitleBarHeight}, point.Y={PointY}",
                TitleBarHeight, point.Y);
            return false;
        }

        if (CanClose && TitleBarHeight > 0f && Contains(GetCloseButtonRect(), point.X, point.Y))
        {
            Log.Debug("[Popup] IsInTitleBar returning false, point in close button");
            return false;
        }

        Log.Debug("[Popup] IsInTitleBar returning true");
        return true;
    }

    private LayoutRect GetCloseButtonRect()
    {
        Log.Debug("[Popup] GetCloseButtonRect called, TitleBarHeight={TitleBarHeight}", TitleBarHeight);
        if (TitleBarHeight <= 0f)
        {
            var result = new LayoutRect(LayoutSlot.X, LayoutSlot.Y, 0f, 0f);
            Log.Debug("[Popup] GetCloseButtonRect returning zero rect (TitleBarHeight <= 0)");
            return result;
        }

        var size = MathF.Max(16f, TitleBarHeight - 8f);
        var result2 = new LayoutRect(
            LayoutSlot.X + LayoutSlot.Width - size - 6f,
            LayoutSlot.Y + ((TitleBarHeight - size) / 2f),
            size,
            size);
        Log.Debug("[Popup] GetCloseButtonRect returning {Rect}, size={Size}", result2, size);
        return result2;
    }

    private static bool Contains(LayoutRect rect, float x, float y)
    {
        var result = x >= rect.X && x <= rect.X + rect.Width && y >= rect.Y && y <= rect.Y + rect.Height;
        Log.Debug("[Popup] Contains rect={Rect}, x={X}, y={Y} = {Result}", rect, x, y, result);
        return result;
    }

    private static Color Blend(Color from, Color to, float amount)
    {
        var clamped = MathHelper.Clamp(amount, 0f, 1f);
        var result = new Color(
            (byte)(from.R + ((to.R - from.R) * clamped)),
            (byte)(from.G + ((to.G - from.G) * clamped)),
            (byte)(from.B + ((to.B - from.B) * clamped)),
            (byte)(from.A + ((to.A - from.A) * clamped)));
        Log.Debug("[Popup] Blend from={From}, to={To}, amount={Amount} = {Result}", from, to, amount, result);
        return result;
    }

    private void SyncMarginFromPlacement()
    {
        Log.Debug("[Popup] SyncMarginFromPlacement called, host is Canvas={IsCanvas}", _host is Canvas);
        if (_host is Canvas)
        {
            var current = Margin;
            if (current.Left == 0f && current.Top == 0f && current.Right == 0f && current.Bottom == 0f)
            {
                Log.Debug("[Popup] SyncMarginFromPlacement early return, Canvas margin already zero");
                return;
            }

            _updatingPlacement = true;
            try
            {
                Margin = new Thickness(0f);
                Log.Debug("[Popup] SyncMarginFromPlacement set Canvas margin to zero");
            }
            finally
            {
                _updatingPlacement = false;
            }

            return;
        }

        _updatingPlacement = true;
        try
        {
            var margin = Margin;
            Margin = new Thickness(Left, Top, margin.Right, margin.Bottom);
            Log.Debug("[Popup] SyncMarginFromPlacement set Margin to Left={Left}, Top={Top}, Right={Right}, Bottom={Bottom}",
                Left, Top, margin.Right, margin.Bottom);
        }
        finally
        {
            _updatingPlacement = false;
        }
    }

    private bool IsSelfOrDescendant(UIElement element)
    {
        Log.Debug("[Popup] IsSelfOrDescendant called with element={Element}", element);
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (ReferenceEquals(current, this))
            {
                Log.Debug("[Popup] IsSelfOrDescendant returning true, found self in ancestry");
                return true;
            }
        }

        Log.Debug("[Popup] IsSelfOrDescendant returning false");
        return false;
    }

    private void OnHostLayoutUpdated(object? sender, EventArgs e)
    {
        Log.Debug("[Popup] OnHostLayoutUpdated called from sender={Sender}", sender);
        UpdatePlacement();
    }

    internal bool HandlePointerDownFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[Popup] HandlePointerDownFromInput called with pointerPosition={PointerPosition}, _isOpen={IsOpen}",
            pointerPosition, _isOpen);
        if (!_isOpen || !HitTest(pointerPosition))
        {
            Log.Debug("[Popup] HandlePointerDownFromInput returning false (not open or hit test failed)");
            return false;
        }

        if (CanClose && TitleBarHeight > 0f)
        {
            var onClose = Contains(GetCloseButtonRect(), pointerPosition.X, pointerPosition.Y);
            _isCloseHovered = onClose;
            _isClosePressed = onClose;
            Log.Debug("[Popup] HandlePointerDownFromInput close button state: onClose={OnClose}", onClose);
            if (onClose)
            {
                InvalidateVisual();
                return true;
            }
        }

        if (CanDragMove && IsInTitleBar(pointerPosition))
        {
            Log.Debug("[Popup] HandlePointerDownFromInput drag move triggered, PlacementMode={PlacementMode}", PlacementMode);
            if (PlacementMode != PopupPlacementMode.Absolute)
            {
                // Dragging should behave like moving a window surface, so detach from
                // anchored placement and continue in absolute coordinates.
                var hostX = _host?.LayoutSlot.X ?? 0f;
                var hostY = _host?.LayoutSlot.Y ?? 0f;
                Left = LayoutSlot.X - hostX;
                Top = LayoutSlot.Y - hostY;
                PlacementMode = PopupPlacementMode.Absolute;
                PlacementTarget = null;
                HorizontalOffset = 0f;
                VerticalOffset = 0f;
                Log.Information("[Popup] HandlePointerDownFromInput detached from anchored placement to Absolute");
            }

            _isDragging = true;
            var hostXNow = _host?.LayoutSlot.X ?? 0f;
            var hostYNow = _host?.LayoutSlot.Y ?? 0f;
            _dragPointerOffset = new Vector2(
                pointerPosition.X - (hostXNow + Left),
                pointerPosition.Y - (hostYNow + Top));
            return true;
        }

        Log.Debug("[Popup] HandlePointerDownFromInput returning false");
        return false;
    }

    internal void HandlePointerMoveFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[Popup] HandlePointerMoveFromInput called with pointerPosition={PointerPosition}, _isOpen={IsOpen}",
            pointerPosition, _isOpen);
        if (!_isOpen)
        {
            Log.Debug("[Popup] HandlePointerMoveFromInput early return, not open");
            return;
        }

        if (_isDragging && _host != null)
        {
            Left = pointerPosition.X - _host.LayoutSlot.X - _dragPointerOffset.X;
            Top = pointerPosition.Y - _host.LayoutSlot.Y - _dragPointerOffset.Y;
            Log.Debug("[Popup] HandlePointerMoveFromInput dragging: Left={Left}, Top={Top}", Left, Top);
        }

        if (CanClose && TitleBarHeight > 0f)
        {
            var isHovered = Contains(GetCloseButtonRect(), pointerPosition.X, pointerPosition.Y);
            if (_isCloseHovered != isHovered)
            {
                Log.Debug("[Popup] HandlePointerMoveFromInput close hover changed: {IsHovered}", isHovered);
                _isCloseHovered = isHovered;
                InvalidateVisual();
            }
        }
    }

    internal void HandlePointerUpFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[Popup] HandlePointerUpFromInput called with pointerPosition={PointerPosition}, _isOpen={IsOpen}",
            pointerPosition, _isOpen);
        if (!_isOpen)
        {
            Log.Debug("[Popup] HandlePointerUpFromInput early return, not open");
            return;
        }

        var shouldClose = _isClosePressed &&
                         CanClose &&
                         TitleBarHeight > 0f &&
                         Contains(GetCloseButtonRect(), pointerPosition.X, pointerPosition.Y);
        Log.Debug("[Popup] HandlePointerUpFromInput shouldClose={ShouldClose}", shouldClose);
        _isClosePressed = false;
        _isDragging = false;
        _isCloseHovered = CanClose && TitleBarHeight > 0f && Contains(GetCloseButtonRect(), pointerPosition.X, pointerPosition.Y);
        InvalidateVisual();

        if (shouldClose)
        {
            Log.Information("[Popup] HandlePointerUpFromInput closing popup");
            Close();
        }
    }

    internal bool TryConsumePendingFocusRestore(out UIElement? element)
    {
        Log.Debug("[Popup] TryConsumePendingFocusRestore called");
        element = _pendingFocusRestore;
        _pendingFocusRestore = null;
        var result = element != null;
        Log.Debug("[Popup] TryConsumePendingFocusRestore returning {Result}, element={Element}", result, element);
        return result;
    }



    private void UpdatePlacement()
    {
        Log.Debug("[Popup] UpdatePlacement called, _host={Host}, _coercingPlacement={Coercing}", _host != null, _coercingPlacement);
        if (_host == null || _coercingPlacement)
        {
            Log.Debug("[Popup] UpdatePlacement early return");
            return;
        }

        var hostWidth = MathF.Max(0f, _host.LayoutSlot.Width);
        var hostHeight = MathF.Max(0f, _host.LayoutSlot.Height);
        if (hostWidth <= 0f || hostHeight <= 0f)
        {
            Log.Debug("[Popup] UpdatePlacement early return, host dimensions invalid: {Width}x{Height}", hostWidth, hostHeight);
            return;
        }

        var currentWidth = ResolveCurrentDimension(Width, ActualWidth, DesiredSize.X);
        var currentHeight = ResolveCurrentDimension(Height, ActualHeight, DesiredSize.Y);

        var computedLeft = Left;
        var computedTop = Top;
        var hasPlacementTargetBounds = TryGetPlacementTargetBoundsRelativeToHost(out var targetBounds);
        Log.Debug("[Popup] UpdatePlacement PlacementMode={PlacementMode}, hasPlacementTargetBounds={HasBounds}",
            PlacementMode, hasPlacementTargetBounds);
        switch (PlacementMode)
        {
            case PopupPlacementMode.Center:
                computedLeft = ((hostWidth - currentWidth) / 2f) + HorizontalOffset;
                computedTop = ((hostHeight - currentHeight) / 2f) + VerticalOffset;
                break;
            case PopupPlacementMode.Top:
                if (hasPlacementTargetBounds)
                {
                    computedLeft = targetBounds.X + HorizontalOffset;
                    computedTop = targetBounds.Y - currentHeight + VerticalOffset;
                }
                else
                {
                    // Without a placement target, keep explicit coordinates stable.
                    computedLeft = Left + HorizontalOffset;
                    computedTop = Top + VerticalOffset;
                }

                break;
            case PopupPlacementMode.Bottom:
                if (hasPlacementTargetBounds)
                {
                    computedLeft = targetBounds.X + HorizontalOffset;
                    computedTop = targetBounds.Y + targetBounds.Height + VerticalOffset;
                }
                else
                {
                    computedLeft = Left + HorizontalOffset;
                    computedTop = Top + VerticalOffset;
                }

                break;
            case PopupPlacementMode.Left:
                if (hasPlacementTargetBounds)
                {
                    computedLeft = targetBounds.X - currentWidth + HorizontalOffset;
                    computedTop = targetBounds.Y + VerticalOffset;
                }
                else
                {
                    // Without a placement target, keep explicit coordinates stable.
                    computedLeft = Left + HorizontalOffset;
                    computedTop = Top + VerticalOffset;
                }

                break;
            case PopupPlacementMode.Right:
                if (hasPlacementTargetBounds)
                {
                    computedLeft = targetBounds.X + targetBounds.Width + HorizontalOffset;
                    computedTop = targetBounds.Y + VerticalOffset;
                }
                else
                {
                    computedLeft = Left + HorizontalOffset;
                    computedTop = Top + VerticalOffset;
                }

                break;
            case PopupPlacementMode.Absolute:
            default:
                computedLeft = Left + HorizontalOffset;
                computedTop = Top + VerticalOffset;
                break;
        }

        Log.Debug("[Popup] UpdatePlacement computed: {ComputedLeft}x{ComputedTop}", computedLeft, computedTop);

        var maxLeft = MathF.Max(0f, hostWidth - currentWidth);
        var maxTop = MathF.Max(0f, hostHeight - currentHeight);

        var clampedLeft = Math.Clamp(computedLeft, 0f, maxLeft);
        var clampedTop = Math.Clamp(computedTop, 0f, maxTop);
        Log.Debug("[Popup] UpdatePlacement clamped: {ClampedLeft}x{ClampedTop}", clampedLeft, clampedTop);

        var requiresCanvasPositionSync = _host is Canvas;
        if (!requiresCanvasPositionSync &&
            MathF.Abs(clampedLeft - Left) < 0.001f &&
            MathF.Abs(clampedTop - Top) < 0.001f)
        {
            Log.Debug("[Popup] UpdatePlacement early return, no significant position change");
            return;
        }

        _coercingPlacement = true;
        try
        {
            if (MathF.Abs(clampedLeft - Left) >= 0.001f)
            {
                Left = clampedLeft;
            }

            if (MathF.Abs(clampedTop - Top) >= 0.001f)
            {
                Top = clampedTop;
            }

            // Canvas arranges children via attached Canvas.Left/Top, not Margin.
            if (_host is Canvas)
            {
                SyncMarginFromPlacement();
                Canvas.SetLeft(this, clampedLeft);
                Canvas.SetTop(this, clampedTop);
                Log.Debug("[Popup] UpdatePlacement Canvas position synced: Left={Left}, Top={Top}", clampedLeft, clampedTop);
            }
            else
            {
                // Non-canvas hosts position via Margin in the base panel layout.
                SyncMarginFromPlacement();
            }
        }
        finally
        {
            _coercingPlacement = false;
        }
    }

    private bool TryGetPlacementTargetBoundsRelativeToHost(out LayoutRect bounds)
    {
        Log.Debug("[Popup] TryGetPlacementTargetBoundsRelativeToHost called, _host={Host}, PlacementTarget={PlacementTarget}",
            _host != null, PlacementTarget != null);
        bounds = default;
        if (_host == null || PlacementTarget == null)
        {
            Log.Debug("[Popup] TryGetPlacementTargetBoundsRelativeToHost returning false");
            return false;
        }

        var hostOrigin = ResolveRenderedOrigin(_host);
        var targetBounds = ResolveRenderedBounds(PlacementTarget);
        bounds = new LayoutRect(
            targetBounds.X - hostOrigin.X,
            targetBounds.Y - hostOrigin.Y,
            targetBounds.Width,
            targetBounds.Height);
        Log.Debug("[Popup] TryGetPlacementTargetBoundsRelativeToHost returning bounds={Bounds}", bounds);
        return true;
    }

    private static LayoutRect ResolveRenderedBounds(UIElement element)
    {
        Log.Debug("[Popup] ResolveRenderedBounds called with element={Element}", element);
        var bounds = element.LayoutSlot;
        if (!TryGetTransformFromThisToRoot(element, out var transform))
        {
            Log.Debug("[Popup] ResolveRenderedBounds returning LayoutSlot={Bounds} (no transform)", bounds);
            return bounds;
        }

        var result = TransformRect(bounds, transform);
        Log.Debug("[Popup] ResolveRenderedBounds returning transformed bounds={Result}", result);
        return result;
    }

    private static Vector2 ResolveRenderedOrigin(UIElement element)
    {
        Log.Debug("[Popup] ResolveRenderedOrigin called with element={Element}", element);
        var origin = new Vector2(element.LayoutSlot.X, element.LayoutSlot.Y);
        if (!TryGetTransformFromThisToRoot(element, out var transform))
        {
            Log.Debug("[Popup] ResolveRenderedOrigin returning origin={Origin} (no transform)", origin);
            return origin;
        }

        var result = Vector2.Transform(origin, transform);
        Log.Debug("[Popup] ResolveRenderedOrigin returning transformed origin={Result}", result);
        return result;
    }

    private static bool TryGetTransformFromThisToRoot(UIElement? element, out Matrix transform)
    {
        Log.Debug("[Popup] TryGetTransformFromThisToRoot called with element={Element}", element);
        transform = Matrix.Identity;
        var hasTransform = false;
        for (var current = element; current != null; current = current.VisualParent)
        {
            if (!current.TryGetLocalRenderTransformSnapshot(out var localTransform))
            {
                continue;
            }

            transform *= localTransform;
            hasTransform = true;
        }

        Log.Debug("[Popup] TryGetTransformFromThisToRoot returning hasTransform={HasTransform}", hasTransform);
        return hasTransform;
    }

    private static LayoutRect TransformRect(LayoutRect rect, Matrix transform)
    {
        Log.Debug("[Popup] TransformRect called with rect={Rect}", rect);
        var topLeft = Vector2.Transform(new Vector2(rect.X, rect.Y), transform);
        var topRight = Vector2.Transform(new Vector2(rect.X + rect.Width, rect.Y), transform);
        var bottomLeft = Vector2.Transform(new Vector2(rect.X, rect.Y + rect.Height), transform);
        var bottomRight = Vector2.Transform(new Vector2(rect.X + rect.Width, rect.Y + rect.Height), transform);

        var minX = MathF.Min(MathF.Min(topLeft.X, topRight.X), MathF.Min(bottomLeft.X, bottomRight.X));
        var maxX = MathF.Max(MathF.Max(topLeft.X, topRight.X), MathF.Max(bottomLeft.X, bottomRight.X));
        var minY = MathF.Min(MathF.Min(topLeft.Y, topRight.Y), MathF.Min(bottomLeft.Y, bottomRight.Y));
        var maxY = MathF.Max(MathF.Max(topLeft.Y, topRight.Y), MathF.Max(bottomLeft.Y, bottomRight.Y));
        var result = new LayoutRect(minX, minY, maxX - minX, maxY - minY);
        Log.Debug("[Popup] TransformRect returning {Result}", result);
        return result;
    }

    private static float ResolveCurrentDimension(float explicitDimension, float actualDimension, float desiredDimension)
    {
        Log.Debug("[Popup] ResolveCurrentDimension called with explicit={Explicit}, actual={Actual}, desired={Desired}",
            explicitDimension, actualDimension, desiredDimension);
        if (!float.IsNaN(explicitDimension) && explicitDimension > 0f)
        {
            Log.Debug("[Popup] ResolveCurrentDimension returning explicitDimension={Result}", explicitDimension);
            return explicitDimension;
        }

        if (actualDimension > 0f)
        {
            Log.Debug("[Popup] ResolveCurrentDimension returning actualDimension={Result}", actualDimension);
            return actualDimension;
        }

        var result = MathF.Max(0f, desiredDimension);
        Log.Debug("[Popup] ResolveCurrentDimension returning desiredDimension={Result}", result);
        return result;
    }

    private static bool IsElementDescendantOf(UIElement element, UIElement ancestor)
    {
        Log.Debug("[Popup] IsElementDescendantOf called with element={Element}, ancestor={Ancestor}", element, ancestor);
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (ReferenceEquals(current, ancestor))
            {
                Log.Debug("[Popup] IsElementDescendantOf returning true");
                return true;
            }
        }

        Log.Debug("[Popup] IsElementDescendantOf returning false");
        return false;
    }

}


