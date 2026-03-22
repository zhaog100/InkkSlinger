using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class TickBar : FrameworkElement
{
    private const float DefaultTickLength = 4f;
    private const float DefaultThickness = 6f;
    private const float ValueEpsilon = 0.0001f;

    private static readonly Serilog.ILogger Log = Logger.GetFor<TickBar>();

    public static readonly DependencyProperty PlacementProperty =
        DependencyProperty.Register(
            nameof(Placement),
            typeof(TickBarPlacement),
            typeof(TickBar),
            new FrameworkPropertyMetadata(TickBarPlacement.Bottom, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(float),
            typeof(TickBar),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(float),
            typeof(TickBar),
            new FrameworkPropertyMetadata(10f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TickFrequencyProperty =
        DependencyProperty.Register(
            nameof(TickFrequency),
            typeof(float),
            typeof(TickBar),
            new FrameworkPropertyMetadata(1f, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ReservedSpaceProperty =
        DependencyProperty.Register(
            nameof(ReservedSpace),
            typeof(float),
            typeof(TickBar),
            new FrameworkPropertyMetadata(0f, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsDirectionReversedProperty =
        DependencyProperty.Register(
            nameof(IsDirectionReversed),
            typeof(bool),
            typeof(TickBar),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty FillProperty =
        DependencyProperty.Register(
            nameof(Fill),
            typeof(Color),
            typeof(TickBar),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty TicksProperty =
        DependencyProperty.Register(
            nameof(Ticks),
            typeof(DoubleCollection),
            typeof(TickBar),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender,
                static (dependencyObject, args) =>
                {
                    if (dependencyObject is TickBar tickBar)
                    {
                        tickBar.OnTicksCollectionChanged(args.OldValue as DoubleCollection, args.NewValue as DoubleCollection);
                    }
                }));

    public TickBarPlacement Placement
    {
        get => GetValue<TickBarPlacement>(PlacementProperty);
        set => SetValue(PlacementProperty, value);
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

    public float TickFrequency
    {
        get => GetValue<float>(TickFrequencyProperty);
        set => SetValue(TickFrequencyProperty, value);
    }

    public float ReservedSpace
    {
        get => GetValue<float>(ReservedSpaceProperty);
        set => SetValue(ReservedSpaceProperty, value);
    }

    public bool IsDirectionReversed
    {
        get => GetValue<bool>(IsDirectionReversedProperty);
        set => SetValue(IsDirectionReversedProperty, value);
    }

    public Color Fill
    {
        get => GetValue<Color>(FillProperty);
        set => SetValue(FillProperty, value);
    }

    public DoubleCollection Ticks
    {
        get => GetValue<DoubleCollection>(TicksProperty) ?? [];
        set => SetValue(TicksProperty, value);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[TickBar] MeasureOverride called with availableSize={AvailableSize}", availableSize);

        _ = availableSize;
        var result = Placement is TickBarPlacement.Top or TickBarPlacement.Bottom
            ? new Vector2(MathF.Max(ReservedSpace + 16f, 16f), DefaultThickness)
            : new Vector2(DefaultThickness, MathF.Max(ReservedSpace + 16f, 16f));

        Log.Debug("[TickBar] MeasureOverride returning result={Result}, Placement={Placement}, ReservedSpace={ReservedSpace}", result, Placement, ReservedSpace);
        return result;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[TickBar] OnRender called");

        base.OnRender(spriteBatch);

        if (!IsVisible)
        {
            Log.Debug("[TickBar] OnRender early return: IsVisible={IsVisible}", IsVisible);
            return;
        }

        if (Fill.A == 0)
        {
            Log.Debug("[TickBar] OnRender early return: Fill.A={FillA}", Fill.A);
            return;
        }

        var tickCount = 0;
        foreach (var value in EnumerateTickValues())
        {
            Log.Debug("[TickBar] OnRender drawing tick value={Value}, count={TickCount}", value, ++tickCount);
            DrawTick(spriteBatch, value);
        }

        Log.Information("[TickBar] OnRender completed, totalTicksDrawn={TickCount}", tickCount);
    }

    private void OnTicksCollectionChanged(DoubleCollection? oldTicks, DoubleCollection? newTicks)
    {
        Log.Debug("[TickBar] OnTicksCollectionChanged called with oldTicks={OldTicksCount}, newTicks={NewTicksCount}",
            oldTicks?.Count ?? -1, newTicks?.Count ?? -1);

        if (oldTicks != null)
        {
            Log.Debug("[TickBar] Unsubscribing from oldTicks Changed event");
            oldTicks.Changed -= OnTickValuesChanged;
        }

        if (newTicks != null)
        {
            Log.Debug("[TickBar] Subscribing to newTicks Changed event");
            newTicks.Changed += OnTickValuesChanged;
        }

        Log.Information("[TickBar] Ticks collection changed, invalidating visual");
        InvalidateVisual();
    }

    private void OnTickValuesChanged()
    {
        Log.Debug("[TickBar] OnTickValuesChanged called, invalidating visual");
        InvalidateVisual();
    }

    private IEnumerable<float> EnumerateTickValues()
    {
        Log.Debug("[TickBar] EnumerateTickValues called with Minimum={Minimum}, Maximum={Maximum}", Minimum, Maximum);

        var minimum = Minimum;
        var maximum = Maximum;
        if (maximum < minimum)
        {
            Log.Warning("[TickBar] EnumerateTickValues: Maximum {Maximum} < Minimum {Minimum}, swapping values", maximum, minimum);
            (minimum, maximum) = (maximum, minimum);
        }

        var unique = new List<float>();
        Log.Debug("[TickBar] EnumerateTickValues: adding boundary ticks min={Minimum}, max={Maximum}", minimum, maximum);
        AddTick(unique, minimum);
        AddTick(unique, maximum);

        var ticks = GetValue<DoubleCollection>(TicksProperty);
        if (ticks != null && ticks.Count > 0)
        {
            Log.Debug("[TickBar] EnumerateTickValues: processing explicit ticks collection with count={Count}", ticks.Count);
            for (var index = 0; index < ticks.Count; index++)
            {
                var clampedValue = MathF.Max(minimum, MathF.Min(maximum, (float)ticks[index]));
                Log.Debug("[TickBar] EnumerateTickValues: explicit tick[{Index}]={RawValue} clamped to={ClampedValue}", index, ticks[index], clampedValue);
                AddTick(unique, clampedValue);
            }
        }
        else if (TickFrequency > ValueEpsilon)
        {
            Log.Debug("[TickBar] EnumerateTickValues: generating ticks with frequency={TickFrequency}", TickFrequency);
            var current = minimum + TickFrequency;
            var iteration = 0;
            while (current < maximum - ValueEpsilon)
            {
                Log.Debug("[TickBar] EnumerateTickValues: generated tick[{Iteration}]={Value}", iteration, current);
                AddTick(unique, current);
                current += TickFrequency;
                iteration++;
            }
        }
        else
        {
            Log.Debug("[TickBar] EnumerateTickValues: no explicit ticks and TickFrequency {TickFrequency} <= Epsilon {Epsilon}, skipping frequency-based ticks", TickFrequency, ValueEpsilon);
        }

        unique.Sort();
        Log.Information("[TickBar] EnumerateTickValues completed, uniqueTickCount={Count}", unique.Count);
        return unique;
    }

    private void DrawTick(SpriteBatch spriteBatch, float value)
    {
        Log.Debug("[TickBar] DrawTick called with value={Value}", value);

        var slot = LayoutSlot;
        var horizontal = Placement is TickBarPlacement.Top or TickBarPlacement.Bottom;
        var axisLength = horizontal ? slot.Width : slot.Height;

        if (axisLength <= 0f)
        {
            Log.Debug("[TickBar] DrawTick early return: axisLength={AxisLength} <= 0", axisLength);
            return;
        }

        var travel = MathF.Max(0f, axisLength - MathF.Max(0f, ReservedSpace));
        var start = horizontal ? slot.X : slot.Y;
        var centerOffset = MathF.Max(0f, ReservedSpace) / 2f;
        var range = Maximum - Minimum;
        var normalized = MathF.Abs(range) <= ValueEpsilon ? 0f : (value - Minimum) / range;
        normalized = MathF.Max(0f, MathF.Min(1f, normalized));
        var positionFraction = IsDirectionReversed ? 1f - normalized : normalized;
        var coordinate = start + centerOffset + (travel * positionFraction);

        Log.Debug("[TickBar] DrawTick computed: slot={Slot}, horizontal={Horizontal}, axisLength={AxisLength}, travel={Travel}, centerOffset={CenterOffset}, range={Range}, normalized={Normalized}, positionFraction={PositionFraction}, coordinate={Coordinate}",
            slot, horizontal, axisLength, travel, centerOffset, range, normalized, positionFraction, coordinate);

        Vector2 tickStart;
        Vector2 tickEnd;
        switch (Placement)
        {
            case TickBarPlacement.Top:
                Log.Debug("[TickBar] DrawTick placement: Top");
                tickStart = new Vector2(coordinate, slot.Y + slot.Height);
                tickEnd = new Vector2(coordinate, slot.Y + slot.Height - DefaultTickLength);
                break;
            case TickBarPlacement.Bottom:
                Log.Debug("[TickBar] DrawTick placement: Bottom");
                tickStart = new Vector2(coordinate, slot.Y);
                tickEnd = new Vector2(coordinate, slot.Y + DefaultTickLength);
                break;
            case TickBarPlacement.Left:
                Log.Debug("[TickBar] DrawTick placement: Left");
                tickStart = new Vector2(slot.X + slot.Width, coordinate);
                tickEnd = new Vector2(slot.X + slot.Width - DefaultTickLength, coordinate);
                break;
            default:
                Log.Debug("[TickBar] DrawTick placement: Right (default)");
                tickStart = new Vector2(slot.X, coordinate);
                tickEnd = new Vector2(slot.X + DefaultTickLength, coordinate);
                break;
        }

        Log.Debug("[TickBar] DrawTick drawing line from={Start} to={End}", tickStart, tickEnd);
        UiDrawing.DrawLine(spriteBatch, tickStart, tickEnd, 1f, Fill, Opacity);
    }

    private static void AddTick(List<float> ticks, float value)
    {
        Log.Debug("[TickBar] AddTick called with ticks count={Count}, value={Value}", ticks.Count, value);

        for (var index = 0; index < ticks.Count; index++)
        {
            if (MathF.Abs(ticks[index] - value) <= ValueEpsilon)
            {
                Log.Debug("[TickBar] AddTick early return: duplicate value={Value} at index={Index}", value, index);
                return;
            }
        }

        Log.Debug("[TickBar] AddTick adding value={Value} to collection", value);
        ticks.Add(value);
    }
}
