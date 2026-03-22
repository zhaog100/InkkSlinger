using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

[TemplatePart("PART_Track", typeof(Track))]
[TemplatePart("PART_Thumb", typeof(Thumb))]
[TemplatePart("PART_LineUpButton", typeof(RepeatButton))]
[TemplatePart("PART_LineDownButton", typeof(RepeatButton))]
public class ScrollBar : RangeBase
{
    private const float ValueEpsilon = 0.01f;
    private static readonly Lazy<Style> DefaultScrollBarStyle = new(BuildDefaultScrollBarStyle);
    private static readonly Serilog.ILogger Log = Logger.GetFor<ScrollBar>();
    private Track? _track;
    private Thumb? _thumb;
    private RepeatButton? _lineUpButton;
    private RepeatButton? _lineDownButton;
    private float _thumbDragOriginTravel;
    private float _thumbDragAccumulatedDelta;

    public new static readonly RoutedEvent ValueChangedEvent = RangeBase.ValueChangedEvent;

    public new static readonly DependencyProperty MinimumProperty = RangeBase.MinimumProperty;

    public new static readonly DependencyProperty MaximumProperty = RangeBase.MaximumProperty;

    public new static readonly DependencyProperty ValueProperty = RangeBase.ValueProperty;

    public new static readonly DependencyProperty SmallChangeProperty = RangeBase.SmallChangeProperty;

