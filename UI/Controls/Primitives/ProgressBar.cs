using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ProgressBar : RangeBase, IUiRootUpdateParticipant
{
    private const float LayoutComparisonEpsilon = 0.0001f;

    private static readonly Serilog.ILogger Log = Logger.GetFor<ProgressBar>();

    public new static readonly DependencyProperty MinimumProperty = RangeBase.MinimumProperty;

    public new static readonly DependencyProperty MaximumProperty = RangeBase.MaximumProperty;

    public new static readonly DependencyProperty ValueProperty = RangeBase.ValueProperty;

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(ProgressBar),
            new FrameworkPropertyMetadata(
                Orientation.Horizontal,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsIndeterminateProperty =
        DependencyProperty.Register(
            nameof(IsIndeterminate),
            typeof(bool),
            typeof(ProgressBar),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(ProgressBar),
            new FrameworkPropertyMetadata(new Color(24, 24, 24), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(ProgressBar),
            new FrameworkPropertyMetadata(new Color(72, 146, 210), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(ProgressBar),
            new FrameworkPropertyMetadata(new Color(98, 98, 98), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(ProgressBar),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float thickness && thickness >= 0f ? thickness : 0f));

    private float _indeterminatePhase;
    private FrameworkElement? _track;
    private FrameworkElement? _indicator;
    private FrameworkElement? _glowRect;

    static ProgressBar()
    {
        Log.Debug("[ProgressBar] Static constructor starting");
        MinimumProperty.OverrideMetadata(
            typeof(ProgressBar),
            CreateDerivedMetadata(MinimumProperty, 0f, FrameworkPropertyMetadataOptions.AffectsRender));
        MaximumProperty.OverrideMetadata(
            typeof(ProgressBar),
            CreateDerivedMetadata(MaximumProperty, 100f, FrameworkPropertyMetadataOptions.AffectsRender));
        ValueProperty.OverrideMetadata(
            typeof(ProgressBar),
            CreateDerivedMetadata(ValueProperty, 0f, FrameworkPropertyMetadataOptions.AffectsRender));
        Log.Debug("[ProgressBar] Static constructor completed, Minimum=0, Maximum=100, Value=0");
    }

    public ProgressBar()
    {
        Log.Debug("[ProgressBar] Constructor starting");
        IsHitTestVisible = false;
        Log.Debug("[ProgressBar] Constructor completed, IsHitTestVisible=false");
    }

    public Orientation Orientation
    {
        get
        {
            var value = GetValue<Orientation>(OrientationProperty);
            Log.Debug("[ProgressBar] Orientation getter returning {Orientation}", value);
            return value;
        }
        set
        {
            Log.Debug("[ProgressBar] Orientation setter called with {Orientation}", value);
            SetValue(OrientationProperty, value);
        }
    }

    public bool IsIndeterminate
    {
        get
        {
            var value = GetValue<bool>(IsIndeterminateProperty);
            Log.Debug("[ProgressBar] IsIndeterminate getter returning {IsIndeterminate}", value);
            return value;
        }
        set
        {
            Log.Debug("[ProgressBar] IsIndeterminate setter called with {IsIndeterminate}", value);
            SetValue(IsIndeterminateProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[ProgressBar] Background getter returning {Background}", value);
            return value;
        }
        set
        {
            Log.Debug("[ProgressBar] Background setter called with {Background}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[ProgressBar] Foreground getter returning {Foreground}", value);
            return value;
        }
        set
        {
            Log.Debug("[ProgressBar] Foreground setter called with {Foreground}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[ProgressBar] BorderBrush getter returning {BorderBrush}", value);
            return value;
        }
        set
        {
            Log.Debug("[ProgressBar] BorderBrush setter called with {BorderBrush}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get
        {
            var value = GetValue<float>(BorderThicknessProperty);
            Log.Debug("[ProgressBar] BorderThickness getter returning {BorderThickness}", value);
            return value;
        }
        set
        {
            Log.Debug("[ProgressBar] BorderThickness setter called with {BorderThickness}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ProgressBar] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[ProgressBar] MeasureOverride base returned desired={Desired}", desired);

        if (HasTemplateRoot)
        {
            Log.Debug("[ProgressBar] MeasureOverride early exit - HasTemplateRoot=true, returning {Desired}", desired);
            return desired;
        }

        if (Orientation == Orientation.Horizontal)
        {
            desired.X = MathF.Max(desired.X, 120f);
            desired.Y = MathF.Max(desired.Y, 18f);
            Log.Debug("[ProgressBar] MeasureOverride horizontal layout, adjusted desired={Desired}", desired);
        }
        else
        {
            desired.X = MathF.Max(desired.X, 18f);
            desired.Y = MathF.Max(desired.Y, 120f);
            Log.Debug("[ProgressBar] MeasureOverride vertical layout, adjusted desired={Desired}", desired);
        }

        Log.Debug("[ProgressBar] MeasureOverride exiting with {Desired}", desired);
        return desired;
    }

    public override void Update(GameTime gameTime)
    {
        Log.Debug("[ProgressBar] Update entered with gameTime={GameTime}", gameTime.TotalGameTime);
        base.Update(gameTime);
        Log.Debug("[ProgressBar] Update calling UpdateIndeterminateState");
        UpdateIndeterminateState(gameTime);
        Log.Debug("[ProgressBar] Update completed");
    }

    public override void OnApplyTemplate()
    {
        Log.Debug("[ProgressBar] OnApplyTemplate entered");
        base.OnApplyTemplate();

        _track = GetTemplateChild("PART_Track") as FrameworkElement;
        _indicator = GetTemplateChild("PART_Indicator") as FrameworkElement;
        _glowRect = GetTemplateChild("PART_GlowRect") as FrameworkElement;
        Log.Debug("[ProgressBar] OnApplyTemplate template children - Track={TrackFound}, Indicator={IndicatorFound}, GlowRect={GlowRectFound}",
            _track != null, _indicator != null, _glowRect != null);

        PrepareTemplatePartForDirectLayout(_indicator);
        PrepareTemplatePartForDirectLayout(_glowRect);

        UpdateVisualStates();
        SyncTemplateParts();
        Log.Debug("[ProgressBar] OnApplyTemplate completed");
    }

    bool IUiRootUpdateParticipant.IsFrameUpdateActive => IsIndeterminate;

    void IUiRootUpdateParticipant.UpdateFromUiRoot(GameTime gameTime)
    {
        Log.Debug("[ProgressBar] UpdateFromUiRoot entered with gameTime={GameTime}", gameTime.TotalGameTime);
        RecordUpdateCallFromUiRoot();
        UpdateIndeterminateState(gameTime);
        Log.Debug("[ProgressBar] UpdateFromUiRoot completed");
    }

    private void UpdateIndeterminateState(GameTime gameTime)
    {
        Log.Debug("[ProgressBar] UpdateIndeterminateState entered with IsIndeterminate={IsIndeterminate}, _indeterminatePhase={Phase}",
            IsIndeterminate, _indeterminatePhase);

        if (!IsIndeterminate)
        {
            if (_indeterminatePhase != 0f)
            {
                Log.Debug("[ProgressBar] UpdateIndeterminateState resetting phase from {OldPhase} to 0", _indeterminatePhase);
                _indeterminatePhase = 0f;
                SyncTemplateParts();
            }
            else
            {
                Log.Debug("[ProgressBar] UpdateIndeterminateState early exit - not indeterminate and phase already 0");
            }

            return;
        }

        var deltaSeconds = (float)gameTime.ElapsedGameTime.TotalSeconds;
        Log.Debug("[ProgressBar] UpdateIndeterminateState deltaSeconds={DeltaSeconds}", deltaSeconds);

        if (deltaSeconds <= 0f)
        {
            Log.Debug("[ProgressBar] UpdateIndeterminateState early exit - deltaSeconds <= 0");
            return;
        }

        _indeterminatePhase += deltaSeconds * 0.9f;
        Log.Debug("[ProgressBar] UpdateIndeterminateState incremented phase to {Phase}", _indeterminatePhase);

        if (_indeterminatePhase > 1f)
        {
            var oldPhase = _indeterminatePhase;
            _indeterminatePhase -= MathF.Floor(_indeterminatePhase);
            Log.Debug("[ProgressBar] UpdateIndeterminateState phase wrapped from {OldPhase} to {NewPhase}", oldPhase, _indeterminatePhase);
        }

        SyncTemplateParts();
        Log.Debug("[ProgressBar] UpdateIndeterminateState completed");
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[ProgressBar] OnRender entered");
        base.OnRender(spriteBatch);

        if (CanUseTemplateParts())
        {
            Log.Debug("[ProgressBar] OnRender early exit - using template parts");
            return;
        }

        var slot = LayoutSlot;
        var border = BorderThickness;
        Log.Debug("[ProgressBar] OnRender slot={Slot}, border={Border}", slot, border);

        var inner = new LayoutRect(
            slot.X + border,
            slot.Y + border,
            MathF.Max(0f, slot.Width - (border * 2f)),
            MathF.Max(0f, slot.Height - (border * 2f)));
        Log.Debug("[ProgressBar] OnRender inner rect={Inner}", inner);

        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);

        if (border > 0f)
        {
            UiDrawing.DrawRectStroke(spriteBatch, slot, border, BorderBrush, Opacity);
        }

        if (inner.Width <= 0f || inner.Height <= 0f)
        {
            Log.Debug("[ProgressBar] OnRender early exit - inner dimensions non-positive inner={Inner}", inner);
            return;
        }

        if (IsIndeterminate)
        {
            Log.Debug("[ProgressBar] OnRender drawing indeterminate fill");
            DrawIndeterminateFill(spriteBatch, inner);
            return;
        }

        var normalized = GetNormalizedValue();
        Log.Debug("[ProgressBar] OnRender normalized={Normalized}", normalized);

        if (normalized <= 0f)
        {
            Log.Debug("[ProgressBar] OnRender early exit - normalized <= 0");
            return;
        }

        if (Orientation == Orientation.Horizontal)
        {
            var width = inner.Width * normalized;
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(inner.X, inner.Y, width, inner.Height),
                Foreground,
                Opacity);
            Log.Debug("[ProgressBar] OnRender drew horizontal fill width={Width}", width);
            return;
        }

        var height = inner.Height * normalized;
        UiDrawing.DrawFilledRect(
            spriteBatch,
            new LayoutRect(inner.X, inner.Y + (inner.Height - height), inner.Width, height),
            Foreground,
            Opacity);
        Log.Debug("[ProgressBar] OnRender drew vertical fill height={Height}", height);
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ProgressBar] ArrangeOverride entered with finalSize={FinalSize}", finalSize);
        var arranged = base.ArrangeOverride(finalSize);
        Log.Debug("[ProgressBar] ArrangeOverride base returned {Arranged}", arranged);
        SyncTemplateParts();
        Log.Debug("[ProgressBar] ArrangeOverride completed with {Arranged}", arranged);
        return arranged;
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[ProgressBar] OnDependencyPropertyChanged entered - Property={Property}, OldValue={OldValue}, NewValue={NewValue}",
            args.Property.Name, args.OldValue, args.NewValue);
        base.OnDependencyPropertyChanged(args);

        if (args.Property == IsIndeterminateProperty ||
            args.Property == OrientationProperty ||
            args.Property == Validation.HasErrorProperty ||
            args.Property == Control.IsFocusedProperty)
        {
            Log.Debug("[ProgressBar] OnDependencyPropertyChanged calling UpdateVisualStates for property {Property}", args.Property.Name);
            UpdateVisualStates();
        }

        if (args.Property == IsIndeterminateProperty ||
            args.Property == OrientationProperty ||
            args.Property == ValueProperty ||
            args.Property == MinimumProperty ||
            args.Property == MaximumProperty)
        {
            Log.Debug("[ProgressBar] OnDependencyPropertyChanged calling SyncTemplateParts for property {Property}", args.Property.Name);
            SyncTemplateParts();
        }

        Log.Debug("[ProgressBar] OnDependencyPropertyChanged completed");
    }

    protected override void OnMinimumChanged(float oldMinimum, float newMinimum)
    {
        Log.Debug("[ProgressBar] OnMinimumChanged entered - OldMinimum={OldMinimum}, NewMinimum={NewMinimum}", oldMinimum, newMinimum);
        base.OnMinimumChanged(oldMinimum, newMinimum);
        SyncTemplateParts();
        Log.Debug("[ProgressBar] OnMinimumChanged completed");
    }

    protected override void OnMaximumChanged(float oldMaximum, float newMaximum)
    {
        Log.Debug("[ProgressBar] OnMaximumChanged entered - OldMaximum={OldMaximum}, NewMaximum={NewMaximum}", oldMaximum, newMaximum);
        base.OnMaximumChanged(oldMaximum, newMaximum);
        SyncTemplateParts();
        Log.Debug("[ProgressBar] OnMaximumChanged completed");
    }

    protected override void OnValueChanged(float oldValue, float newValue)
    {
        Log.Debug("[ProgressBar] OnValueChanged entered - OldValue={OldValue}, NewValue={NewValue}", oldValue, newValue);
        base.OnValueChanged(oldValue, newValue);
        SyncTemplateParts();
        Log.Debug("[ProgressBar] OnValueChanged completed");
    }

    private void DrawIndeterminateFill(SpriteBatch spriteBatch, LayoutRect inner)
    {
        Log.Debug("[ProgressBar] DrawIndeterminateFill entered - Orientation={Orientation}, inner={Inner}, _indeterminatePhase={Phase}",
            Orientation, inner, _indeterminatePhase);
        const float chunkRatio = 0.32f;

        if (Orientation == Orientation.Horizontal)
        {
            var segment = MathF.Max(6f, inner.Width * chunkRatio);
            var travel = inner.Width + segment;
            var start = inner.X + (_indeterminatePhase * travel) - segment;
            var end = start + segment;
            var visibleStart = MathF.Max(inner.X, start);
            var visibleEnd = MathF.Min(inner.X + inner.Width, end);
            var visibleWidth = MathF.Max(0f, visibleEnd - visibleStart);
            Log.Debug("[ProgressBar] DrawIndeterminateFill horizontal - segment={Segment}, travel={Travel}, start={Start}, end={End}, visibleWidth={VisibleWidth}",
                segment, travel, start, end, visibleWidth);

            if (visibleWidth > 0f)
            {
                UiDrawing.DrawFilledRect(
                    spriteBatch,
                    new LayoutRect(visibleStart, inner.Y, visibleWidth, inner.Height),
                    Foreground,
                    Opacity);
                Log.Debug("[ProgressBar] DrawIndeterminateFill drew horizontal rect at {X},{Y} width={Width}", visibleStart, inner.Y, visibleWidth);
            }

            return;
        }

        var segmentHeight = MathF.Max(6f, inner.Height * chunkRatio);
        var travelHeight = inner.Height + segmentHeight;
        var endY = inner.Y + inner.Height - (_indeterminatePhase * travelHeight) + segmentHeight;
        var startY = endY - segmentHeight;
        var visibleStartY = MathF.Max(inner.Y, startY);
        var visibleEndY = MathF.Min(inner.Y + inner.Height, endY);
        var visibleHeight = MathF.Max(0f, visibleEndY - visibleStartY);
        Log.Debug("[ProgressBar] DrawIndeterminateFill vertical - segmentHeight={SegmentHeight}, travelHeight={TravelHeight}, startY={StartY}, endY={EndY}, visibleHeight={VisibleHeight}",
            segmentHeight, travelHeight, startY, endY, visibleHeight);

        if (visibleHeight > 0f)
        {
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(inner.X, visibleStartY, inner.Width, visibleHeight),
                Foreground,
                Opacity);
            Log.Debug("[ProgressBar] DrawIndeterminateFill drew vertical rect at {X},{Y} height={Height}", inner.X, visibleStartY, visibleHeight);
        }
    }

    private float GetNormalizedValue()
    {
        var range = Maximum - Minimum;
        Log.Debug("[ProgressBar] GetNormalizedValue - Range={Range}, Minimum={Minimum}, Maximum={Maximum}, Value={Value}",
            range, Minimum, Maximum, Value);

        if (range <= 0f)
        {
            Log.Debug("[ProgressBar] GetNormalizedValue early exit - range <= 0, returning 0");
            return 0f;
        }

        var normalized = (Value - Minimum) / range;
        var result = MathF.Max(0f, MathF.Min(1f, normalized));
        Log.Debug("[ProgressBar] GetNormalizedValue returning {Result}", result);
        return result;
    }

    private bool CanUseTemplateParts()
    {
        var result = HasTemplateRoot && _track != null && _indicator != null;
        Log.Debug("[ProgressBar] CanUseTemplateParts returning {Result} (HasTemplateRoot={HasTemplateRoot}, Track={TrackNull}, Indicator={IndicatorNull})",
            result, HasTemplateRoot, _track == null, _indicator == null);
        return result;
    }

    private void UpdateVisualStates()
    {
        Log.Debug("[ProgressBar] UpdateVisualStates entered");
        _ = VisualStateManager.GoToState(this, IsIndeterminate ? "Indeterminate" : "Determinate");
        Log.Debug("[ProgressBar] UpdateVisualStates transitioned to {State}", IsIndeterminate ? "Indeterminate" : "Determinate");

        var validationState = Validation.GetHasError(this)
            ? (IsFocused ? "InvalidFocused" : "InvalidUnfocused")
            : "Valid";
        Log.Debug("[ProgressBar] UpdateVisualStates validation state={ValidationState}", validationState);
        _ = VisualStateManager.GoToState(this, validationState);
        Log.Debug("[ProgressBar] UpdateVisualStates completed");
    }

    private void SyncTemplateParts()
    {
        Log.Debug("[ProgressBar] SyncTemplateParts entered");

        if (!CanUseTemplateParts() || _track == null || _indicator == null)
        {
            Log.Debug("[ProgressBar] SyncTemplateParts early exit - template parts not available or not yet applied");
            return;
        }

        var trackWidth = _track.ActualWidth;
        var trackHeight = _track.ActualHeight;
        Log.Debug("[ProgressBar] SyncTemplateParts track dimensions - Width={Width}, Height={Height}", trackWidth, trackHeight);

        if (trackWidth <= 0f || trackHeight <= 0f)
        {
            Log.Debug("[ProgressBar] SyncTemplateParts early exit - track dimensions non-positive");
            return;
        }

        if (IsIndeterminate)
        {
            Log.Debug("[ProgressBar] SyncTemplateParts calling SyncIndeterminateTemplateParts");
            SyncIndeterminateTemplateParts(trackWidth, trackHeight);
            return;
        }

        Log.Debug("[ProgressBar] SyncTemplateParts calling SyncDeterminateTemplateParts");
        SyncDeterminateTemplateParts(trackWidth, trackHeight);
        Log.Debug("[ProgressBar] SyncTemplateParts completed");
    }

    private void SyncDeterminateTemplateParts(float trackWidth, float trackHeight)
    {
        Log.Debug("[ProgressBar] SyncDeterminateTemplateParts entered - trackWidth={TrackWidth}, trackHeight={TrackHeight}, Orientation={Orientation}",
            trackWidth, trackHeight, Orientation);
        var normalized = GetNormalizedValue();
        Log.Debug("[ProgressBar] SyncDeterminateTemplateParts normalized={Normalized}", normalized);

        if (Orientation == Orientation.Horizontal)
        {
            SetElementRect(_track!, _indicator!, 0f, 0f, trackWidth * normalized, trackHeight);
            SetElementRect(_track, _glowRect, 0f, 0f, 0f, trackHeight);
            Log.Debug("[ProgressBar] SyncDeterminateTemplateParts horizontal fill - width={Width}", trackWidth * normalized);
            return;
        }

        var fillHeight = trackHeight * normalized;
        SetElementRect(_track!, _indicator!, 0f, trackHeight - fillHeight, trackWidth, fillHeight);
        SetElementRect(_track, _glowRect, 0f, 0f, trackWidth, 0f);
        Log.Debug("[ProgressBar] SyncDeterminateTemplateParts vertical fill - height={Height}", fillHeight);
    }

    private void SyncIndeterminateTemplateParts(float trackWidth, float trackHeight)
    {
        Log.Debug("[ProgressBar] SyncIndeterminateTemplateParts entered - trackWidth={TrackWidth}, trackHeight={TrackHeight}, Orientation={Orientation}",
            trackWidth, trackHeight, Orientation);
        const float chunkRatio = 0.32f;
        const float glowRatio = 0.42f;

        if (Orientation == Orientation.Horizontal)
        {
            var segmentWidth = MathF.Max(6f, trackWidth * chunkRatio);
            var travel = trackWidth + segmentWidth;
            var startX = (_indeterminatePhase * travel) - segmentWidth;
            var endX = startX + segmentWidth;
            var visibleStartX = MathF.Max(0f, startX);
            var visibleEndX = MathF.Min(trackWidth, endX);
            Log.Debug("[ProgressBar] SyncIndeterminateTemplateParts horizontal - segmentWidth={SegmentWidth}, travel={Travel}, startX={StartX}, endX={EndX}",
                segmentWidth, travel, startX, endX);
            SetElementRect(_track!, _indicator!, visibleStartX, 0f, MathF.Max(0f, visibleEndX - visibleStartX), trackHeight);

            var glowWidth = MathF.Max(4f, segmentWidth * glowRatio);
            var glowX = startX + ((segmentWidth - glowWidth) / 2f);
            var glowEndX = glowX + glowWidth;
            var visibleGlowStartX = MathF.Max(0f, glowX);
            var visibleGlowEndX = MathF.Min(trackWidth, glowEndX);
            Log.Debug("[ProgressBar] SyncIndeterminateTemplateParts horizontal glow - glowWidth={GlowWidth}, glowX={GlowX}", glowWidth, glowX);
            SetElementRect(_track, _glowRect, visibleGlowStartX, 0f, MathF.Max(0f, visibleGlowEndX - visibleGlowStartX), trackHeight);
            return;
        }

        var segmentHeight = MathF.Max(6f, trackHeight * chunkRatio);
        var travelHeight = trackHeight + segmentHeight;
        var startY = trackHeight - (_indeterminatePhase * travelHeight);
        var endY = startY + segmentHeight;
        var visibleStartY = MathF.Max(0f, startY);
        var visibleEndY = MathF.Min(trackHeight, endY);
        Log.Debug("[ProgressBar] SyncIndeterminateTemplateParts vertical - segmentHeight={SegmentHeight}, travelHeight={TravelHeight}, startY={StartY}, endY={EndY}",
            segmentHeight, travelHeight, startY, endY);
        SetElementRect(_track!, _indicator!, 0f, visibleStartY, trackWidth, MathF.Max(0f, visibleEndY - visibleStartY));

        var glowHeight = MathF.Max(4f, segmentHeight * glowRatio);
        var glowY = startY + ((segmentHeight - glowHeight) / 2f);
        var glowEndY = glowY + glowHeight;
        var visibleGlowStartY = MathF.Max(0f, glowY);
        var visibleGlowEndY = MathF.Min(trackHeight, glowEndY);
        Log.Debug("[ProgressBar] SyncIndeterminateTemplateParts vertical glow - glowHeight={GlowHeight}, glowY={GlowY}", glowHeight, glowY);
        SetElementRect(_track, _glowRect, 0f, visibleGlowStartY, trackWidth, MathF.Max(0f, visibleGlowEndY - visibleGlowStartY));
    }

    private static void SetElementRect(FrameworkElement? track, FrameworkElement? element, float x, float y, float width, float height)
    {
        Log.Debug("[ProgressBar] SetElementRect called - track={TrackNull}, element={ElementNull}, x={X}, y={Y}, width={Width}, height={Height}",
            track == null, element == null, x, y, width, height);

        if (track == null || element == null)
        {
            Log.Debug("[ProgressBar] SetElementRect early exit - track or element is null");
            return;
        }

        var coercedWidth = MathF.Max(0f, width);
        var coercedHeight = MathF.Max(0f, height);
        var targetRect = new LayoutRect(
            track.LayoutSlot.X + x,
            track.LayoutSlot.Y + y,
            coercedWidth,
            coercedHeight);
        Log.Debug("[ProgressBar] SetElementRect targetRect={TargetRect}", targetRect);

        if (LayoutRectsClose(element.LayoutSlot, targetRect))
        {
            Log.Debug("[ProgressBar] SetElementRect early exit - element layout unchanged");
            return;
        }

        element.Arrange(targetRect);
        element.InvalidateVisual();
        Log.Debug("[ProgressBar] SetElementRect arranged element to {TargetRect}", targetRect);
    }

    private static void PrepareTemplatePartForDirectLayout(FrameworkElement? element)
    {
        Log.Debug("[ProgressBar] PrepareTemplatePartForDirectLayout called - element={ElementNull}", element == null);

        if (element == null)
        {
            Log.Debug("[ProgressBar] PrepareTemplatePartForDirectLayout early exit - element is null");
            return;
        }

        if (element.HorizontalAlignment != HorizontalAlignment.Stretch)
        {
            Log.Debug("[ProgressBar] PrepareTemplatePartForDirectLayout setting HorizontalAlignment=Stretch (was {Old})", element.HorizontalAlignment);
            element.HorizontalAlignment = HorizontalAlignment.Stretch;
        }

        if (element.VerticalAlignment != VerticalAlignment.Stretch)
        {
            Log.Debug("[ProgressBar] PrepareTemplatePartForDirectLayout setting VerticalAlignment=Stretch (was {Old})", element.VerticalAlignment);
            element.VerticalAlignment = VerticalAlignment.Stretch;
        }

        if (!ThicknessesClose(element.Margin, default))
        {
            Log.Debug("[ProgressBar] PrepareTemplatePartForDirectLayout resetting Margin to default (was {OldMargin})", element.Margin);
            element.Margin = default;
        }

        if (!float.IsNaN(element.Width))
        {
            Log.Debug("[ProgressBar] PrepareTemplatePartForDirectLayout setting Width=NaN (was {OldWidth})", element.Width);
            element.Width = float.NaN;
        }

        if (!float.IsNaN(element.Height))
        {
            Log.Debug("[ProgressBar] PrepareTemplatePartForDirectLayout setting Height=NaN (was {OldHeight})", element.Height);
            element.Height = float.NaN;
        }
    }

    private static bool LayoutRectsClose(LayoutRect left, LayoutRect right)
    {
        var result = AreCloseForLayout(left.X, right.X) &&
               AreCloseForLayout(left.Y, right.Y) &&
               AreCloseForLayout(left.Width, right.Width) &&
               AreCloseForLayout(left.Height, right.Height);
        Log.Debug("[ProgressBar] LayoutRectsClose left={Left}, right={Right}, result={Result}", left, right, result);
        return result;
    }

    private static bool ThicknessesClose(Thickness left, Thickness right)
    {
        var result = AreCloseForLayout(left.Left, right.Left) &&
               AreCloseForLayout(left.Top, right.Top) &&
               AreCloseForLayout(left.Right, right.Right) &&
               AreCloseForLayout(left.Bottom, right.Bottom);
        Log.Debug("[ProgressBar] ThicknessesClose left={Left}, right={Right}, result={Result}", left, right, result);
        return result;
    }

    private static bool AreCloseForLayout(float left, float right)
    {
        if (float.IsNaN(left) && float.IsNaN(right))
        {
            return true;
        }

        if (float.IsNaN(left) || float.IsNaN(right))
        {
            return false;
        }

        return MathF.Abs(left - right) <= LayoutComparisonEpsilon;
    }

}
