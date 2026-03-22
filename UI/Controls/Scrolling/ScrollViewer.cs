using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ScrollViewer : ContentControl
{
    private const float ContentScrollBarGap = 1f;
    private static readonly Serilog.ILogger Log = Logger.GetFor<ScrollViewer>();
    public static readonly DependencyProperty UseTransformContentScrollingProperty =
        DependencyProperty.RegisterAttached(
            "UseTransformContentScrolling",
            typeof(bool),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(
                true,
                FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    Log.Debug("[ScrollViewer] UseTransformContentScrolling property changed");
                    if (dependencyObject is not UIElement element)
                    {
                        Log.Debug("[ScrollViewer] UseTransformContentScrolling early return: not a UIElement");
                        return;
                    }

                    element.InvalidateArrange();
                    element.InvalidateVisual();
                    if (element.VisualParent is ScrollViewer visualViewer)
                    {
                        Log.Debug("[ScrollViewer] UseTransformContentScrolling invalidating visual parent ScrollViewer");
                        visualViewer.InvalidateArrange();
                        visualViewer.InvalidateVisual();
                    }
                    else if (element.LogicalParent is ScrollViewer logicalViewer)
                    {
                        Log.Debug("[ScrollViewer] UseTransformContentScrolling invalidating logical parent ScrollViewer");
                        logicalViewer.InvalidateArrange();
                        logicalViewer.InvalidateVisual();
                    }
                    Log.Debug("[ScrollViewer] UseTransformContentScrolling property changed complete");
                }));

    public static readonly DependencyProperty HorizontalScrollBarVisibilityProperty =
        DependencyProperty.Register(
            nameof(HorizontalScrollBarVisibility),
            typeof(ScrollBarVisibility),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(ScrollBarVisibility.Disabled, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty VerticalScrollBarVisibilityProperty =
        DependencyProperty.Register(
            nameof(VerticalScrollBarVisibility),
            typeof(ScrollBarVisibility),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(ScrollBarVisibility.Auto, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HorizontalOffsetProperty =
        DependencyProperty.Register(
            nameof(HorizontalOffset),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VerticalOffsetProperty =
        DependencyProperty.Register(
            nameof(VerticalOffset),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ExtentWidthProperty =
        DependencyProperty.Register(
            nameof(ExtentWidth),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ExtentHeightProperty =
        DependencyProperty.Register(
            nameof(ExtentHeight),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ViewportWidthProperty =
        DependencyProperty.Register(
            nameof(ViewportWidth),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ViewportHeightProperty =
        DependencyProperty.Register(
            nameof(ViewportHeight),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ScrollBarThicknessProperty =
        DependencyProperty.Register(
            nameof(ScrollBarThickness),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(12f, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty LineScrollAmountProperty =
        DependencyProperty.Register(
            nameof(LineScrollAmount),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(24f));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(new Color(20, 20, 20), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(new Color(78, 78, 78), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(ScrollViewer),
            new FrameworkPropertyMetadata(1f, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly ScrollBar _horizontalBar;
    private readonly ScrollBar _verticalBar;
    private LayoutRect _contentViewportRect;
    private bool _showHorizontalBar;
    private bool _showVerticalBar;
    private int _inputScrollMutationDepth;
    private bool _suppressInternalScrollBarValueChange;
    private static int _diagWheelEvents;
    private static int _diagWheelHandled;
    private static int _diagSetOffsetCalls;
    private static int _diagSetOffsetNoOp;
    private static float _diagVerticalDelta;
    private static float _diagHorizontalDelta;

    public ScrollViewer()
    {
        Log.Debug("[ScrollViewer] ScrollViewer constructor called");
        _horizontalBar = new ScrollBar { Orientation = Orientation.Horizontal };
        _verticalBar = new ScrollBar { Orientation = Orientation.Vertical };
        _horizontalBar.ValueChanged += OnHorizontalScrollBarValueChanged;
        _verticalBar.ValueChanged += OnVerticalScrollBarValueChanged;

        _horizontalBar.SetVisualParent(this);
        _horizontalBar.SetLogicalParent(this);
        _verticalBar.SetVisualParent(this);
        _verticalBar.SetLogicalParent(this);
        Log.Debug("[ScrollViewer] ScrollViewer constructor complete");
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

    public float HorizontalOffset
    {
        get => GetValue<float>(HorizontalOffsetProperty);
        private set => SetValue(HorizontalOffsetProperty, value);
    }

    public float VerticalOffset
    {
        get => GetValue<float>(VerticalOffsetProperty);
        private set => SetValue(VerticalOffsetProperty, value);
    }

    public float ExtentWidth
    {
        get => GetValue<float>(ExtentWidthProperty);
        private set => SetValue(ExtentWidthProperty, value);
    }

    public float ExtentHeight
    {
        get => GetValue<float>(ExtentHeightProperty);
        private set => SetValue(ExtentHeightProperty, value);
    }

    public float ViewportWidth
    {
        get => GetValue<float>(ViewportWidthProperty);
        private set => SetValue(ViewportWidthProperty, value);
    }

    public float ViewportHeight
    {
        get => GetValue<float>(ViewportHeightProperty);
        private set => SetValue(ViewportHeightProperty, value);
    }

    public float ScrollBarThickness
    {
        get => GetValue<float>(ScrollBarThicknessProperty);
        set => SetValue(ScrollBarThicknessProperty, value);
    }

    public float LineScrollAmount
    {
        get => GetValue<float>(LineScrollAmountProperty);
        set => SetValue(LineScrollAmountProperty, value);
    }

    public override void InvalidateMeasure()
    {
        Log.Debug("[ScrollViewer] InvalidateMeasure called");
        base.InvalidateMeasure();
        Log.Debug("[ScrollViewer] InvalidateMeasure complete");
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

    public static bool GetUseTransformContentScrolling(UIElement element)
    {
        Log.Debug("[ScrollViewer] GetUseTransformContentScrolling called for element");
        var result = element.GetValue<bool>(UseTransformContentScrollingProperty);
        Log.Debug("[ScrollViewer] GetUseTransformContentScrolling returning {Result}", result);
        return result;
    }

    public static void SetUseTransformContentScrolling(UIElement element, bool value)
    {
        Log.Debug("[ScrollViewer] SetUseTransformContentScrolling called for element with value={Value}", value);
        element.SetValue(UseTransformContentScrollingProperty, value);
        Log.Debug("[ScrollViewer] SetUseTransformContentScrolling complete");
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[ScrollViewer] GetVisualChildren called");
        foreach (var child in base.GetVisualChildren())
        {
            yield return child;
        }

        if (_showHorizontalBar)
        {
            Log.Debug("[ScrollViewer] GetVisualChildren yielding horizontal bar");
            yield return _horizontalBar;
        }

        if (_showVerticalBar)
        {
            Log.Debug("[ScrollViewer] GetVisualChildren yielding vertical bar");
            yield return _verticalBar;
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var result = base.GetVisualChildCountForTraversal() +
               (_showHorizontalBar ? 1 : 0) +
               (_showVerticalBar ? 1 : 0);
        Log.Debug("[ScrollViewer] GetVisualChildCountForTraversal returning {Count}", result);
        return result;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[ScrollViewer] GetVisualChildAtForTraversal called with index={Index}", index);
        var baseCount = base.GetVisualChildCountForTraversal();
        if (index < baseCount)
        {
            var child = base.GetVisualChildAtForTraversal(index);
            Log.Debug("[ScrollViewer] GetVisualChildAtForTraversal returning base child");
            return child;
        }

        var extraIndex = index - baseCount;
        if (_showHorizontalBar)
        {
            if (extraIndex == 0)
            {
                Log.Debug("[ScrollViewer] GetVisualChildAtForTraversal returning horizontal bar");
                return _horizontalBar;
            }

            extraIndex--;
        }

        if (_showVerticalBar && extraIndex == 0)
        {
            Log.Debug("[ScrollViewer] GetVisualChildAtForTraversal returning vertical bar");
            return _verticalBar;
        }

        Log.Warning("[ScrollViewer] GetVisualChildAtForTraversal index out of range: {Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[ScrollViewer] GetLogicalChildren called");
        foreach (var child in base.GetLogicalChildren())
        {
            yield return child;
        }

        if (_showHorizontalBar)
        {
            Log.Debug("[ScrollViewer] GetLogicalChildren yielding horizontal bar");
            yield return _horizontalBar;
        }

        if (_showVerticalBar)
        {
            Log.Debug("[ScrollViewer] GetLogicalChildren yielding vertical bar");
            yield return _verticalBar;
        }
    }

    public void ScrollToHorizontalOffset(float offset)
    {
        Log.Debug("[ScrollViewer] ScrollToHorizontalOffset called with offset={Offset}", offset);
        SetOffsets(offset, VerticalOffset);
        Log.Debug("[ScrollViewer] ScrollToHorizontalOffset complete");
    }

    public void ScrollToVerticalOffset(float offset)
    {
        Log.Debug("[ScrollViewer] ScrollToVerticalOffset called with offset={Offset}", offset);
        SetOffsets(HorizontalOffset, offset);
        Log.Debug("[ScrollViewer] ScrollToVerticalOffset complete");
    }

    public void InvalidateScrollInfo()
    {
        Log.Debug("[ScrollViewer] InvalidateScrollInfo called");
        InvalidateMeasure();
        Log.Debug("[ScrollViewer] InvalidateScrollInfo complete");
    }

    internal bool TryGetContentViewportClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[ScrollViewer] TryGetContentViewportClipRect called");
        clipRect = _contentViewportRect;
        var result = clipRect.Width > 0f && clipRect.Height > 0f;
        Log.Debug("[ScrollViewer] TryGetContentViewportClipRect returning {Result}, clipRect={ClipRect}", result, clipRect);
        return result;
    }

    internal static ScrollViewerScrollMetricsSnapshot GetScrollMetricsAndReset()
    {
        Log.Information("[ScrollViewer] GetScrollMetricsAndReset called, resetting diagnostic counters");
        var snapshot = new ScrollViewerScrollMetricsSnapshot(
            _diagWheelEvents,
            _diagWheelHandled,
            _diagSetOffsetCalls,
            _diagSetOffsetNoOp,
            _diagHorizontalDelta,
            _diagVerticalDelta);
        _diagWheelEvents = 0;
        _diagWheelHandled = 0;
        _diagSetOffsetCalls = 0;
        _diagSetOffsetNoOp = 0;
        _diagHorizontalDelta = 0f;
        _diagVerticalDelta = 0f;
        Log.Information("[ScrollViewer] GetScrollMetricsAndReset returning snapshot WheelEvents={WheelEvents} WheelHandled={WheelHandled} SetOffsetCalls={SetOffsetCalls} SetOffsetNoOp={SetOffsetNoOp} TotalHorizontalDelta={TotalHorizontalDelta} TotalVerticalDelta={TotalVerticalDelta}",
            snapshot.WheelEvents, snapshot.WheelHandled, snapshot.SetOffsetCalls, snapshot.SetOffsetNoOpCalls, snapshot.TotalHorizontalDelta, snapshot.TotalVerticalDelta);
        return snapshot;
    }

    internal bool HandlePointerDownFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[ScrollViewer] HandlePointerDownFromInput called with pointerPosition={PointerPosition}", pointerPosition);
        _ = pointerPosition;
        var result = false;
        Log.Debug("[ScrollViewer] HandlePointerDownFromInput returning {Result}", result);
        return result;
    }

    internal bool HandlePointerMoveFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[ScrollViewer] HandlePointerMoveFromInput called with pointerPosition={PointerPosition}", pointerPosition);
        _ = pointerPosition;
        var result = false;
        Log.Debug("[ScrollViewer] HandlePointerMoveFromInput returning {Result}", result);
        return result;
    }

    internal bool HandlePointerUpFromInput()
    {
        Log.Debug("[ScrollViewer] HandlePointerUpFromInput called");
        var result = false;
        Log.Debug("[ScrollViewer] HandlePointerUpFromInput returning {Result}", result);
        return result;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ScrollViewer] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var border = MathF.Max(0f, BorderThickness);
        var horizontalBarThickness = ResolveHorizontalBarThicknessForLayout();
        var verticalBarThickness = ResolveVerticalBarThicknessForLayout();
        var contentBounds = new LayoutRect(
            LayoutSlot.X + border,
            LayoutSlot.Y + border,
            MathF.Max(0f, availableSize.X - (border * 2f)),
            MathF.Max(0f, availableSize.Y - (border * 2f)));

        Log.Debug("[ScrollViewer] MeasureOverride border={Border} horizontalBarThickness={HorizontalBarThickness} verticalBarThickness={VerticalBarThickness} contentBounds={ContentBounds}",
            border, horizontalBarThickness, verticalBarThickness, contentBounds);

        var decision = ResolveBarsAndMeasureContent(contentBounds);
        ApplyScrollMetrics(decision.ExtentWidth, decision.ExtentHeight, decision.ViewportWidth, decision.ViewportHeight, publishViewportMetrics: false);
        _showHorizontalBar = decision.ShowHorizontalBar;
        _showVerticalBar = decision.ShowVerticalBar;
        _contentViewportRect = decision.ViewportRect;
        UpdateScrollBars();

        var desiredViewportWidth = float.IsFinite(contentBounds.Width)
            ? decision.ViewportRect.Width
            : decision.ExtentWidth;
        var desiredViewportHeight = float.IsFinite(contentBounds.Height)
            ? decision.ViewportRect.Height
            : decision.ExtentHeight;

        var desiredWidth = desiredViewportWidth + (border * 2f) + GetVerticalBarReservation(_showVerticalBar, verticalBarThickness);
        var desiredHeight = desiredViewportHeight + (border * 2f) + GetHorizontalBarReservation(_showHorizontalBar, horizontalBarThickness);
        var result = new Vector2(MathF.Max(0f, desiredWidth), MathF.Max(0f, desiredHeight));
        Log.Debug("[ScrollViewer] MeasureOverride returning {Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ScrollViewer] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        var border = MathF.Max(0f, BorderThickness);
        var horizontalBarThickness = ResolveHorizontalBarThicknessForLayout();
        var verticalBarThickness = ResolveVerticalBarThicknessForLayout();
        var fullRect = new LayoutRect(LayoutSlot.X + border, LayoutSlot.Y + border, MathF.Max(0f, finalSize.X - (border * 2f)), MathF.Max(0f, finalSize.Y - (border * 2f)));
        Log.Debug("[ScrollViewer] ArrangeOverride border={Border} fullRect={FullRect}", border, fullRect);

        var decision = ResolveBarsForArrange(fullRect);
        ApplyScrollMetrics(decision.ExtentWidth, decision.ExtentHeight, decision.ViewportWidth, decision.ViewportHeight, publishViewportMetrics: true);
        SetOffsets(HorizontalOffset, VerticalOffset);
        _showHorizontalBar = decision.ShowHorizontalBar;
        _showVerticalBar = decision.ShowVerticalBar;
        _contentViewportRect = decision.ViewportRect;
        ArrangeContentForCurrentOffsets();

        if (_showHorizontalBar)
        {
            Log.Debug("[ScrollViewer] ArrangeOverride arranging horizontal bar");
            _horizontalBar.Arrange(new LayoutRect(
                fullRect.X,
                fullRect.Y + fullRect.Height - horizontalBarThickness,
                MathF.Max(0f, fullRect.Width - GetVerticalBarReservation(_showVerticalBar, verticalBarThickness)),
                horizontalBarThickness));
        }
        else
        {
            Log.Debug("[ScrollViewer] ArrangeOverride not showing horizontal bar");
        }

        if (_showVerticalBar)
        {
            Log.Debug("[ScrollViewer] ArrangeOverride arranging vertical bar");
            _verticalBar.Arrange(new LayoutRect(
                fullRect.X + fullRect.Width - verticalBarThickness,
                fullRect.Y,
                verticalBarThickness,
                MathF.Max(0f, fullRect.Height - GetHorizontalBarReservation(_showHorizontalBar, horizontalBarThickness))));
        }
        else
        {
            Log.Debug("[ScrollViewer] ArrangeOverride not showing vertical bar");
        }

        UpdateScrollBars();
        var result = finalSize;
        Log.Debug("[ScrollViewer] ArrangeOverride returning {Result}", result);
        return result;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[ScrollViewer] OnRender called");
        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);
        if (BorderThickness > 0f)
        {
            Log.Debug("[ScrollViewer] OnRender drawing border");
            UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, BorderThickness, BorderBrush, Opacity);
        }
        Log.Debug("[ScrollViewer] OnRender complete");
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[ScrollViewer] TryGetClipRect called");
        var horizontalBarThickness = ResolveHorizontalBarThicknessForLayout();
        var verticalBarThickness = ResolveVerticalBarThicknessForLayout();
        clipRect = new LayoutRect(
            _contentViewportRect.X,
            _contentViewportRect.Y,
            _contentViewportRect.Width + GetVerticalBarReservation(_showVerticalBar, verticalBarThickness),
            _contentViewportRect.Height + GetHorizontalBarReservation(_showHorizontalBar, horizontalBarThickness));
        Log.Debug("[ScrollViewer] TryGetClipRect returning clipRect={ClipRect}", clipRect);
        return true;
    }

    private (bool ShowHorizontalBar, bool ShowVerticalBar, float ExtentWidth, float ExtentHeight, float ViewportWidth, float ViewportHeight, LayoutRect ViewportRect)
        ResolveBarsAndMeasureContent(LayoutRect bounds)
    {
        Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent called with bounds={Bounds}", bounds);
        var horizontalBarThickness = ResolveHorizontalBarThicknessForLayout();
        var verticalBarThickness = ResolveVerticalBarThicknessForLayout();
        var showHorizontal = HorizontalScrollBarVisibility == ScrollBarVisibility.Visible;
        var showVertical = VerticalScrollBarVisibility == ScrollBarVisibility.Visible;
        var preferSinglePass = ShouldPreferSinglePassAutoBarMeasure();
        Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent initial showHorizontal={ShowHorizontal} showVertical={ShowVertical} preferSinglePass={PreferSinglePass}",
            showHorizontal, showVertical, preferSinglePass);

        for (var i = 0; i < 2; i++)
        {
            Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent loop iteration {Iteration}", i);
            var viewportWidth = MathF.Max(0f, bounds.Width - GetVerticalBarReservation(showVertical, verticalBarThickness));
            var viewportHeight = MathF.Max(0f, bounds.Height - GetHorizontalBarReservation(showHorizontal, horizontalBarThickness));
            Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent iteration {Iteration} viewportWidth={ViewportWidth} viewportHeight={ViewportHeight}",
                i, viewportWidth, viewportHeight);

            MeasureContent(viewportWidth, viewportHeight, out var extentWidth, out var extentHeight);
            Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent iteration {Iteration} measured extentWidth={ExtentWidth} extentHeight={ExtentHeight}",
                i, extentWidth, extentHeight);

            if (HorizontalScrollBarVisibility == ScrollBarVisibility.Auto)
            {
                showHorizontal = extentWidth > viewportWidth + 0.01f;
                Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent iteration {Iteration} Auto horizontal, showHorizontal={ShowHorizontal}", i, showHorizontal);
            }

            if (VerticalScrollBarVisibility == ScrollBarVisibility.Auto)
            {
                showVertical = extentHeight > viewportHeight + 0.01f;
                Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent iteration {Iteration} Auto vertical, showVertical={ShowVertical}", i, showVertical);
            }

            if (preferSinglePass)
            {
                Log.Information("[ScrollViewer] ResolveBarsAndMeasureContent single pass complete, returning early");
                return (
                    showHorizontal,
                    showVertical,
                    extentWidth,
                    extentHeight,
                    viewportWidth,
                    viewportHeight,
                    new LayoutRect(bounds.X, bounds.Y, viewportWidth, viewportHeight));
            }
        }

        Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent second pass");
        var finalViewportWidth = MathF.Max(0f, bounds.Width - GetVerticalBarReservation(showVertical, verticalBarThickness));
        var finalViewportHeight = MathF.Max(0f, bounds.Height - GetHorizontalBarReservation(showHorizontal, horizontalBarThickness));
        MeasureContent(finalViewportWidth, finalViewportHeight, out var finalExtentWidth, out var finalExtentHeight);
        Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent final extentWidth={ExtentWidth} extentHeight={ExtentHeight}",
            finalExtentWidth, finalExtentHeight);

        var result = (
            showHorizontal,
            showVertical,
            finalExtentWidth,
            finalExtentHeight,
            finalViewportWidth,
            finalViewportHeight,
            new LayoutRect(bounds.X, bounds.Y, finalViewportWidth, finalViewportHeight));
        Log.Debug("[ScrollViewer] ResolveBarsAndMeasureContent returning result");
        return result;
    }

    private (bool ShowHorizontalBar, bool ShowVerticalBar, float ExtentWidth, float ExtentHeight, float ViewportWidth, float ViewportHeight, LayoutRect ViewportRect)
        ResolveBarsForArrange(LayoutRect bounds)
    {
        Log.Debug("[ScrollViewer] ResolveBarsForArrange called with bounds={Bounds}", bounds);
        var horizontalBarThickness = ResolveHorizontalBarThicknessForLayout();
        var verticalBarThickness = ResolveVerticalBarThicknessForLayout();
        var extentWidth = MathF.Max(0f, ExtentWidth);
        var extentHeight = MathF.Max(0f, ExtentHeight);
        var showHorizontal = HorizontalScrollBarVisibility == ScrollBarVisibility.Visible;
        var showVertical = VerticalScrollBarVisibility == ScrollBarVisibility.Visible;
        Log.Debug("[ScrollViewer] ResolveBarsForArrange extentWidth={ExtentWidth} extentHeight={ExtentHeight} showHorizontal={ShowHorizontal} showVertical={ShowVertical}",
            extentWidth, extentHeight, showHorizontal, showVertical);

        for (var i = 0; i < 2; i++)
        {
            Log.Debug("[ScrollViewer] ResolveBarsForArrange loop iteration {Iteration}", i);
            var viewportWidth = MathF.Max(0f, bounds.Width - GetVerticalBarReservation(showVertical, verticalBarThickness));
            var viewportHeight = MathF.Max(0f, bounds.Height - GetHorizontalBarReservation(showHorizontal, horizontalBarThickness));
            Log.Debug("[ScrollViewer] ResolveBarsForArrange iteration {Iteration} viewportWidth={ViewportWidth} viewportHeight={ViewportHeight}",
                i, viewportWidth, viewportHeight);

            if (HorizontalScrollBarVisibility == ScrollBarVisibility.Auto)
            {
                showHorizontal = extentWidth > viewportWidth + 0.01f;
                Log.Debug("[ScrollViewer] ResolveBarsForArrange iteration {Iteration} Auto horizontal, showHorizontal={ShowHorizontal}", i, showHorizontal);
            }

            if (VerticalScrollBarVisibility == ScrollBarVisibility.Auto)
            {
                showVertical = extentHeight > viewportHeight + 0.01f;
                Log.Debug("[ScrollViewer] ResolveBarsForArrange iteration {Iteration} Auto vertical, showVertical={ShowVertical}", i, showVertical);
            }
        }

        var finalViewportWidth = MathF.Max(0f, bounds.Width - GetVerticalBarReservation(showVertical, verticalBarThickness));
        var finalViewportHeight = MathF.Max(0f, bounds.Height - GetHorizontalBarReservation(showHorizontal, horizontalBarThickness));

        var result = (
            showHorizontal,
            showVertical,
            extentWidth,
            extentHeight,
            finalViewportWidth,
            finalViewportHeight,
            new LayoutRect(bounds.X, bounds.Y, finalViewportWidth, finalViewportHeight));
        Log.Debug("[ScrollViewer] ResolveBarsForArrange returning result");
        return result;
    }

    private void MeasureContent(float viewportWidth, float viewportHeight, out float extentWidth, out float extentHeight)
    {
        Log.Debug("[ScrollViewer] MeasureContent called with viewportWidth={ViewportWidth} viewportHeight={ViewportHeight}", viewportWidth, viewportHeight);
        var canScrollHorizontally = HorizontalScrollBarVisibility != ScrollBarVisibility.Disabled;
        var canScrollVertically = VerticalScrollBarVisibility != ScrollBarVisibility.Disabled;
        Log.Debug("[ScrollViewer] MeasureContent canScrollHorizontally={CanScrollHorizontally} canScrollVertically={CanScrollVertically}",
            canScrollHorizontally, canScrollVertically);

        if (ContentElement is FrameworkElement content)
        {
            Log.Debug("[ScrollViewer] MeasureContent measuring FrameworkElement content");
            var constraint = new Vector2(
                canScrollHorizontally ? float.PositiveInfinity : viewportWidth,
                canScrollVertically ? float.PositiveInfinity : viewportHeight);
            Log.Debug("[ScrollViewer] MeasureContent constraint={Constraint}", constraint);
            content.Measure(constraint);
        }
        else
        {
            Log.Debug("[ScrollViewer] MeasureContent no FrameworkElement content");
        }

        extentWidth = (ContentElement as FrameworkElement)?.DesiredSize.X ?? 0f;
        extentHeight = (ContentElement as FrameworkElement)?.DesiredSize.Y ?? 0f;
        Log.Debug("[ScrollViewer] MeasureContent extentWidth={ExtentWidth} extentHeight={ExtentHeight}", extentWidth, extentHeight);
    }

    private void ApplyScrollMetrics(
        float extentWidth,
        float extentHeight,
        float viewportWidth,
        float viewportHeight,
        bool publishViewportMetrics)
    {
        Log.Debug("[ScrollViewer] ApplyScrollMetrics called with extentWidth={ExtentWidth} extentHeight={ExtentHeight} viewportWidth={ViewportWidth} viewportHeight={ViewportHeight} publishViewportMetrics={PublishViewportMetrics}",
            extentWidth, extentHeight, viewportWidth, viewportHeight, publishViewportMetrics);
        var previousExtentWidth = ExtentWidth;
        var previousExtentHeight = ExtentHeight;
        var previousViewportWidth = ViewportWidth;
        var previousViewportHeight = ViewportHeight;
        Log.Debug("[ScrollViewer] ApplyScrollMetrics previous extentWidth={PreviousExtentWidth} extentHeight={PreviousExtentHeight} viewportWidth={PreviousViewportWidth} viewportHeight={PreviousViewportHeight}",
            previousExtentWidth, previousExtentHeight, previousViewportWidth, previousViewportHeight);

        SetIfChanged(ExtentWidthProperty, CoerceNonNegativeFinite(extentWidth, previousExtentWidth), "scrollviewer_extent_width_write_count");
        SetIfChanged(ExtentHeightProperty, CoerceNonNegativeFinite(extentHeight, previousExtentHeight), "scrollviewer_extent_height_write_count");
        if (!publishViewportMetrics)
        {
            Log.Debug("[ScrollViewer] ApplyScrollMetrics early return, not publishing viewport metrics");
            return;
        }

        SetIfChanged(ViewportWidthProperty, CoerceViewportMetric(viewportWidth, previousViewportWidth, ExtentWidth), "scrollviewer_viewport_width_write_count");
        SetIfChanged(ViewportHeightProperty, CoerceViewportMetric(viewportHeight, previousViewportHeight, ExtentHeight), "scrollviewer_viewport_height_write_count");
        Log.Debug("[ScrollViewer] ApplyScrollMetrics complete");
    }

    internal bool HandleMouseWheelFromInput(int delta)
    {
        Log.Debug("[ScrollViewer] HandleMouseWheelFromInput called with delta={Delta}", delta);
        if (!IsEnabled || delta == 0)
        {
            Log.Debug("[ScrollViewer] HandleMouseWheelFromInput early return: IsEnabled={IsEnabled} delta={Delta}", IsEnabled, delta);
            return false;
        }

        var beforeHorizontal = HorizontalOffset;
        var beforeVertical = VerticalOffset;
        var amount = MathF.Max(1f, LineScrollAmount);
        var direction = delta > 0 ? -1f : 1f;
        Log.Debug("[ScrollViewer] HandleMouseWheelFromInput beforeHorizontal={BeforeHorizontal} beforeVertical={BeforeVertical} amount={Amount} direction={Direction}",
            beforeHorizontal, beforeVertical, amount, direction);

        RunWithinInputScrollMutation(() => SetOffsets(HorizontalOffset, VerticalOffset + (direction * amount)));

        var handled = MathF.Abs(beforeHorizontal - HorizontalOffset) > 0.001f ||
                      MathF.Abs(beforeVertical - VerticalOffset) > 0.001f;
        Log.Information("[ScrollViewer] HandleMouseWheelFromInput handled={Handled}", handled);
        return handled;
    }

    private void SetOffsets(float horizontal, float vertical)
    {
        Log.Debug("[ScrollViewer] SetOffsets called with horizontal={Horizontal} vertical={Vertical}", horizontal, vertical);
        _diagSetOffsetCalls++;
        var beforeHorizontal = HorizontalOffset;
        var beforeVertical = VerticalOffset;
        var maxHorizontal = MathF.Max(0f, ExtentWidth - ViewportWidth);
        var maxVertical = MathF.Max(0f, ExtentHeight - ViewportHeight);
        var nextHorizontal = MathF.Max(0f, MathF.Min(maxHorizontal, horizontal));
        var nextVertical = MathF.Max(0f, MathF.Min(maxVertical, vertical));
        Log.Debug("[ScrollViewer] SetOffsets beforeHorizontal={BeforeHorizontal} beforeVertical={BeforeVertical} maxHorizontal={MaxHorizontal} maxVertical={MaxVertical} nextHorizontal={NextHorizontal} nextVertical={NextVertical}",
            beforeHorizontal, beforeVertical, maxHorizontal, maxVertical, nextHorizontal, nextVertical);

        SetIfChanged(HorizontalOffsetProperty, nextHorizontal);
        SetIfChanged(VerticalOffsetProperty, nextVertical);
        var horizontalDelta = MathF.Abs(beforeHorizontal - HorizontalOffset);
        var verticalDelta = MathF.Abs(beforeVertical - VerticalOffset);
        Log.Debug("[ScrollViewer] SetOffsets deltas horizontalDelta={HorizontalDelta} verticalDelta={VerticalDelta}", horizontalDelta, verticalDelta);

        if ((horizontalDelta > 0.001f || verticalDelta > 0.001f) &&
            !NeedsMeasure &&
            !NeedsArrange)
        {
            Log.Debug("[ScrollViewer] SetOffsets significant scroll detected");
            if (ContentElement is VirtualizingStackPanel virtualizingStackPanel)
            {
                Log.Debug("[ScrollViewer] SetOffsets VirtualizingStackPanel content");
                if (virtualizingStackPanel.RequiresMeasureForViewerOwnedOffsetChange(beforeHorizontal, HorizontalOffset, beforeVertical, VerticalOffset))
                {
                    Log.Information("[ScrollViewer] SetOffsets VirtualizingStackPanel requires measure");
                    InvalidateMeasure();
                    InvalidateArrange();
                }
                else
                {
                    Log.Debug("[ScrollViewer] SetOffsets VirtualizingStackPanel arranging content");
                    ArrangeContentForCurrentOffsets();
                    InvalidateVisual();
                }
            }
            else if (UsesTransformBasedContentScrolling())
            {
                Log.Debug("[ScrollViewer] SetOffsets using transform-based scrolling");
                if (ContentElement is UIElement contentElement)
                {
                    Log.Debug("[ScrollViewer] SetOffsets UIElement content");
                    if (contentElement.NeedsRender)
                    {
                        Log.Debug("[ScrollViewer] SetOffsets content needs render, notifying invalidation");
                        UiRoot.Current?.NotifyInvalidation(UiInvalidationType.Render, contentElement);
                    }
                    else
                    {
                        Log.Debug("[ScrollViewer] SetOffsets UIElement invalidating visual");
                        contentElement.InvalidateVisual();
                    }
                }
            }
            else
            {
                Log.Debug("[ScrollViewer] SetOffsets arranging content and invalidating");
                ArrangeContentForCurrentOffsets();
                InvalidateVisual();
            }
        }
        else
        {
            Log.Debug("[ScrollViewer] SetOffsets no-op or layout pending");
        }

        UpdateScrollBarValues();
        if (_inputScrollMutationDepth > 0 &&
            horizontalDelta <= 0.001f &&
            verticalDelta <= 0.001f)
        {
            Log.Debug("[ScrollViewer] SetOffsets input mutation active with no-op");
        }

        if (horizontalDelta > 0.001f || verticalDelta > 0.001f)
        {
            Log.Debug("[ScrollViewer] SetOffsets closing anchored popups");
            Popup.CloseAnchoredPopupsWithin(this);
        }

        if (horizontalDelta <= 0.001f && verticalDelta <= 0.001f)
        {
            _diagSetOffsetNoOp++;
            Log.Debug("[ScrollViewer] SetOffsets no-op detected, incrementing no-op counter");
        }
        Log.Debug("[ScrollViewer] SetOffsets complete");
    }

    private void RunWithinInputScrollMutation(Action action)
    {
        Log.Debug("[ScrollViewer] RunWithinInputScrollMutation called, depth={Depth}", _inputScrollMutationDepth);
        _inputScrollMutationDepth++;
        try
        {
            Log.Debug("[ScrollViewer] RunWithinInputScrollMutation executing action");
            action();
            Log.Debug("[ScrollViewer] RunWithinInputScrollMutation action complete");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[ScrollViewer] RunWithinInputScrollMutation exception");
            throw;
        }
        finally
        {
            _inputScrollMutationDepth--;
            Log.Debug("[ScrollViewer] RunWithinInputScrollMutation complete, depth={Depth}", _inputScrollMutationDepth);
        }
    }

    private void ArrangeContentForCurrentOffsets()
    {
        Log.Debug("[ScrollViewer] ArrangeContentForCurrentOffsets called");
        if (ContentElement is not FrameworkElement content)
        {
            Log.Debug("[ScrollViewer] ArrangeContentForCurrentOffsets early return: no FrameworkElement content");
            return;
        }

        if (_contentViewportRect.Width <= 0f || _contentViewportRect.Height <= 0f)
        {
            Log.Debug("[ScrollViewer] ArrangeContentForCurrentOffsets early return: empty viewport rect");
            return;
        }

        var arrangedWidth = HorizontalScrollBarVisibility == ScrollBarVisibility.Disabled
            ? ViewportWidth
            : MathF.Max(ViewportWidth, ExtentWidth);
        var arrangedHeight = MathF.Max(ViewportHeight, ExtentHeight);
        var useTransformScrolling = UsesTransformBasedContentScrolling();
        var contentX = useTransformScrolling ? _contentViewportRect.X : _contentViewportRect.X - HorizontalOffset;
        var contentY = useTransformScrolling ? _contentViewportRect.Y : _contentViewportRect.Y - VerticalOffset;
        Log.Debug("[ScrollViewer] ArrangeContentForCurrentOffsets arrangedWidth={ArrangedWidth} arrangedHeight={ArrangedHeight} useTransformScrolling={UseTransformScrolling} contentX={ContentX} contentY={ContentY}",
            arrangedWidth, arrangedHeight, useTransformScrolling, contentX, contentY);

        content.Arrange(new LayoutRect(
            contentX,
            contentY,
            arrangedWidth,
            arrangedHeight));
        content.InvalidateVisual();
        Log.Debug("[ScrollViewer] ArrangeContentForCurrentOffsets complete");
    }

    private bool ShouldPreferSinglePassAutoBarMeasure()
    {
        Log.Debug("[ScrollViewer] ShouldPreferSinglePassAutoBarMeasure called");
        if (ContentElement is not VirtualizingStackPanel)
        {
            Log.Debug("[ScrollViewer] ShouldPreferSinglePassAutoBarMeasure returning false: not VirtualizingStackPanel");
            return false;
        }

        var result = HorizontalScrollBarVisibility == ScrollBarVisibility.Auto ||
               VerticalScrollBarVisibility == ScrollBarVisibility.Auto;
        Log.Debug("[ScrollViewer] ShouldPreferSinglePassAutoBarMeasure returning {Result}", result);
        return result;
    }

    private bool UsesTransformBasedContentScrolling()
    {
        Log.Debug("[ScrollViewer] UsesTransformBasedContentScrolling called");
        if (ContentElement is IScrollTransformContent)
        {
            Log.Debug("[ScrollViewer] UsesTransformBasedContentScrolling returning true: IScrollTransformContent");
            return true;
        }

        var result = ContentElement is Panel panel &&
               panel is not VirtualizingStackPanel &&
               GetUseTransformContentScrolling(panel);
        Log.Debug("[ScrollViewer] UsesTransformBasedContentScrolling returning {Result}", result);
        return result;
    }

    private void UpdateScrollBars()
    {
        Log.Debug("[ScrollViewer] UpdateScrollBars called, suppressing internal value change");
        _suppressInternalScrollBarValueChange = true;
        try
        {
            SetIfChanged(ScrollBar.ViewportSizeProperty, _horizontalBar, ViewportWidth);
            SetIfChanged(ScrollBar.ViewportSizeProperty, _verticalBar, ViewportHeight);
            SetIfChanged(ScrollBar.MinimumProperty, _horizontalBar, 0f);
            SetIfChanged(ScrollBar.MinimumProperty, _verticalBar, 0f);
            SetIfChanged(ScrollBar.MaximumProperty, _horizontalBar, ExtentWidth);
            SetIfChanged(ScrollBar.MaximumProperty, _verticalBar, ExtentHeight);
            SetIfChanged(ScrollBar.SmallChangeProperty, _horizontalBar, MathF.Max(1f, LineScrollAmount));
            SetIfChanged(ScrollBar.SmallChangeProperty, _verticalBar, MathF.Max(1f, LineScrollAmount));
            SetIfChanged(ScrollBar.LargeChangeProperty, _horizontalBar, MathF.Max(1f, ViewportWidth));
            SetIfChanged(ScrollBar.LargeChangeProperty, _verticalBar, MathF.Max(1f, ViewportHeight));
            SetIfChanged(ScrollBar.ValueProperty, _horizontalBar, HorizontalOffset);
            SetIfChanged(ScrollBar.ValueProperty, _verticalBar, VerticalOffset);
            Log.Debug("[ScrollViewer] UpdateScrollBars values updated");
        }
        finally
        {
            _suppressInternalScrollBarValueChange = false;
            Log.Debug("[ScrollViewer] UpdateScrollBars complete, restoring internal value change");
        }
    }

    private float ResolveHorizontalBarThicknessForLayout()
    {
        Log.Debug("[ScrollViewer] ResolveHorizontalBarThicknessForLayout called");
        if (_horizontalBar.GetValueSource(FrameworkElement.HeightProperty) != DependencyPropertyValueSource.Default &&
            float.IsFinite(_horizontalBar.Height) &&
            _horizontalBar.Height > 0f)
        {
            var result = MathF.Max(8f, _horizontalBar.Height);
            Log.Debug("[ScrollViewer] ResolveHorizontalBarThicknessForLayout from bar height: {Result}", result);
            return result;
        }

        var defaultResult = MathF.Max(8f, ScrollBarThickness);
        Log.Debug("[ScrollViewer] ResolveHorizontalBarThicknessForLayout from ScrollBarThickness: {Result}", defaultResult);
        return defaultResult;
    }

    private float ResolveVerticalBarThicknessForLayout()
    {
        Log.Debug("[ScrollViewer] ResolveVerticalBarThicknessForLayout called");
        if (_verticalBar.GetValueSource(FrameworkElement.WidthProperty) != DependencyPropertyValueSource.Default &&
            float.IsFinite(_verticalBar.Width) &&
            _verticalBar.Width > 0f)
        {
            var result = MathF.Max(8f, _verticalBar.Width);
            Log.Debug("[ScrollViewer] ResolveVerticalBarThicknessForLayout from bar width: {Result}", result);
            return result;
        }

        var defaultResult = MathF.Max(8f, ScrollBarThickness);
        Log.Debug("[ScrollViewer] ResolveVerticalBarThicknessForLayout from ScrollBarThickness: {Result}", defaultResult);
        return defaultResult;
    }

    private void UpdateScrollBarValues()
    {
        Log.Debug("[ScrollViewer] UpdateScrollBarValues called, suppressing internal value change");
        _suppressInternalScrollBarValueChange = true;
        try
        {
            SetIfChanged(ScrollBar.ValueProperty, _horizontalBar, HorizontalOffset);
            SetIfChanged(ScrollBar.ValueProperty, _verticalBar, VerticalOffset);
            Log.Debug("[ScrollViewer] UpdateScrollBarValues values updated");
        }
        finally
        {
            _suppressInternalScrollBarValueChange = false;
            Log.Debug("[ScrollViewer] UpdateScrollBarValues complete, restoring internal value change");
        }
    }

    private void OnHorizontalScrollBarValueChanged(object? sender, RoutedSimpleEventArgs args)
    {
        Log.Debug("[ScrollViewer] OnHorizontalScrollBarValueChanged called");
        if (_suppressInternalScrollBarValueChange)
        {
            Log.Debug("[ScrollViewer] OnHorizontalScrollBarValueChanged early return: suppressing internal value change");
            return;
        }

        Log.Debug("[ScrollViewer] OnHorizontalScrollBarValueChanged calling SetOffsets with _horizontalBar.Value={Value} VerticalOffset={VerticalOffset}",
            _horizontalBar.Value, VerticalOffset);
        RunWithinInputScrollMutation(() => SetOffsets(_horizontalBar.Value, VerticalOffset));
        Log.Debug("[ScrollViewer] OnHorizontalScrollBarValueChanged complete");
    }

    private void OnVerticalScrollBarValueChanged(object? sender, RoutedSimpleEventArgs args)
    {
        Log.Debug("[ScrollViewer] OnVerticalScrollBarValueChanged called");
        if (_suppressInternalScrollBarValueChange)
        {
            Log.Debug("[ScrollViewer] OnVerticalScrollBarValueChanged early return: suppressing internal value change");
            return;
        }

        Log.Debug("[ScrollViewer] OnVerticalScrollBarValueChanged calling SetOffsets with HorizontalOffset={HorizontalOffset} _verticalBar.Value={Value}",
            HorizontalOffset, _verticalBar.Value);
        RunWithinInputScrollMutation(() => SetOffsets(HorizontalOffset, _verticalBar.Value));
        Log.Debug("[ScrollViewer] OnVerticalScrollBarValueChanged complete");
    }

    private void SetIfChanged(DependencyProperty property, float value, string? diagnosticsCounterName = null)
    {
        Log.Debug("[ScrollViewer] SetIfChanged called for property={PropertyName} value={Value} diagnosticsCounterName={DiagnosticsCounterName}",
            property.Name, value, diagnosticsCounterName ?? "null");
        if (AreClose(GetValue<float>(property), value))
        {
            Log.Debug("[ScrollViewer] SetIfChanged early return: values are close, no change");
            return;
        }

        SetValue(property, value);
        Log.Debug("[ScrollViewer] SetIfChanged complete, value set");
    }

    private static void SetIfChanged(DependencyProperty property, ScrollBar scrollBar, float value)
    {
        Log.Debug("[ScrollViewer] SetIfChanged called for ScrollBar property={PropertyName} value={Value}", property.Name, value);
        if (AreClose(scrollBar.GetValue<float>(property), value))
        {
            Log.Debug("[ScrollViewer] SetIfChanged early return for ScrollBar: values are close, no change");
            return;
        }

        scrollBar.SetValue(property, value);
        Log.Debug("[ScrollViewer] SetIfChanged complete for ScrollBar, value set");
    }

    private static bool AreClose(float left, float right)
    {
        var result = MathF.Abs(left - right) <= 0.01f;
        return result;
    }

    private static float CoerceViewportMetric(float candidate, float previous, float extent)
    {
        Log.Debug("[ScrollViewer] CoerceViewportMetric called with candidate={Candidate} previous={Previous} extent={Extent}", candidate, previous, extent);
        if (float.IsFinite(candidate) && candidate >= 0f)
        {
            Log.Debug("[ScrollViewer] CoerceViewportMetric returning candidate: {Candidate}", candidate);
            return candidate;
        }

        if (float.IsFinite(previous) && previous >= 0f)
        {
            Log.Debug("[ScrollViewer] CoerceViewportMetric returning previous: {Previous}", previous);
            return previous;
        }

        if (float.IsFinite(extent) && extent >= 0f)
        {
            Log.Debug("[ScrollViewer] CoerceViewportMetric returning extent: {Extent}", extent);
            return extent;
        }

        Log.Warning("[ScrollViewer] CoerceViewportMetric returning 0f as fallback");
        return 0f;
    }

    private static float CoerceNonNegativeFinite(float candidate, float previous)
    {
        Log.Debug("[ScrollViewer] CoerceNonNegativeFinite called with candidate={Candidate} previous={Previous}", candidate, previous);
        if (float.IsFinite(candidate) && candidate >= 0f)
        {
            Log.Debug("[ScrollViewer] CoerceNonNegativeFinite returning candidate: {Candidate}", candidate);
            return candidate;
        }

        if (float.IsFinite(previous) && previous >= 0f)
        {
            Log.Debug("[ScrollViewer] CoerceNonNegativeFinite returning previous: {Previous}", previous);
            return previous;
        }

        Log.Warning("[ScrollViewer] CoerceNonNegativeFinite returning 0f as fallback");
        return 0f;
    }

    private static float GetVerticalBarReservation(bool showVerticalBar, float barSize)
    {
        Log.Debug("[ScrollViewer] GetVerticalBarReservation called with showVerticalBar={ShowVerticalBar} barSize={BarSize}", showVerticalBar, barSize);
        if (!showVerticalBar)
        {
            Log.Debug("[ScrollViewer] GetVerticalBarReservation returning 0f: not showing vertical bar");
            return 0f;
        }

        var result = barSize + ContentScrollBarGap;
        Log.Debug("[ScrollViewer] GetVerticalBarReservation returning {Result}", result);
        return result;
    }

    private static float GetHorizontalBarReservation(bool showHorizontalBar, float barSize)
    {
        Log.Debug("[ScrollViewer] GetHorizontalBarReservation called with showHorizontalBar={ShowHorizontalBar} barSize={BarSize}", showHorizontalBar, barSize);
        if (!showHorizontalBar)
        {
            Log.Debug("[ScrollViewer] GetHorizontalBarReservation returning 0f: not showing horizontal bar");
            return 0f;
        }

        var result = barSize + ContentScrollBarGap;
        Log.Debug("[ScrollViewer] GetHorizontalBarReservation returning {Result}", result);
        return result;
    }
}

public readonly record struct ScrollViewerScrollMetricsSnapshot(
    int WheelEvents,
    int WheelHandled,
    int SetOffsetCalls,
    int SetOffsetNoOpCalls,
    float TotalHorizontalDelta,
    float TotalVerticalDelta);