    public new static readonly DependencyProperty LargeChangeProperty = RangeBase.LargeChangeProperty;

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(ScrollBar),
            new FrameworkPropertyMetadata(
                Orientation.Vertical,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is ScrollBar scrollBar)
                    {
                        scrollBar.SyncTrackState();
                        scrollBar.UpdateDefaultLineButtonText();
                    }
                }));

    public static readonly DependencyProperty ViewportSizeProperty =
        DependencyProperty.Register(
            nameof(ViewportSize),
            typeof(float),
            typeof(ScrollBar),
            new FrameworkPropertyMetadata(
                0f,
                FrameworkPropertyMetadataOptions.AffectsArrange,
                propertyChangedCallback: static (dependencyObject, _) =>
                {
                    if (dependencyObject is ScrollBar scrollBar)
                    {
                        scrollBar.SetValue(ValueProperty, scrollBar.Value);
                        scrollBar.SyncTrackState();
                    }
                },
                coerceValueCallback: static (_, value) => value is float numeric && float.IsFinite(numeric) && numeric >= 0f ? numeric : 0f));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(ScrollBar),
            new FrameworkPropertyMetadata(new Color(42, 42, 42)));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(ScrollBar),
            new FrameworkPropertyMetadata(new Color(112, 112, 112)));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(ScrollBar),
            new FrameworkPropertyMetadata(Color.Transparent));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(Thickness),
            typeof(ScrollBar),
            new FrameworkPropertyMetadata(Thickness.Empty));

    static ScrollBar()
    {
        Log.Debug("[ScrollBar] Static constructor initializing");
        MinimumProperty.OverrideMetadata(
            typeof(ScrollBar),
            CreateDerivedMetadata(MinimumProperty, 0f, FrameworkPropertyMetadataOptions.AffectsArrange));
        MaximumProperty.OverrideMetadata(
            typeof(ScrollBar),
            CreateDerivedMetadata(MaximumProperty, 0f, FrameworkPropertyMetadataOptions.AffectsArrange));
        ValueProperty.OverrideMetadata(
            typeof(ScrollBar),
            CreateDerivedMetadata(ValueProperty, 0f, FrameworkPropertyMetadataOptions.None));
        SmallChangeProperty.OverrideMetadata(
            typeof(ScrollBar),
            CreateDerivedMetadata(SmallChangeProperty, 16f, FrameworkPropertyMetadataOptions.None));
        LargeChangeProperty.OverrideMetadata(
            typeof(ScrollBar),
            CreateDerivedMetadata(LargeChangeProperty, 32f, FrameworkPropertyMetadataOptions.None));
        Log.Debug("[ScrollBar] Static constructor completed");
    }

    public ScrollBar()
    {
        Log.Debug("[ScrollBar] Constructor initializing");
        Focusable = false;
        Log.Debug("[ScrollBar] Constructor completed");
    }

    public Orientation Orientation
    {
        get
        {
            var value = GetValue<Orientation>(OrientationProperty);
            Log.Debug("[ScrollBar] Orientation getter returning {Orientation}", value);
            return value;
        }
        set
        {
            Log.Debug("[ScrollBar] Orientation setter called with {Orientation}", value);
            SetValue(OrientationProperty, value);
        }
    }

    public float ViewportSize
    {
        get
        {
            var value = GetValue<float>(ViewportSizeProperty);
            Log.Debug("[ScrollBar] ViewportSize getter returning {ViewportSize}", value);
            return value;
        }
        set
        {
            Log.Debug("[ScrollBar] ViewportSize setter called with {ViewportSize}", value);
            SetValue(ViewportSizeProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[ScrollBar] Background getter returning {Background}", value);
            return value;
        }
        set
        {
            Log.Debug("[ScrollBar] Background setter called with {Background}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[ScrollBar] Foreground getter returning {Foreground}", value);
            return value;
        }
        set
        {
            Log.Debug("[ScrollBar] Foreground setter called with {Foreground}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[ScrollBar] BorderBrush getter returning {BorderBrush}", value);
            return value;
        }
        set
        {
            Log.Debug("[ScrollBar] BorderBrush setter called with {BorderBrush}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new Thickness BorderThickness
    {
        get
        {
            var value = GetValue<Thickness>(BorderThicknessProperty);
            Log.Debug("[ScrollBar] BorderThickness getter returning {BorderThickness}", value);
            return value;
        }
        set
        {
            Log.Debug("[ScrollBar] BorderThickness setter called with {BorderThickness}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public override void OnApplyTemplate()
    {
        Log.Debug("[ScrollBar] OnApplyTemplate entry");
        DetachTemplatePartHandlers();
        base.OnApplyTemplate();

        _track = GetTemplateChild("PART_Track") as Track;
        _thumb = GetTemplateChild("PART_Thumb") as Thumb;
        _lineUpButton = GetTemplateChild("PART_LineUpButton") as RepeatButton;
        _lineDownButton = GetTemplateChild("PART_LineDownButton") as RepeatButton;

        Log.Debug("[ScrollBar] OnApplyTemplate template parts acquired: _track={TrackNull}, _thumb={ThumbNull}, _lineUpButton={LineUpButtonNull}, _lineDownButton={LineDownButtonNull}",
            _track == null, _thumb == null, _lineUpButton == null, _lineDownButton == null);

        if (_track == null || _thumb == null || _lineUpButton == null || _lineDownButton == null)
        {
            Log.Warning("[ScrollBar] OnApplyTemplate early return: required template parts missing");
            return;
        }

        EnsureTrackDescendant(_thumb, "PART_Thumb");
        EnsureTrackDescendant(_lineUpButton, "PART_LineUpButton");
        EnsureTrackDescendant(_lineDownButton, "PART_LineDownButton");

        Track.SetPartRole(_lineUpButton, TrackPartRole.DecreaseButton);
        Track.SetPartRole(_thumb, TrackPartRole.Thumb);
        Track.SetPartRole(_lineDownButton, TrackPartRole.IncreaseButton);
        Panel.SetZIndex(_thumb, 1);

        _track.AddHandler<MouseRoutedEventArgs>(UIElement.MouseDownEvent, OnTrackMouseDown);
        _thumb.DragStarted += OnThumbDragStarted;
        _thumb.DragDelta += OnThumbDragDelta;
        _thumb.DragCompleted += OnThumbDragCompleted;
        _lineUpButton.Click += OnLineUpButtonClick;
        _lineDownButton.Click += OnLineDownButtonClick;

        Log.Debug("[ScrollBar] OnApplyTemplate handlers attached");

        UpdateDefaultLineButtonText();
        SyncTrackState();

        Log.Debug("[ScrollBar] OnApplyTemplate completed");
    }

    protected override Style? GetFallbackStyle()
    {
        Log.Debug("[ScrollBar] GetFallbackStyle entry");
        var result = DefaultScrollBarStyle.Value;
        Log.Debug("[ScrollBar] GetFallbackStyle returning style");
        return result;
    }

    internal LayoutRect GetThumbRectForInput()
    {
        Log.Debug("[ScrollBar] GetThumbRectForInput entry");
        var result = _track?.GetThumbRect() ?? LayoutSlot;
        Log.Debug("[ScrollBar] GetThumbRectForInput returning {ThumbRect}, track={TrackNull}", result, _track == null);
        return result;
    }

    protected override void OnMinimumChanged(float oldMinimum, float newMinimum)
    {
        Log.Debug("[ScrollBar] OnMinimumChanged entry: oldMinimum={OldMinimum}, newMinimum={NewMinimum}", oldMinimum, newMinimum);
        base.OnMinimumChanged(oldMinimum, newMinimum);
        SyncTrackState();
        Log.Debug("[ScrollBar] OnMinimumChanged completed");
    }

    protected override void OnMaximumChanged(float oldMaximum, float newMaximum)
    {
        Log.Debug("[ScrollBar] OnMaximumChanged entry: oldMaximum={OldMaximum}, newMaximum={NewMaximum}", oldMaximum, newMaximum);
        base.OnMaximumChanged(oldMaximum, newMaximum);
        SyncTrackState();
        Log.Debug("[ScrollBar] OnMaximumChanged completed");
    }

    protected override void OnValueChanged(float oldValue, float newValue)
    {
        Log.Debug("[ScrollBar] OnValueChanged entry: oldValue={OldValue}, newValue={NewValue}", oldValue, newValue);
        base.OnValueChanged(oldValue, newValue);
        SyncTrackState();
        Log.Debug("[ScrollBar] OnValueChanged completed");
    }

    protected override float CoerceValueCore(float value)
    {
        Log.Debug("[ScrollBar] CoerceValueCore entry: value={Value}", value);
        var maxValue = Minimum + GetScrollableRange();
        Log.Debug("[ScrollBar] CoerceValueCore computed maxValue={MaxValue}, Minimum={Minimum}, scrollableRange={ScrollableRange}",
            maxValue, Minimum, GetScrollableRange());

        if (maxValue < Minimum)
        {
            Log.Warning("[ScrollBar] CoerceValueCore clamping maxValue from {OldMaxValue} to Minimum={Minimum}", maxValue, Minimum);
            maxValue = Minimum;
        }

        var result = MathF.Max(Minimum, MathF.Min(maxValue, value));
        Log.Debug("[ScrollBar] CoerceValueCore returning {Result}, clamped between min={Min} and max={Max}", result, Minimum, maxValue);
        return result;
    }

    private void OnLineUpButtonClick(object? sender, RoutedSimpleEventArgs args)
    {
        Log.Debug("[ScrollBar] OnLineUpButtonClick entry: sender={Sender}, args={Args}", sender, args);
        _ = sender;
        var oldValue = Value;
        Value -= ResolveSmallChange();
        Log.Information("[ScrollBar] OnLineUpButtonClick: line up by smallChange={SmallChange}, oldValue={OldValue}, newValue={NewValue}",
            ResolveSmallChange(), oldValue, Value);
        args.Handled = true;
    }

    private void OnLineDownButtonClick(object? sender, RoutedSimpleEventArgs args)
    {
        Log.Debug("[ScrollBar] OnLineDownButtonClick entry: sender={Sender}, args={Args}", sender, args);
        _ = sender;
        var oldValue = Value;
        Value += ResolveSmallChange();
        Log.Information("[ScrollBar] OnLineDownButtonClick: line down by smallChange={SmallChange}, oldValue={OldValue}, newValue={NewValue}",
            ResolveSmallChange(), oldValue, Value);
        args.Handled = true;
    }

    private void OnTrackMouseDown(object? sender, MouseRoutedEventArgs args)
    {
        Log.Debug("[ScrollBar] OnTrackMouseDown entry: sender={Sender}, args={Args}", sender, args);
        _ = sender;

        if (!IsEnabled || args.Button != MouseButton.Left || _track == null)
        {
            Log.Debug("[ScrollBar] OnTrackMouseDown early return: IsEnabled={IsEnabled}, Button={Button}, TrackNull={TrackNull}",
                IsEnabled, args.Button, _track == null);
            return;
        }

        if (IsSameOrDescendantOf(args.OriginalSource, _thumb) ||
            IsSameOrDescendantOf(args.OriginalSource, _lineUpButton) ||
            IsSameOrDescendantOf(args.OriginalSource, _lineDownButton))
        {
            Log.Debug("[ScrollBar] OnTrackMouseDown early return: click originated on thumb or line buttons");
            return;
        }

        if (_track.HitTestDecreaseRegion(args.Position))
        {
            var oldValue = Value;
            Value -= ResolveLargeChange();
            Log.Information("[ScrollBar] OnTrackMouseDown: decrease region clicked, largeChange={LargeChange}, oldValue={OldValue}, newValue={NewValue}",
                ResolveLargeChange(), oldValue, Value);
            args.Handled = true;
        }
        else if (_track.HitTestIncreaseRegion(args.Position))
        {
            var oldValue = Value;
            Value += ResolveLargeChange();
            Log.Information("[ScrollBar] OnTrackMouseDown: increase region clicked, largeChange={LargeChange}, oldValue={OldValue}, newValue={NewValue}",
                ResolveLargeChange(), oldValue, Value);
            args.Handled = true;
        }
        else
        {
            Log.Debug("[ScrollBar] OnTrackMouseDown: click did not hit decrease or increase region");
        }
    }

    private void OnThumbDragStarted(object? sender, DragStartedEventArgs args)
    {
        Log.Debug("[ScrollBar] OnThumbDragStarted entry: sender={Sender}, args={Args}", sender, args);
        _ = sender;
        _thumbDragOriginTravel = _track?.GetThumbTravel() ?? 0f;
        _thumbDragAccumulatedDelta = 0f;
        Log.Information("[ScrollBar] OnThumbDragStarted: thumb drag began, originTravel={OriginTravel}", _thumbDragOriginTravel);
        args.Handled = true;
    }

    private void OnThumbDragDelta(object? sender, DragDeltaEventArgs args)
    {
        Log.Debug("[ScrollBar] OnThumbDragDelta entry: sender={Sender}, args={Args}", sender, args);
        _ = sender;

        if (_track == null)
        {
            Log.Warning("[ScrollBar] OnThumbDragDelta early return: _track is null");
            return;
        }

        _thumbDragAccumulatedDelta += Orientation == Orientation.Vertical
            ? args.VerticalChange
            : args.HorizontalChange;
        Log.Debug("[ScrollBar] OnThumbDragDelta: orientation={Orientation}, accumulatedDelta={AccumulatedDelta}, change={Change}",
            Orientation, _thumbDragAccumulatedDelta, Orientation == Orientation.Vertical ? args.VerticalChange : args.HorizontalChange);

        var oldValue = Value;
        Value = _track.GetValueFromThumbTravel(_thumbDragOriginTravel + _thumbDragAccumulatedDelta);
        Log.Debug("[ScrollBar] OnThumbDragDelta: oldValue={OldValue}, newValue={NewValue}", oldValue, Value);
        args.Handled = true;
    }

    private void OnThumbDragCompleted(object? sender, DragCompletedEventArgs args)
    {
        Log.Debug("[ScrollBar] OnThumbDragCompleted entry: sender={Sender}, args={Args}", sender, args);
        _ = sender;
        _thumbDragOriginTravel = 0f;
        _thumbDragAccumulatedDelta = 0f;
        Log.Information("[ScrollBar] OnThumbDragCompleted: thumb drag completed");
        args.Handled = true;
    }

    private void SyncTrackState()
    {
        Log.Debug("[ScrollBar] SyncTrackState entry");
        if (_track == null)
        {
            Log.Warning("[ScrollBar] SyncTrackState early return: _track is null");
            return;
        }

        var coercedValue = CoerceValueCore(Value);
        Log.Debug("[ScrollBar] SyncTrackState: coercedValue={CoercedValue}, Value={Value}, areClose={AreClose}",
            coercedValue, Value, AreClose(Value, coercedValue));

        if (!AreClose(Value, coercedValue))
        {
            Log.Debug("[ScrollBar] SyncTrackState: setting coerced value");
            SetValue(ValueProperty, coercedValue);
        }

        Log.Debug("[ScrollBar] SyncTrackState: setting track properties - Orientation={Orientation}, Minimum={Minimum}, Maximum={Maximum}, Value={Value}, ViewportSize={ViewportSize}",
            Orientation, Minimum, Maximum, coercedValue, ViewportSize);

        SetIfChanged(Track.OrientationProperty, _track, Orientation);
        SetIfChanged(Track.MinimumProperty, _track, Minimum);
        SetIfChanged(Track.MaximumProperty, _track, Maximum);
        SetIfChanged(Track.ValueProperty, _track, coercedValue);
        SetIfChanged(Track.ViewportSizeProperty, _track, ViewportSize);
        RefreshTrackLayoutIfPossible();

        Log.Debug("[ScrollBar] SyncTrackState completed");
    }

    private void UpdateDefaultLineButtonText()
    {
        Log.Debug("[ScrollBar] UpdateDefaultLineButtonText entry: Orientation={Orientation}", Orientation);
        UpdateLineButtonText(_lineUpButton, Orientation == Orientation.Vertical ? "^" : "<");
        UpdateLineButtonText(_lineDownButton, Orientation == Orientation.Vertical ? "v" : ">");
        Log.Debug("[ScrollBar] UpdateDefaultLineButtonText completed");
    }

    private static void UpdateLineButtonText(RepeatButton? button, string nextText)
    {
        Log.Debug("[ScrollBar] UpdateLineButtonText entry: button={ButtonNull}, nextText={NextText}", button == null, nextText);

        if (button == null)
        {
            Log.Debug("[ScrollBar] UpdateLineButtonText early return: button is null");
            return;
        }

        var currentText = Label.ExtractAutomationText(button.Content);
        Log.Debug("[ScrollBar] UpdateLineButtonText: currentText={CurrentText}", currentText);

        if (!string.IsNullOrEmpty(currentText) &&
            currentText is not "^" and not "v" and not "<" and not ">")
        {
            Log.Debug("[ScrollBar] UpdateLineButtonText early return: currentText is not default arrow");
            return;
        }

        if (currentText == nextText)
        {
            Log.Debug("[ScrollBar] UpdateLineButtonText early return: currentText equals nextText, no update needed");
            return;
        }

        button.Content = nextText;
        Log.Information("[ScrollBar] UpdateLineButtonText: button text updated from {OldText} to {NewText}", currentText, nextText);
    }

    private float GetScrollableRange()
    {
        var extent = MathF.Max(0f, Maximum - Minimum);
        var result = MathF.Max(0f, extent - MathF.Max(0f, ViewportSize));
        Log.Debug("[ScrollBar] GetScrollableRange: extent={Extent}, ViewportSize={ViewportSize}, result={Result}",
            extent, ViewportSize, result);
        return result;
    }

    private float ResolveSmallChange()
    {
        var result = MathF.Max(ValueEpsilon, SmallChange);
        Log.Debug("[ScrollBar] ResolveSmallChange: SmallChange={SmallChange}, ValueEpsilon={ValueEpsilon}, result={Result}",
            SmallChange, ValueEpsilon, result);
        return result;
    }

    private float ResolveLargeChange()
    {
        var result = MathF.Max(ValueEpsilon, LargeChange);
        Log.Debug("[ScrollBar] ResolveLargeChange: LargeChange={LargeChange}, ValueEpsilon={ValueEpsilon}, result={Result}",
            LargeChange, ValueEpsilon, result);
        return result;
    }

    private void DetachTemplatePartHandlers()
    {
        Log.Debug("[ScrollBar] DetachTemplatePartHandlers entry");

        if (_track != null)
        {
            Log.Debug("[ScrollBar] DetachTemplatePartHandlers: detaching track MouseDown handler");
            _track.RemoveHandler<MouseRoutedEventArgs>(UIElement.MouseDownEvent, OnTrackMouseDown);
        }

        if (_thumb != null)
        {
            Log.Debug("[ScrollBar] DetachTemplatePartHandlers: detaching thumb handlers");
            _thumb.DragStarted -= OnThumbDragStarted;
            _thumb.DragDelta -= OnThumbDragDelta;
            _thumb.DragCompleted -= OnThumbDragCompleted;
        }

        if (_lineUpButton != null)
        {
            Log.Debug("[ScrollBar] DetachTemplatePartHandlers: detaching lineUpButton click handler");
            _lineUpButton.Click -= OnLineUpButtonClick;
        }

        if (_lineDownButton != null)
        {
            Log.Debug("[ScrollBar] DetachTemplatePartHandlers: detaching lineDownButton click handler");
            _lineDownButton.Click -= OnLineDownButtonClick;
        }

        Log.Debug("[ScrollBar] DetachTemplatePartHandlers completed");
    }

    private void EnsureTrackDescendant(UIElement element, string partName)
    {
        Log.Debug("[ScrollBar] EnsureTrackDescendant entry: element={ElementNull}, partName={PartName}",
            element == null, partName);

        if (IsSameOrDescendantOf(element, _track))
        {
            Log.Debug("[ScrollBar] EnsureTrackDescendant: element is same or descendant of track");
            return;
        }

        Log.Error("[ScrollBar] EnsureTrackDescendant: template part '{PartName}' for 'ScrollBar' must be within 'Track' part 'PART_Track'",
            partName);
        throw new InvalidOperationException(
            $"Template part '{partName}' for '{nameof(ScrollBar)}' must be within '{nameof(Track)}' part 'PART_Track'.");
    }

    private static bool IsSameOrDescendantOf(UIElement? element, UIElement? ancestor)
    {
        Log.Debug("[ScrollBar] IsSameOrDescendantOf entry: element={ElementNull}, ancestor={AncestorNull}",
            element == null, ancestor == null);

        if (element == null || ancestor == null)
        {
            Log.Debug("[ScrollBar] IsSameOrDescendantOf returning false: element or ancestor is null");
            return false;
        }

        var iterations = 0;
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            iterations++;
            Log.Debug("[ScrollBar] IsSameOrDescendantOf iteration {Iteration}: current={CurrentNull}",
                iterations, current == null);

            if (ReferenceEquals(current, ancestor))
            {
                Log.Debug("[ScrollBar] IsSameOrDescendantOf returning true after {Iterations} iterations", iterations);
                return true;
            }
        }

        Log.Debug("[ScrollBar] IsSameOrDescendantOf returning false after {Iterations} iterations", iterations);
        return false;
    }

    private static void SetIfChanged<T>(DependencyProperty property, DependencyObject target, T value)
    {
        Log.Debug("[ScrollBar] SetIfChanged entry: property={Property}, target={Target}, value={Value}",
            property.Name, target.GetType().Name, value);

        if (Equals(target.GetValue(property), value))
        {
            Log.Debug("[ScrollBar] SetIfChanged: value unchanged, skipping set");
            return;
        }

        target.SetValue(property, value);
        Log.Debug("[ScrollBar] SetIfChanged: value changed, set was applied");
    }

    private void RefreshTrackLayoutIfPossible()
    {
        Log.Debug("[ScrollBar] RefreshTrackLayoutIfPossible entry");

        if (_track is not FrameworkElement track)
        {
            Log.Debug("[ScrollBar] RefreshTrackLayoutIfPossible early return: _track is not FrameworkElement");
            return;
        }

        var slot = track.LayoutSlot;
        Log.Debug("[ScrollBar] RefreshTrackLayoutIfPossible: slot.Width={Width}, slot.Height={Height}",
            slot.Width, slot.Height);

        if (slot.Width <= 0f || slot.Height <= 0f)
        {
            Log.Debug("[ScrollBar] RefreshTrackLayoutIfPossible early return: slot has zero or negative dimensions");
            return;
        }

        Log.Debug("[ScrollBar] RefreshTrackLayoutIfPossible: track.NeedsMeasure={NeedsMeasure}, track.NeedsArrange={NeedsArrange}",
            track.NeedsMeasure, track.NeedsArrange);

        if (!track.NeedsMeasure && !track.NeedsArrange)
        {
            Log.Debug("[ScrollBar] RefreshTrackLayoutIfPossible early return: track does not need measure or arrange");
            return;
        }

        track.Arrange(slot);
        Log.Information("[ScrollBar] RefreshTrackLayoutIfPossible: track.Arrange called");
    }

    private static Style BuildDefaultScrollBarStyle()
    {
        Log.Debug("[ScrollBar] BuildDefaultScrollBarStyle entry");
        var style = new Style(typeof(ScrollBar));
        style.Setters.Add(new Setter(TemplateProperty, BuildDefaultScrollBarTemplate()));
        Log.Debug("[ScrollBar] BuildDefaultScrollBarStyle completed");
        return style;
    }

    private static ControlTemplate BuildDefaultScrollBarTemplate()
    {
        Log.Debug("[ScrollBar] BuildDefaultScrollBarTemplate entry");
        var template = new ControlTemplate(static owner =>
        {
            var scrollBar = (ScrollBar)owner;
            Log.Debug("[ScrollBar] BuildDefaultScrollBarTemplate: creating template for ScrollBar");

            var track = new Track
            {
                Name = "PART_Track"
            };

            var lineUpButton = CreateDefaultLineButton(
                "PART_LineUpButton",
                scrollBar.Orientation == Orientation.Vertical ? "^" : "<");
            var thumb = new Thumb
            {
                Name = "PART_Thumb"
            };
            var lineDownButton = CreateDefaultLineButton(
                "PART_LineDownButton",
                scrollBar.Orientation == Orientation.Vertical ? "v" : ">");

            Log.Debug("[ScrollBar] BuildDefaultScrollBarTemplate: created track and buttons");

            Track.SetPartRole(lineUpButton, TrackPartRole.DecreaseButton);
            Track.SetPartRole(thumb, TrackPartRole.Thumb);
            Track.SetPartRole(lineDownButton, TrackPartRole.IncreaseButton);

            track.AddChild(lineUpButton);
            track.AddChild(thumb);
            track.AddChild(lineDownButton);

            Log.Debug("[ScrollBar] BuildDefaultScrollBarTemplate: track children added");
            return track;
        })
        {
            TargetType = typeof(ScrollBar)
        };

        template.BindTemplate("PART_Track", Panel.BackgroundProperty, BackgroundProperty);
        template.BindTemplate("PART_Track", Track.BorderBrushProperty, BorderBrushProperty);
        template.BindTemplate("PART_Track", Track.BorderThicknessProperty, BorderThicknessProperty);
        template.BindTemplate("PART_Thumb", Thumb.BackgroundProperty, ForegroundProperty);
        template.BindTemplate("PART_Thumb", Thumb.BorderBrushProperty, BorderBrushProperty);
        template.BindTemplate("PART_LineUpButton", Button.ForegroundProperty, ForegroundProperty);
        template.BindTemplate("PART_LineDownButton", Button.ForegroundProperty, ForegroundProperty);

        Log.Debug("[ScrollBar] BuildDefaultScrollBarTemplate: template bindings configured");
        Log.Debug("[ScrollBar] BuildDefaultScrollBarTemplate completed");
        return template;
    }

    private static RepeatButton CreateDefaultLineButton(string name, string text)
    {
        Log.Debug("[ScrollBar] CreateDefaultLineButton entry: name={Name}, text={Text}", name, text);
        var result = new RepeatButton
        {
            Name = name,
            Content = text,
            FontSize = 8f,
            Padding = Thickness.Empty,
            BorderThickness = 0f,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            VerticalContentAlignment = VerticalAlignment.Center
        };
        Log.Debug("[ScrollBar] CreateDefaultLineButton completed: created RepeatButton with Name={Name}", name);
        return result;
    }
}
