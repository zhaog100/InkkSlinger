using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public enum TrackPartRole
{
    None,
    DecreaseButton,
    Thumb,
    IncreaseButton
}

public class Track : Panel
{
    private const float DefaultThumbMinLength = 14f;
    private const float MinimumThumbRatio = 0.05f;
    private const float FallbackThumbRatio = 0.1f;
    private const float ValueEpsilon = 0.01f;

    private static readonly Serilog.ILogger Log = Logger.GetFor<Track>();

    public static readonly DependencyProperty PartRoleProperty =
        DependencyProperty.RegisterAttached(
            "PartRole",
            typeof(TrackPartRole),
            typeof(Track),
            new FrameworkPropertyMetadata(
                TrackPartRole.None,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is not UIElement element)
                    {
                        Log.Debug("[Track] PartRole propertyChanged: element is not UIElement, skipping");
                        return;
                    }

                    Log.Debug("[Track] PartRole propertyChanged on element, checking parents");
                    if (element.VisualParent is Track visualTrack)
                    {
                        Log.Debug("[Track] PartRole propertyChanged: found VisualParent Track, invalidating layout");
                        visualTrack.InvalidateMeasure();
                        visualTrack.InvalidateArrange();
                        visualTrack.InvalidateVisual();
                    }
                    else if (element.LogicalParent is Track logicalTrack)
                    {
                        Log.Debug("[Track] PartRole propertyChanged: found LogicalParent Track, invalidating layout");
                        logicalTrack.InvalidateMeasure();
                        logicalTrack.InvalidateArrange();
                        logicalTrack.InvalidateVisual();
                    }
                }));

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(Track),
            new FrameworkPropertyMetadata(
                Orientation.Vertical,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(float),
            typeof(Track),
            new FrameworkPropertyMetadata(
                0f,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Track track)
                    {
                        Log.Debug("[Track] Minimum property changed, refreshing layout for state change");
                        track.RefreshLayoutForStateChange();
                    }
                }));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(float),
            typeof(Track),
            new FrameworkPropertyMetadata(
                0f,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Track track)
                    {
                        Log.Debug("[Track] Maximum property changed, refreshing layout for state change");
                        track.RefreshLayoutForStateChange();
                    }
                }));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(float),
            typeof(Track),
            new FrameworkPropertyMetadata(
                0f,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Track track)
                    {
                        Log.Debug("[Track] Value property changed, refreshing layout for state change");
                        track.RefreshLayoutForStateChange();
                    }
                }));

    public static readonly DependencyProperty ViewportSizeProperty =
        DependencyProperty.Register(
            nameof(ViewportSize),
            typeof(float),
            typeof(Track),
            new FrameworkPropertyMetadata(
                0f,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Track track)
                    {
                        Log.Debug("[Track] ViewportSize property changed, refreshing layout for state change");
                        track.RefreshLayoutForStateChange();
                    }
                }));

    public static readonly DependencyProperty IsViewportSizedThumbProperty =
        DependencyProperty.Register(
            nameof(IsViewportSizedThumb),
            typeof(bool),
            typeof(Track),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsDirectionReversedProperty =
        DependencyProperty.Register(
            nameof(IsDirectionReversed),
            typeof(bool),
            typeof(Track),
            new FrameworkPropertyMetadata(
                false,
                FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is Track track)
                    {
                        Log.Debug("[Track] IsDirectionReversed property changed, refreshing layout for state change");
                        track.RefreshLayoutForStateChange();
                    }
                }));

    public static readonly DependencyProperty ThumbLengthProperty =
        DependencyProperty.Register(
            nameof(ThumbLength),
            typeof(float),
            typeof(Track),
            new FrameworkPropertyMetadata(
                0f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float length && length >= 0f ? length : 0f));

    public static readonly DependencyProperty ThumbMinLengthProperty =
        DependencyProperty.Register(
            nameof(ThumbMinLength),
            typeof(float),
            typeof(Track),
            new FrameworkPropertyMetadata(
                DefaultThumbMinLength,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float length && length >= 6f ? length : DefaultThumbMinLength));

    public static readonly DependencyProperty TrackThicknessProperty =
        DependencyProperty.Register(
            nameof(TrackThickness),
            typeof(float),
            typeof(Track),
            new FrameworkPropertyMetadata(
                0f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float thickness && thickness >= 0f ? thickness : 0f));

    public static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(Track),
            new FrameworkPropertyMetadata(Color.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(Thickness),
            typeof(Track),
            new FrameworkPropertyMetadata(Thickness.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    private LayoutRect _trackRect;
    private LayoutRect _thumbRect;
    private LayoutRect _decreaseRegionRect;
    private LayoutRect _increaseRegionRect;

    public Orientation Orientation
    {
        get => GetValue<Orientation>(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    public float Minimum
    {
        get => GetValue<float>(MinimumProperty);
        set => SetValue(MinimumProperty, value);
    }

    public float Maximum
    {
        get => GetValue<float>(MaximumProperty);
        set => SetValue(MaximumProperty, value);
    }

    public float Value
    {
        get => GetValue<float>(ValueProperty);
        set => SetValue(ValueProperty, value);
    }

    public float ViewportSize
    {
        get => GetValue<float>(ViewportSizeProperty);
        set => SetValue(ViewportSizeProperty, value);
    }

    public bool IsViewportSizedThumb
    {
        get => GetValue<bool>(IsViewportSizedThumbProperty);
        set => SetValue(IsViewportSizedThumbProperty, value);
    }

    public bool IsDirectionReversed
    {
        get => GetValue<bool>(IsDirectionReversedProperty);
        set => SetValue(IsDirectionReversedProperty, value);
    }

    public float ThumbLength
    {
        get => GetValue<float>(ThumbLengthProperty);
        set => SetValue(ThumbLengthProperty, value);
    }

    public float ThumbMinLength
    {
        get => GetValue<float>(ThumbMinLengthProperty);
        set => SetValue(ThumbMinLengthProperty, value);
    }

    public float TrackThickness
    {
        get => GetValue<float>(TrackThicknessProperty);
        set => SetValue(TrackThicknessProperty, value);
    }

    public Color BorderBrush
    {
        get => GetValue<Color>(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public Thickness BorderThickness
    {
        get => GetValue<Thickness>(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public static TrackPartRole GetPartRole(UIElement element)
    {
        Log.Debug("[Track] GetPartRole called for element");
        return element.GetValue<TrackPartRole>(PartRoleProperty);
    }

    private void RefreshLayoutForStateChange()
    {
        Log.Debug("[Track] RefreshLayoutForStateChange entered with LayoutSlotWidth={LayoutSlotWidth}, LayoutSlotHeight={LayoutSlotHeight}", LayoutSlot.Width, LayoutSlot.Height);
        if (LayoutSlot.Width <= 0f || LayoutSlot.Height <= 0f)
        {
            Log.Debug("[Track] RefreshLayoutForStateChange: LayoutSlot has zero or negative dimensions, invalidating arrange and returning early");
            InvalidateArrange();
            return;
        }

        ResolveParts(out var decreaseButton, out var thumb, out var increaseButton);
        Log.Debug("[Track] RefreshLayoutForStateChange: resolved parts - decreaseButton={DecreaseButtonFound}, thumb={ThumbFound}, increaseButton={IncreaseButtonFound}",
            decreaseButton != null, thumb != null, increaseButton != null);

        var finalSize = new Vector2(LayoutSlot.Width, LayoutSlot.Height);
        Log.Debug("[Track] RefreshLayoutForStateChange: finalSize={FinalSize}, Orientation={Orientation}", finalSize, Orientation);
        if (Orientation == Orientation.Vertical)
        {
            Log.Debug("[Track] RefreshLayoutForStateChange: arranging vertically");
            ArrangeVertical(finalSize, decreaseButton, thumb, increaseButton);
        }
        else
        {
            Log.Debug("[Track] RefreshLayoutForStateChange: arranging horizontally");
            ArrangeHorizontal(finalSize, decreaseButton, thumb, increaseButton);
        }

        Log.Debug("[Track] RefreshLayoutForStateChange: iterating {ChildCount} children", Children.Count);
        for (var i = 0; i < Children.Count; i++)
        {
            if (Children[i] is not FrameworkElement child)
            {
                Log.Debug("[Track] RefreshLayoutForStateChange: child[{Index}] is not FrameworkElement, skipping", i);
                continue;
            }

            var partRole = GetPartRole(child);
            Log.Debug("[Track] RefreshLayoutForStateChange: child[{Index}] has PartRole={PartRole}", i, partRole);
            if (GetPartRole(child) == TrackPartRole.None)
            {
                Log.Debug("[Track] RefreshLayoutForStateChange: child[{Index}] has no PartRole, arranging to full slot", i);
                child.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
            }

            child.InvalidateVisual();
        }

        Log.Debug("[Track] RefreshLayoutForStateChange: invalidating visual and returning");
        InvalidateVisual();
    }

    public static void SetPartRole(UIElement element, TrackPartRole role)
    {
        Log.Debug("[Track] SetPartRole called with role={Role}", role);
        element.SetValue(PartRoleProperty, role);
    }

    internal LayoutRect GetThumbRect()
    {
        Log.Debug("[Track] GetThumbRect returning _thumbRect={ThumbRect}", _thumbRect);
        return _thumbRect;
    }

    internal LayoutRect GetTrackRect()
    {
        Log.Debug("[Track] GetTrackRect returning _trackRect={TrackRect}", _trackRect);
        return _trackRect;
    }

    internal float GetThumbTravel()
    {
        var travel = Orientation == Orientation.Vertical
            ? _thumbRect.Y - _trackRect.Y
            : _thumbRect.X - _trackRect.X;
        Log.Debug("[Track] GetThumbTravel returning {ThumbTravel}, Orientation={Orientation}", travel, Orientation);
        return travel;
    }

    internal float GetValueFromThumbTravel(float thumbTravel)
    {
        Log.Debug("[Track] GetValueFromThumbTravel entered with thumbTravel={ThumbTravel}", thumbTravel);
        var scrollableRange = GetScrollableRange();
        Log.Debug("[Track] GetValueFromThumbTravel: scrollableRange={ScrollableRange}", scrollableRange);
        if (scrollableRange <= ValueEpsilon)
        {
            Log.Debug("[Track] GetValueFromThumbTravel: scrollableRange <= ValueEpsilon, returning Minimum={Minimum}", Minimum);
            return Minimum;
        }

        var trackLength = GetAxisLength(_trackRect);
        var thumbLength = GetAxisLength(_thumbRect);
        var maxTravel = MathF.Max(0f, trackLength - thumbLength);
        Log.Debug("[Track] GetValueFromThumbTravel: trackLength={TrackLength}, thumbLength={ThumbLength}, maxTravel={MaxTravel}", trackLength, thumbLength, maxTravel);
        if (maxTravel <= ValueEpsilon)
        {
            Log.Debug("[Track] GetValueFromThumbTravel: maxTravel <= ValueEpsilon, returning Minimum={Minimum}", Minimum);
            return Minimum;
        }

        var clampedTravel = MathF.Max(0f, MathF.Min(maxTravel, thumbTravel));
        var normalized = clampedTravel / maxTravel;
        Log.Debug("[Track] GetValueFromThumbTravel: clampedTravel={ClampedTravel}, normalized={Normalized}", clampedTravel, normalized);
        if (IsDirectionReversed)
        {
            normalized = 1f - normalized;
            Log.Debug("[Track] GetValueFromThumbTravel: direction reversed, new normalized={Normalized}", normalized);
        }

        var result = ClampValue(Minimum + (normalized * scrollableRange));
        Log.Debug("[Track] GetValueFromThumbTravel returning {Result}", result);
        return result;
    }

    internal float GetValueFromPoint(Vector2 point, bool useThumbCenterOffset)
    {
        Log.Debug("[Track] GetValueFromPoint entered with point={Point}, useThumbCenterOffset={UseThumbCenterOffset}", point, useThumbCenterOffset);
        var scrollableRange = GetScrollableRange();
        Log.Debug("[Track] GetValueFromPoint: scrollableRange={ScrollableRange}", scrollableRange);
        if (scrollableRange <= ValueEpsilon)
        {
            Log.Debug("[Track] GetValueFromPoint: scrollableRange <= ValueEpsilon, returning Minimum={Minimum}", Minimum);
            return Minimum;
        }

        var trackLength = GetAxisLength(_trackRect);
        var thumbLength = GetAxisLength(_thumbRect);
        var maxTravel = MathF.Max(0f, trackLength - thumbLength);
        Log.Debug("[Track] GetValueFromPoint: trackLength={TrackLength}, thumbLength={ThumbLength}, maxTravel={MaxTravel}", trackLength, thumbLength, maxTravel);
        if (maxTravel <= ValueEpsilon)
        {
            Log.Debug("[Track] GetValueFromPoint: maxTravel <= ValueEpsilon, returning Minimum={Minimum}", Minimum);
            return Minimum;
        }

        var axisPoint = Orientation == Orientation.Vertical ? point.Y : point.X;
        var trackStart = Orientation == Orientation.Vertical ? _trackRect.Y : _trackRect.X;
        var adjustedPoint = axisPoint - trackStart;
        Log.Debug("[Track] GetValueFromPoint: axisPoint={AxisPoint}, trackStart={TrackStart}, adjustedPoint={AdjustedPoint}", axisPoint, trackStart, adjustedPoint);
        if (useThumbCenterOffset)
        {
            adjustedPoint -= thumbLength / 2f;
            Log.Debug("[Track] GetValueFromPoint: applied thumb center offset, adjustedPoint={AdjustedPoint}", adjustedPoint);
        }

        var result = GetValueFromThumbTravel(adjustedPoint);
        Log.Debug("[Track] GetValueFromPoint returning {Result}", result);
        return result;
    }

    internal float GetValuePosition(float value)
    {
        Log.Debug("[Track] GetValuePosition entered with value={Value}", value);
        var scrollableRange = GetScrollableRange();
        var trackLength = GetAxisLength(_trackRect);
        var thumbLength = GetAxisLength(_thumbRect);
        var maxTravel = MathF.Max(0f, trackLength - thumbLength);
        Log.Debug("[Track] GetValuePosition: scrollableRange={ScrollableRange}, trackLength={TrackLength}, thumbLength={ThumbLength}, maxTravel={MaxTravel}",
            scrollableRange, trackLength, thumbLength, maxTravel);
        if (maxTravel <= ValueEpsilon || scrollableRange <= ValueEpsilon)
        {
            var fallback = Orientation == Orientation.Vertical
                ? _trackRect.Y + (trackLength / 2f)
                : _trackRect.X + (trackLength / 2f);
            Log.Debug("[Track] GetValuePosition: maxTravel or scrollableRange too small, returning fallback={Fallback}", fallback);
            return fallback;
        }

        var normalized = (ClampValue(value) - Minimum) / scrollableRange;
        var positionFraction = IsDirectionReversed ? 1f - normalized : normalized;
        Log.Debug("[Track] GetValuePosition: normalized={Normalized}, positionFraction={PositionFraction}, IsDirectionReversed={IsDirectionReversed}",
            normalized, positionFraction, IsDirectionReversed);
        var travel = maxTravel * MathF.Max(0f, MathF.Min(1f, positionFraction));
        var result = Orientation == Orientation.Vertical
            ? _trackRect.Y + travel + (thumbLength / 2f)
            : _trackRect.X + travel + (thumbLength / 2f);
        Log.Debug("[Track] GetValuePosition: travel={Travel}, result={Result}", travel, result);
        return result;
    }

    internal bool HitTestDecreaseRegion(Vector2 point)
    {
        var result = ContainsPoint(_decreaseRegionRect, point);
        Log.Debug("[Track] HitTestDecreaseRegion: point={Point}, result={Result}", point, result);
        return result;
    }

    internal bool HitTestIncreaseRegion(Vector2 point)
    {
        var result = ContainsPoint(_increaseRegionRect, point);
        Log.Debug("[Track] HitTestIncreaseRegion: point={Point}, result={Result}", point, result);
        return result;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Track] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        ResolveParts(out var decreaseButton, out var thumb, out var increaseButton);
        Log.Debug("[Track] MeasureOverride: resolved parts - decreaseButton={DecreaseButtonFound}, thumb={ThumbFound}, increaseButton={IncreaseButtonFound}",
            decreaseButton != null, thumb != null, increaseButton != null);

        MeasurePart(decreaseButton, availableSize);
        MeasurePart(thumb, availableSize);
        MeasurePart(increaseButton, availableSize);

        var baseDesired = base.MeasureOverride(availableSize);
        Log.Debug("[Track] MeasureOverride: base desired={BaseDesired}", baseDesired);
        var thumbLength = ResolveThumbAxisLength();
        Log.Debug("[Track] MeasureOverride: thumbLength={ThumbLength}, Orientation={Orientation}", thumbLength, Orientation);

        if (Orientation == Orientation.Vertical)
        {
            var cross = MathF.Max(
                MathF.Max(GetCrossDesiredSize(decreaseButton, isVertical: true), GetCrossDesiredSize(increaseButton, isVertical: true)),
                MathF.Max(GetCrossDesiredSize(thumb, isVertical: true), MathF.Max(ResolveTrackCrossLength(MathF.Max(GetCrossDesiredSize(thumb, isVertical: true), 12f)), 12f)));
            var desiredHeight =
                ResolveDesiredButtonLength(decreaseButton, cross, isVertical: true) +
                MathF.Max(thumbLength, ThumbMinLength) +
                ResolveDesiredButtonLength(increaseButton, cross, isVertical: true);
            var result = new Vector2(MathF.Max(baseDesired.X, cross), MathF.Max(baseDesired.Y, desiredHeight));
            Log.Debug("[Track] MeasureOverride (vertical): cross={Cross}, desiredHeight={DesiredHeight}, result={Result}", cross, desiredHeight, result);
            return result;
        }

        var horizontalCross = MathF.Max(
            MathF.Max(GetCrossDesiredSize(decreaseButton, isVertical: false), GetCrossDesiredSize(increaseButton, isVertical: false)),
            MathF.Max(GetCrossDesiredSize(thumb, isVertical: false), MathF.Max(ResolveTrackCrossLength(MathF.Max(GetCrossDesiredSize(thumb, isVertical: false), 12f)), 12f)));
        var desiredWidth =
            ResolveDesiredButtonLength(decreaseButton, horizontalCross, isVertical: false) +
            MathF.Max(thumbLength, ThumbMinLength) +
            ResolveDesiredButtonLength(increaseButton, horizontalCross, isVertical: false);
        var horizontalResult = new Vector2(MathF.Max(baseDesired.X, desiredWidth), MathF.Max(baseDesired.Y, horizontalCross));
        Log.Debug("[Track] MeasureOverride (horizontal): cross={Cross}, desiredWidth={DesiredWidth}, result={Result}", horizontalCross, desiredWidth, horizontalResult);
        return horizontalResult;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[Track] ArrangeOverride entered with finalSize={FinalSize}", finalSize);
        ResolveParts(out var decreaseButton, out var thumb, out var increaseButton);
        Log.Debug("[Track] ArrangeOverride: resolved parts - decreaseButton={DecreaseButtonFound}, thumb={ThumbFound}, increaseButton={IncreaseButtonFound}",
            decreaseButton != null, thumb != null, increaseButton != null);

        if (Orientation == Orientation.Vertical)
        {
            Log.Debug("[Track] ArrangeOverride: arranging vertically");
            ArrangeVertical(finalSize, decreaseButton, thumb, increaseButton);
        }
        else
        {
            Log.Debug("[Track] ArrangeOverride: arranging horizontally");
            ArrangeHorizontal(finalSize, decreaseButton, thumb, increaseButton);
        }

        Log.Debug("[Track] ArrangeOverride: iterating {ChildCount} children for untyped parts", Children.Count);
        for (var i = 0; i < Children.Count; i++)
        {
            if (Children[i] is not FrameworkElement child)
            {
                Log.Debug("[Track] ArrangeOverride: child[{Index}] is not FrameworkElement, skipping", i);
                continue;
            }

            if (GetPartRole(child) != TrackPartRole.None)
            {
                Log.Debug("[Track] ArrangeOverride: child[{Index}] has PartRole={PartRole}, skipping", i, GetPartRole(child));
                continue;
            }

            Log.Debug("[Track] ArrangeOverride: child[{Index}] has no PartRole, arranging to full slot", i);
            child.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
        }

        Log.Debug("[Track] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Track] OnRender entered, _trackRect={TrackRect}", _trackRect);
        if (_trackRect.Width <= 0f || _trackRect.Height <= 0f)
        {
            Log.Debug("[Track] OnRender: trackRect has zero or negative dimensions, returning early");
            return;
        }

        Log.Debug("[Track] OnRender: drawing track rect with Background={Background}, Opacity={Opacity}", Background, Opacity);
        UiDrawing.DrawFilledRect(spriteBatch, _trackRect, Background, Opacity);
        DrawBorder(spriteBatch, _trackRect);
        Log.Debug("[Track] OnRender completed");
    }

    private void ArrangeVertical(
        Vector2 finalSize,
        FrameworkElement? decreaseButton,
        FrameworkElement? thumb,
        FrameworkElement? increaseButton)
    {
        Log.Debug("[Track] ArrangeVertical entered with finalSize={FinalSize}, IsViewportSizedThumb={IsViewportSizedThumb}, IsDirectionReversed={IsDirectionReversed}",
            finalSize, IsViewportSizedThumb, IsDirectionReversed);
        var slot = LayoutSlot;
        var slotWidth = MathF.Max(0f, finalSize.X);
        var slotHeight = MathF.Max(0f, finalSize.Y);
        Log.Debug("[Track] ArrangeVertical: slotWidth={SlotWidth}, slotHeight={SlotHeight}", slotWidth, slotHeight);

        if (IsViewportSizedThumb)
        {
            var decreaseLength = MathF.Min(slotHeight, ResolveArrangedButtonLength(decreaseButton, slotWidth, isVertical: true));
            var increaseLength = MathF.Min(MathF.Max(0f, slotHeight - decreaseLength), ResolveArrangedButtonLength(increaseButton, slotWidth, isVertical: true));
            Log.Debug("[Track] ArrangeVertical (viewport-sized): decreaseLength={DecreaseLength}, increaseLength={IncreaseLength}", decreaseLength, increaseLength);

            decreaseButton?.Arrange(new LayoutRect(slot.X, slot.Y, slotWidth, decreaseLength));
            increaseButton?.Arrange(new LayoutRect(slot.X, slot.Y + slotHeight - increaseLength, slotWidth, increaseLength));

            _trackRect = CreateCenteredTrackRect(
                new LayoutRect(slot.X, slot.Y + decreaseLength, slotWidth, MathF.Max(0f, slotHeight - decreaseLength - increaseLength)),
                slotWidth,
                MathF.Max(0f, slotHeight - decreaseLength - increaseLength),
                isVertical: true);
            _thumbRect = ComputeThumbRect(_trackRect);
            var trackStartRegionRect = new LayoutRect(_trackRect.X, _trackRect.Y, _trackRect.Width, MathF.Max(0f, _thumbRect.Y - _trackRect.Y));
            var trackEndRegionRect = new LayoutRect(
                _trackRect.X,
                _thumbRect.Y + _thumbRect.Height,
                _trackRect.Width,
                MathF.Max(0f, (_trackRect.Y + _trackRect.Height) - (_thumbRect.Y + _thumbRect.Height)));

            _decreaseRegionRect = IsDirectionReversed ? trackEndRegionRect : trackStartRegionRect;
            _increaseRegionRect = IsDirectionReversed ? trackStartRegionRect : trackEndRegionRect;
            Log.Debug("[Track] ArrangeVertical (viewport-sized): _trackRect={TrackRect}, _thumbRect={ThumbRect}, _decreaseRegionRect={DecreaseRegionRect}, _increaseRegionRect={IncreaseRegionRect}",
                _trackRect, _thumbRect, _decreaseRegionRect, _increaseRegionRect);
            thumb?.Arrange(_thumbRect);
            Log.Debug("[Track] ArrangeVertical (viewport-sized): returning early after viewport-sized layout");
            return;
        }

        Log.Debug("[Track] ArrangeVertical (non-viewport-sized): computing slider thumb rect");
        _trackRect = CreateCenteredTrackRect(slot, slotWidth, slotHeight, isVertical: true);
        _thumbRect = ComputeSliderThumbRect(_trackRect, slotWidth, slotHeight);
        var startRegionRect = new LayoutRect(_trackRect.X, _trackRect.Y, _trackRect.Width, MathF.Max(0f, _thumbRect.Y - _trackRect.Y));
        var endRegionRect = new LayoutRect(
            _trackRect.X,
            _thumbRect.Y + _thumbRect.Height,
            _trackRect.Width,
            MathF.Max(0f, (_trackRect.Y + _trackRect.Height) - (_thumbRect.Y + _thumbRect.Height)));

        var startButtonRect = new LayoutRect(slot.X, startRegionRect.Y, slotWidth, startRegionRect.Height);
        var endButtonRect = new LayoutRect(slot.X, endRegionRect.Y, slotWidth, endRegionRect.Height);
        _decreaseRegionRect = IsDirectionReversed ? endButtonRect : startButtonRect;
        _increaseRegionRect = IsDirectionReversed ? startButtonRect : endButtonRect;
        Log.Debug("[Track] ArrangeVertical (non-viewport-sized): _trackRect={TrackRect}, _thumbRect={ThumbRect}, _decreaseRegionRect={DecreaseRegionRect}, _increaseRegionRect={IncreaseRegionRect}",
            _trackRect, _thumbRect, _decreaseRegionRect, _increaseRegionRect);

        decreaseButton?.Arrange(_decreaseRegionRect);
        increaseButton?.Arrange(_increaseRegionRect);
        thumb?.Arrange(_thumbRect);
        Log.Debug("[Track] ArrangeVertical completed");
    }

    private void ArrangeHorizontal(
        Vector2 finalSize,
        FrameworkElement? decreaseButton,
        FrameworkElement? thumb,
        FrameworkElement? increaseButton)
    {
        Log.Debug("[Track] ArrangeHorizontal entered with finalSize={FinalSize}, IsViewportSizedThumb={IsViewportSizedThumb}, IsDirectionReversed={IsDirectionReversed}",
            finalSize, IsViewportSizedThumb, IsDirectionReversed);
        var slot = LayoutSlot;
        var slotWidth = MathF.Max(0f, finalSize.X);
        var slotHeight = MathF.Max(0f, finalSize.Y);
        Log.Debug("[Track] ArrangeHorizontal: slotWidth={SlotWidth}, slotHeight={SlotHeight}", slotWidth, slotHeight);

        if (IsViewportSizedThumb)
        {
            var decreaseLength = MathF.Min(slotWidth, ResolveArrangedButtonLength(decreaseButton, slotHeight, isVertical: false));
            var increaseLength = MathF.Min(MathF.Max(0f, slotWidth - decreaseLength), ResolveArrangedButtonLength(increaseButton, slotHeight, isVertical: false));
            Log.Debug("[Track] ArrangeHorizontal (viewport-sized): decreaseLength={DecreaseLength}, increaseLength={IncreaseLength}", decreaseLength, increaseLength);

            decreaseButton?.Arrange(new LayoutRect(slot.X, slot.Y, decreaseLength, slotHeight));
            increaseButton?.Arrange(new LayoutRect(slot.X + slotWidth - increaseLength, slot.Y, increaseLength, slotHeight));

            _trackRect = CreateCenteredTrackRect(
                new LayoutRect(slot.X + decreaseLength, slot.Y, MathF.Max(0f, slotWidth - decreaseLength - increaseLength), slotHeight),
                MathF.Max(0f, slotWidth - decreaseLength - increaseLength),
                slotHeight,
                isVertical: false);
            _thumbRect = ComputeThumbRect(_trackRect);
            var trackStartRegionRect = new LayoutRect(_trackRect.X, _trackRect.Y, MathF.Max(0f, _thumbRect.X - _trackRect.X), _trackRect.Height);
            var trackEndRegionRect = new LayoutRect(
                _thumbRect.X + _thumbRect.Width,
                _trackRect.Y,
                MathF.Max(0f, (_trackRect.X + _trackRect.Width) - (_thumbRect.X + _thumbRect.Width)),
                _trackRect.Height);

            _decreaseRegionRect = IsDirectionReversed ? trackEndRegionRect : trackStartRegionRect;
            _increaseRegionRect = IsDirectionReversed ? trackStartRegionRect : trackEndRegionRect;
            Log.Debug("[Track] ArrangeHorizontal (viewport-sized): _trackRect={TrackRect}, _thumbRect={ThumbRect}, _decreaseRegionRect={DecreaseRegionRect}, _increaseRegionRect={IncreaseRegionRect}",
                _trackRect, _thumbRect, _decreaseRegionRect, _increaseRegionRect);
            thumb?.Arrange(_thumbRect);
            Log.Debug("[Track] ArrangeHorizontal (viewport-sized): returning early after viewport-sized layout");
            return;
        }

        Log.Debug("[Track] ArrangeHorizontal (non-viewport-sized): computing slider thumb rect");
        _trackRect = CreateCenteredTrackRect(slot, slotWidth, slotHeight, isVertical: false);
        _thumbRect = ComputeSliderThumbRect(_trackRect, slotWidth, slotHeight);
        var startRegionRect = new LayoutRect(_trackRect.X, _trackRect.Y, MathF.Max(0f, _thumbRect.X - _trackRect.X), _trackRect.Height);
        var endRegionRect = new LayoutRect(
            _thumbRect.X + _thumbRect.Width,
            _trackRect.Y,
            MathF.Max(0f, (_trackRect.X + _trackRect.Width) - (_thumbRect.X + _thumbRect.Width)),
            _trackRect.Height);

        var startButtonRect = new LayoutRect(startRegionRect.X, slot.Y, startRegionRect.Width, slotHeight);
        var endButtonRect = new LayoutRect(endRegionRect.X, slot.Y, endRegionRect.Width, slotHeight);
        _decreaseRegionRect = IsDirectionReversed ? endButtonRect : startButtonRect;
        _increaseRegionRect = IsDirectionReversed ? startButtonRect : endButtonRect;
        Log.Debug("[Track] ArrangeHorizontal (non-viewport-sized): _trackRect={TrackRect}, _thumbRect={ThumbRect}, _decreaseRegionRect={DecreaseRegionRect}, _increaseRegionRect={IncreaseRegionRect}",
            _trackRect, _thumbRect, _decreaseRegionRect, _increaseRegionRect);

        decreaseButton?.Arrange(_decreaseRegionRect);
        increaseButton?.Arrange(_increaseRegionRect);
        thumb?.Arrange(_thumbRect);
        Log.Debug("[Track] ArrangeHorizontal completed");
    }

    private LayoutRect CreateCenteredTrackRect(LayoutRect slot, float slotWidth, float slotHeight, bool isVertical)
    {
        Log.Debug("[Track] CreateCenteredTrackRect entered with slot={Slot}, slotWidth={SlotWidth}, slotHeight={SlotHeight}, isVertical={IsVertical}",
            slot, slotWidth, slotHeight, isVertical);
        if (isVertical)
        {
            var trackWidth = ResolveTrackCrossLength(slotWidth);
            var result = new LayoutRect(slot.X + ((slotWidth - trackWidth) / 2f), slot.Y, trackWidth, slotHeight);
            Log.Debug("[Track] CreateCenteredTrackRect (vertical): trackWidth={TrackWidth}, result={Result}", trackWidth, result);
            return result;
        }

        var trackHeight = ResolveTrackCrossLength(slotHeight);
        var horizontalResult = new LayoutRect(slot.X, slot.Y + ((slotHeight - trackHeight) / 2f), slotWidth, trackHeight);
        Log.Debug("[Track] CreateCenteredTrackRect (horizontal): trackHeight={TrackHeight}, result={Result}", trackHeight, horizontalResult);
        return horizontalResult;
    }

    private float ResolveTrackCrossLength(float slotCrossLength)
    {
        Log.Debug("[Track] ResolveTrackCrossLength entered with slotCrossLength={SlotCrossLength}, TrackThickness={TrackThickness}", slotCrossLength, TrackThickness);
        if (TrackThickness <= 0f || float.IsNaN(TrackThickness))
        {
            var result = MathF.Max(0f, slotCrossLength);
            Log.Debug("[Track] ResolveTrackCrossLength: TrackThickness invalid, returning slotCrossLength clamped to >= 0, result={Result}", result);
            return result;
        }

        var clampedResult = MathF.Min(MathF.Max(0f, slotCrossLength), TrackThickness);
        Log.Debug("[Track] ResolveTrackCrossLength: returning min(max(0, slotCrossLength), TrackThickness)={Result}", clampedResult);
        return clampedResult;
    }

    private void ResolveParts(out FrameworkElement? decreaseButton, out FrameworkElement? thumb, out FrameworkElement? increaseButton)
    {
        Log.Debug("[Track] ResolveParts entered, Children.Count={ChildCount}", Children.Count);
        decreaseButton = null;
        thumb = null;
        increaseButton = null;

        for (var i = 0; i < Children.Count; i++)
        {
            if (Children[i] is not FrameworkElement child)
            {
                Log.Debug("[Track] ResolveParts: child[{Index}] is not FrameworkElement, skipping", i);
                continue;
            }

            var partRole = GetPartRole(child);
            Log.Debug("[Track] ResolveParts: child[{Index}] has PartRole={PartRole}", i, partRole);
            switch (partRole)
            {
                case TrackPartRole.DecreaseButton when decreaseButton == null:
                    decreaseButton = child;
                    Log.Debug("[Track] ResolveParts: assigned child[{Index}] as decreaseButton", i);
                    break;
                case TrackPartRole.Thumb when thumb == null:
                    thumb = child;
                    Log.Debug("[Track] ResolveParts: assigned child[{Index}] as thumb", i);
                    break;
                case TrackPartRole.IncreaseButton when increaseButton == null:
                    increaseButton = child;
                    Log.Debug("[Track] ResolveParts: assigned child[{Index}] as increaseButton", i);
                    break;
            }
        }

        Log.Debug("[Track] ResolveParts completed: decreaseButton={DecreaseButtonFound}, thumb={ThumbFound}, increaseButton={IncreaseButtonFound}",
            decreaseButton != null, thumb != null, increaseButton != null);
    }

    private static void MeasurePart(FrameworkElement? element, Vector2 availableSize)
    {
        if (element == null)
        {
            Log.Debug("[Track] MeasurePart: element is null, skipping");
            return;
        }
        Log.Debug("[Track] MeasurePart: measuring element with availableSize={AvailableSize}", availableSize);
        element.Measure(availableSize);
    }

    private static float GetCrossDesiredSize(FrameworkElement? element, bool isVertical)
    {
        if (element == null)
        {
            Log.Debug("[Track] GetCrossDesiredSize: element is null, returning 0");
            return 0f;
        }

        var result = isVertical ? element.DesiredSize.X : element.DesiredSize.Y;
        Log.Debug("[Track] GetCrossDesiredSize: isVertical={IsVertical}, result={Result}", isVertical, result);
        return result;
    }

    private static float ResolveDesiredButtonLength(FrameworkElement? element, float crossAxisLength, bool isVertical)
    {
        if (element == null)
        {
            Log.Debug("[Track] ResolveDesiredButtonLength: element is null, returning 0");
            return 0f;
        }

        var result = isVertical
            ? MathF.Max(crossAxisLength, element.DesiredSize.Y)
            : MathF.Max(crossAxisLength, element.DesiredSize.X);
        Log.Debug("[Track] ResolveDesiredButtonLength: isVertical={IsVertical}, crossAxisLength={CrossAxisLength}, element.DesiredSize={DesiredSize}, result={Result}",
            isVertical, crossAxisLength, element.DesiredSize, result);
        return result;
    }

    private static float ResolveArrangedButtonLength(FrameworkElement? element, float crossAxisLength, bool isVertical)
    {
        if (element == null)
        {
            Log.Debug("[Track] ResolveArrangedButtonLength: element is null, returning 0");
            return 0f;
        }

        Log.Debug("[Track] ResolveArrangedButtonLength: isVertical={IsVertical}, crossAxisLength={CrossAxisLength}, HeightProperty source={HeightSource}, WidthProperty source={WidthSource}",
            isVertical, crossAxisLength,
            element.GetValueSource(FrameworkElement.HeightProperty),
            element.GetValueSource(FrameworkElement.WidthProperty));

        if (isVertical &&
            element.GetValueSource(FrameworkElement.HeightProperty) != DependencyPropertyValueSource.Default &&
            float.IsFinite(element.Height) &&
            element.Height > 0f)
        {
            var result = element.Height;
            Log.Debug("[Track] ResolveArrangedButtonLength (vertical): using explicit Height={Height}", result);
            return result;
        }

        if (!isVertical &&
            element.GetValueSource(FrameworkElement.WidthProperty) != DependencyPropertyValueSource.Default &&
            float.IsFinite(element.Width) &&
            element.Width > 0f)
        {
            var result = element.Width;
            Log.Debug("[Track] ResolveArrangedButtonLength (horizontal): using explicit Width={Width}", result);
            return result;
        }

        var desiredResult = ResolveDesiredButtonLength(element, crossAxisLength, isVertical);
        Log.Debug("[Track] ResolveArrangedButtonLength: falling back to ResolveDesiredButtonLength, result={Result}", desiredResult);
        return desiredResult;
    }

    private float ResolveThumbAxisLength()
    {
        var result = IsViewportSizedThumb
            ? ThumbMinLength
            : MathF.Max(ThumbMinLength, ThumbLength > 0f ? ThumbLength : ThumbMinLength);
        Log.Debug("[Track] ResolveThumbAxisLength: IsViewportSizedThumb={IsViewportSizedThumb}, ThumbLength={ThumbLength}, ThumbMinLength={ThumbMinLength}, result={Result}",
            IsViewportSizedThumb, ThumbLength, ThumbMinLength, result);
        return result;
    }

    private LayoutRect ComputeThumbRect(LayoutRect trackRect)
    {
        Log.Debug("[Track] ComputeThumbRect entered with trackRect={TrackRect}, Value={Value}, Minimum={Minimum}, IsDirectionReversed={IsDirectionReversed}",
            trackRect, Value, Minimum, IsDirectionReversed);
        if (trackRect.Width <= 0f || trackRect.Height <= 0f)
        {
            var result = new LayoutRect(trackRect.X, trackRect.Y, 0f, 0f);
            Log.Debug("[Track] ComputeThumbRect: trackRect has zero dimensions, returning zero rect={Result}", result);
            return result;
        }

        var trackLength = Orientation == Orientation.Vertical ? trackRect.Height : trackRect.Width;
        var thumbAxisLength = ResolveThumbAxisLength(trackLength);
        var maxTravel = MathF.Max(0f, trackLength - thumbAxisLength);
        var scrollableRange = GetScrollableRange();
        var normalized = scrollableRange <= ValueEpsilon ? 0f : (ClampValue(Value) - Minimum) / scrollableRange;
        var travelFraction = IsDirectionReversed ? 1f - normalized : normalized;
        var thumbTravel = maxTravel * MathF.Max(0f, MathF.Min(1f, travelFraction));
        Log.Debug("[Track] ComputeThumbRect: trackLength={TrackLength}, thumbAxisLength={ThumbAxisLength}, maxTravel={MaxTravel}, normalized={Normalized}, travelFraction={TravelFraction}, thumbTravel={ThumbTravel}",
            trackLength, thumbAxisLength, maxTravel, normalized, travelFraction, thumbTravel);

        if (Orientation == Orientation.Vertical)
        {
            var result = new LayoutRect(trackRect.X, trackRect.Y + thumbTravel, trackRect.Width, thumbAxisLength);
            Log.Debug("[Track] ComputeThumbRect (vertical): result={Result}", result);
            return result;
        }

        var horizontalResult = new LayoutRect(trackRect.X + thumbTravel, trackRect.Y, thumbAxisLength, trackRect.Height);
        Log.Debug("[Track] ComputeThumbRect (horizontal): result={Result}", horizontalResult);
        return horizontalResult;
    }

    private float ResolveThumbAxisLength(float trackLength)
    {
        Log.Debug("[Track] ResolveThumbAxisLength (with trackLength) entered with trackLength={TrackLength}, IsViewportSizedThumb={IsViewportSizedThumb}, ThumbLength={ThumbLength}, ThumbMinLength={ThumbMinLength}",
            trackLength, IsViewportSizedThumb, ThumbLength, ThumbMinLength);
        if (!IsViewportSizedThumb)
        {
            var explicitLength = ThumbLength > 0f ? ThumbLength : ThumbMinLength;
            var result = MathF.Min(trackLength, MathF.Max(ThumbMinLength, explicitLength));
            Log.Debug("[Track] ResolveThumbAxisLength (!IsViewportSizedThumb): explicitLength={ExplicitLength}, result={Result}", explicitLength, result);
            return result;
        }

        var extent = MathF.Max(0f, Maximum - Minimum);
        Log.Debug("[Track] ResolveThumbAxisLength (viewport-sized): extent={Extent}", extent);
        if (extent <= ValueEpsilon)
        {
            var result = trackLength;
            Log.Debug("[Track] ResolveThumbAxisLength (viewport-sized): extent <= ValueEpsilon, returning trackLength={Result}", result);
            return result;
        }

        var viewport = MathF.Max(0f, ViewportSize);
        var ratio = viewport > 0f
            ? MathF.Max(MinimumThumbRatio, MathF.Min(1f, viewport / MathF.Max(viewport, extent)))
            : FallbackThumbRatio;
        var resultLength = MathF.Min(trackLength, MathF.Max(ThumbMinLength, trackLength * ratio));
        Log.Debug("[Track] ResolveThumbAxisLength (viewport-sized): viewport={Viewport}, ratio={Ratio}, result={Result}", viewport, ratio, resultLength);
        return resultLength;
    }

    private LayoutRect ComputeSliderThumbRect(LayoutRect trackRect, float slotWidth, float slotHeight)
    {
        Log.Debug("[Track] ComputeSliderThumbRect entered with trackRect={TrackRect}, slotWidth={SlotWidth}, slotHeight={SlotHeight}, Value={Value}, Minimum={Minimum}, IsDirectionReversed={IsDirectionReversed}",
            trackRect, slotWidth, slotHeight, Value, Minimum, IsDirectionReversed);
        if (trackRect.Width <= 0f || trackRect.Height <= 0f)
        {
            var result = new LayoutRect(trackRect.X, trackRect.Y, 0f, 0f);
            Log.Debug("[Track] ComputeSliderThumbRect: trackRect has zero dimensions, returning zero rect={Result}", result);
            return result;
        }

        var trackLength = Orientation == Orientation.Vertical ? trackRect.Height : trackRect.Width;
        var thumbAxisLength = ResolveThumbAxisLength(trackLength);
        var thumbCrossLength = ResolveSliderThumbCrossLength(Orientation == Orientation.Vertical ? slotWidth : slotHeight);
        var maxTravel = MathF.Max(0f, trackLength - thumbAxisLength);
        var scrollableRange = GetScrollableRange();
        var normalized = scrollableRange <= ValueEpsilon ? 0f : (ClampValue(Value) - Minimum) / scrollableRange;
        var travelFraction = IsDirectionReversed ? 1f - normalized : normalized;
        var thumbTravel = maxTravel * MathF.Max(0f, MathF.Min(1f, travelFraction));
        Log.Debug("[Track] ComputeSliderThumbRect: trackLength={TrackLength}, thumbAxisLength={ThumbAxisLength}, thumbCrossLength={ThumbCrossLength}, maxTravel={MaxTravel}, normalized={Normalized}, travelFraction={TravelFraction}, thumbTravel={ThumbTravel}",
            trackLength, thumbAxisLength, thumbCrossLength, maxTravel, normalized, travelFraction, thumbTravel);

        if (Orientation == Orientation.Vertical)
        {
            var result = new LayoutRect(
                trackRect.X + ((trackRect.Width - thumbCrossLength) / 2f),
                trackRect.Y + thumbTravel,
                thumbCrossLength,
                thumbAxisLength);
            Log.Debug("[Track] ComputeSliderThumbRect (vertical): result={Result}", result);
            return result;
        }

        var horizontalResult = new LayoutRect(
            trackRect.X + thumbTravel,
            trackRect.Y + ((trackRect.Height - thumbCrossLength) / 2f),
            thumbAxisLength,
            thumbCrossLength);
        Log.Debug("[Track] ComputeSliderThumbRect (horizontal): result={Result}", horizontalResult);
        return horizontalResult;
    }

    private float ResolveSliderThumbCrossLength(float availableCrossLength)
    {
        var explicitLength = ThumbLength > 0f ? ThumbLength : ThumbMinLength;
        var desiredLength = MathF.Max(ThumbMinLength, explicitLength);
        Log.Debug("[Track] ResolveSliderThumbCrossLength: explicitLength={ExplicitLength}, desiredLength={DesiredLength}, availableCrossLength={AvailableCrossLength}",
            explicitLength, desiredLength, availableCrossLength);
        if (availableCrossLength <= 0f)
        {
            Log.Debug("[Track] ResolveSliderThumbCrossLength: availableCrossLength <= 0, returning desiredLength={Result}", desiredLength);
            return desiredLength;
        }

        var result = MathF.Min(availableCrossLength, desiredLength);
        Log.Debug("[Track] ResolveSliderThumbCrossLength: returning min(availableCrossLength, desiredLength)={Result}", result);
        return result;
    }

    private float GetScrollableRange()
    {
        var extent = MathF.Max(0f, Maximum - Minimum);
        var result = IsViewportSizedThumb
            ? MathF.Max(0f, extent - MathF.Max(0f, ViewportSize))
            : extent;
        Log.Debug("[Track] GetScrollableRange: extent={Extent}, ViewportSize={ViewportSize}, IsViewportSizedThumb={IsViewportSizedThumb}, result={Result}",
            extent, ViewportSize, IsViewportSizedThumb, result);
        return result;
    }

    private float ClampValue(float value)
    {
        var maxValue = Minimum + GetScrollableRange();
        Log.Debug("[Track] ClampValue: value={Value}, initial maxValue={MaxValue}", value, maxValue);
        if (maxValue < Minimum)
        {
            maxValue = Minimum;
            Log.Debug("[Track] ClampValue: maxValue < Minimum, clamping maxValue to Minimum={MaxValue}", maxValue);
        }

        var result = MathF.Max(Minimum, MathF.Min(maxValue, value));
        Log.Debug("[Track] ClampValue: returning {Result}", result);
        return result;
    }

    private float GetAxisLength(LayoutRect rect)
    {
        var result = Orientation == Orientation.Vertical ? rect.Height : rect.Width;
        Log.Debug("[Track] GetAxisLength: Orientation={Orientation}, rect={Rect}, result={Result}", Orientation, rect, result);
        return result;
    }

    private void DrawBorder(SpriteBatch spriteBatch, LayoutRect rect)
    {
        var border = BorderThickness;
        Log.Debug("[Track] DrawBorder entered with rect={Rect}, border={Border}", rect, border);
        if (border.Left > 0f)
        {
            Log.Debug("[Track] DrawBorder: drawing left border, thickness={Thickness}", border.Left);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(rect.X, rect.Y, border.Left, rect.Height), BorderBrush, Opacity);
        }

        if (border.Right > 0f)
        {
            Log.Debug("[Track] DrawBorder: drawing right border, thickness={Thickness}", border.Right);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(rect.X + rect.Width - border.Right, rect.Y, border.Right, rect.Height), BorderBrush, Opacity);
        }

        if (border.Top > 0f)
        {
            Log.Debug("[Track] DrawBorder: drawing top border, thickness={Thickness}", border.Top);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(rect.X, rect.Y, rect.Width, border.Top), BorderBrush, Opacity);
        }

        if (border.Bottom > 0f)
        {
            Log.Debug("[Track] DrawBorder: drawing bottom border, thickness={Thickness}", border.Bottom);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(rect.X, rect.Y + rect.Height - border.Bottom, rect.Width, border.Bottom), BorderBrush, Opacity);
        }

        Log.Debug("[Track] DrawBorder completed");
    }

    private static bool ContainsPoint(LayoutRect rect, Vector2 point)
    {
        var result = rect.Width > 0f &&
               rect.Height > 0f &&
               point.X >= rect.X &&
               point.X <= rect.X + rect.Width &&
               point.Y >= rect.Y &&
               point.Y <= rect.Y + rect.Height;
        Log.Debug("[Track] ContainsPoint: rect={Rect}, point={Point}, result={Result}", rect, point, result);
        return result;
    }
}
