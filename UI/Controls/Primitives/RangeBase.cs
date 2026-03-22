using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class RangeBase : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RangeBase>();

    private const float ValueChangeEpsilon = 0.0001f;

    public static readonly RoutedEvent ValueChangedEvent =
        new(nameof(ValueChanged), RoutingStrategy.Bubble);

    public static readonly DependencyProperty MinimumProperty =
        DependencyProperty.Register(
            nameof(Minimum),
            typeof(float),
            typeof(RangeBase),
            new FrameworkPropertyMetadata(
                0f,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is not RangeBase rangeBase ||
                        args.OldValue is not float oldMinimum ||
                        args.NewValue is not float newMinimum)
                    {
                        return;
                    }

                    rangeBase.SetValue(MaximumProperty!, rangeBase.Maximum);
                    rangeBase.SetValue(ValueProperty!, rangeBase.Value);
                    rangeBase.OnMinimumChanged(oldMinimum, newMinimum);
                },
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    var numeric = CoerceFiniteFloat(value, 0f);
                    return dependencyObject is RangeBase rangeBase
                        ? rangeBase.CoerceMinimumCore(numeric)
                        : numeric;
                }));

    public static readonly DependencyProperty MaximumProperty =
        DependencyProperty.Register(
            nameof(Maximum),
            typeof(float),
            typeof(RangeBase),
            new FrameworkPropertyMetadata(
                1f,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is not RangeBase rangeBase ||
                        args.OldValue is not float oldMaximum ||
                        args.NewValue is not float newMaximum)
                    {
                        return;
                    }

                    rangeBase.SetValue(ValueProperty!, rangeBase.Value);
                    rangeBase.OnMaximumChanged(oldMaximum, newMaximum);
                },
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    var numeric = CoerceFiniteFloat(value, 1f);
                    return dependencyObject is RangeBase rangeBase
                        ? rangeBase.CoerceMaximumCore(numeric)
                        : numeric;
                }));

    public static readonly DependencyProperty ValueProperty =
        DependencyProperty.Register(
            nameof(Value),
            typeof(float),
            typeof(RangeBase),
            new FrameworkPropertyMetadata(
                0f,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is not RangeBase rangeBase ||
                        args.OldValue is not float oldValue ||
                        args.NewValue is not float newValue)
                    {
                        return;
                    }

                    rangeBase.OnValueChanged(oldValue, newValue);
                },
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    var numeric = CoerceFiniteFloat(value, 0f);
                    return dependencyObject is RangeBase rangeBase
                        ? rangeBase.CoerceValueCore(numeric)
                        : numeric;
                }));

    public static readonly DependencyProperty SmallChangeProperty =
        DependencyProperty.Register(
            nameof(SmallChange),
            typeof(float),
            typeof(RangeBase),
            new FrameworkPropertyMetadata(
                0.1f,
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    var numeric = CoerceFiniteFloat(value, 0f);
                    return dependencyObject is RangeBase rangeBase
                        ? rangeBase.CoerceSmallChangeCore(numeric)
                        : numeric;
                }));

    public static readonly DependencyProperty LargeChangeProperty =
        DependencyProperty.Register(
            nameof(LargeChange),
            typeof(float),
            typeof(RangeBase),
            new FrameworkPropertyMetadata(
                1f,
                coerceValueCallback: static (dependencyObject, value) =>
                {
                    var numeric = CoerceFiniteFloat(value, 0f);
                    return dependencyObject is RangeBase rangeBase
                        ? rangeBase.CoerceLargeChangeCore(numeric)
                        : numeric;
                }));

    public event EventHandler<RoutedSimpleEventArgs> ValueChanged
    {
        add
        {
            Log.Debug("[RangeBase] Adding handler to ValueChanged event");
            AddHandler(ValueChangedEvent, value);
        }
        remove
        {
            Log.Debug("[RangeBase] Removing handler from ValueChanged event");
            RemoveHandler(ValueChangedEvent, value);
        }
    }

    public float Minimum
    {
        get
        {
            var value = GetValue<float>(MinimumProperty);
            Log.Debug("[RangeBase] Getting Minimum={Minimum}", value);
            return value;
        }
        set
        {
            Log.Debug("[RangeBase] Setting Minimum={Minimum}", value);
            SetValue(MinimumProperty, value);
        }
    }

    public float Maximum
    {
        get
        {
            var value = GetValue<float>(MaximumProperty);
            Log.Debug("[RangeBase] Getting Maximum={Maximum}", value);
            return value;
        }
        set
        {
            Log.Debug("[RangeBase] Setting Maximum={Maximum}", value);
            SetValue(MaximumProperty, value);
        }
    }

    public float Value
    {
        get
        {
            var value = GetValue<float>(ValueProperty);
            Log.Debug("[RangeBase] Getting Value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[RangeBase] Setting Value={Value}", value);
            SetValue(ValueProperty, value);
        }
    }

    public float SmallChange
    {
        get
        {
            var value = GetValue<float>(SmallChangeProperty);
            Log.Debug("[RangeBase] Getting SmallChange={SmallChange}", value);
            return value;
        }
        set
        {
            Log.Debug("[RangeBase] Setting SmallChange={SmallChange}", value);
            SetValue(SmallChangeProperty, value);
        }
    }

    public float LargeChange
    {
        get
        {
            var value = GetValue<float>(LargeChangeProperty);
            Log.Debug("[RangeBase] Getting LargeChange={LargeChange}", value);
            return value;
        }
        set
        {
            Log.Debug("[RangeBase] Setting LargeChange={LargeChange}", value);
            SetValue(LargeChangeProperty, value);
        }
    }

    protected static bool AreClose(float left, float right)
    {
        var result = MathF.Abs(left - right) <= ValueChangeEpsilon;
        Log.Debug("[RangeBase] AreClose left={Left} right={Right} result={Result} epsilon={Epsilon}", left, right, result, ValueChangeEpsilon);
        return result;
    }

    protected static float CoerceFiniteFloat(object? value, float fallback)
    {
        Log.Debug("[RangeBase] CoerceFiniteFloat value={Value} fallback={Fallback}", value, fallback);

        if (value is float numeric && float.IsFinite(numeric))
        {
            Log.Debug("[RangeBase] CoerceFiniteFloat returning numeric={Numeric}", numeric);
            return numeric;
        }

        Log.Debug("[RangeBase] CoerceFiniteFloat returning fallback={Fallback}", fallback);
        return fallback;
    }

    protected float ConstrainToRange(float value)
    {
        Log.Debug("[RangeBase] ConstrainToRange value={Value} minimum={Minimum} maximum={Maximum}", value, Minimum, Maximum);

        if (value < Minimum)
        {
            Log.Debug("[RangeBase] ConstrainToRange clamped to Minimum={Minimum}", Minimum);
            return Minimum;
        }

        if (value > Maximum)
        {
            Log.Debug("[RangeBase] ConstrainToRange clamped to Maximum={Maximum}", Maximum);
            return Maximum;
        }

        Log.Debug("[RangeBase] ConstrainToRange returning value={Value}", value);
        return value;
    }

    protected virtual float CoerceMinimumCore(float value)
    {
        Log.Debug("[RangeBase] CoerceMinimumCore value={Value}", value);
        Log.Information("[RangeBase] CoerceMinimumCore returning value={Value}", value);
        return value;
    }

    protected virtual float CoerceMaximumCore(float value)
    {
        Log.Debug("[RangeBase] CoerceMaximumCore value={Value} currentMinimum={Minimum}", value, Minimum);

        if (value < Minimum)
        {
            Log.Debug("[RangeBase] CoerceMaximumCore clamping to Minimum={Minimum}", Minimum);
            return Minimum;
        }

        Log.Information("[RangeBase] CoerceMaximumCore returning value={Value}", value);
        return value;
    }

    protected virtual float CoerceValueCore(float value)
    {
        Log.Debug("[RangeBase] CoerceValueCore value={Value}", value);
        var result = ConstrainToRange(value);
        Log.Information("[RangeBase] CoerceValueCore returning result={Result}", result);
        return result;
    }

    protected virtual float CoerceSmallChangeCore(float value)
    {
        Log.Debug("[RangeBase] CoerceSmallChangeCore value={Value}", value);

        if (value < 0f)
        {
            Log.Warning("[RangeBase] CoerceSmallChangeCore clamping negative value to 0");
            value = 0f;
        }

        Log.Information("[RangeBase] CoerceSmallChangeCore returning value={Value}", value);
        return value;
    }

    protected virtual float CoerceLargeChangeCore(float value)
    {
        Log.Debug("[RangeBase] CoerceLargeChangeCore value={Value}", value);

        if (value < 0f)
        {
            Log.Warning("[RangeBase] CoerceLargeChangeCore clamping negative value to 0");
            value = 0f;
        }

        Log.Information("[RangeBase] CoerceLargeChangeCore returning value={Value}", value);
        return value;
    }

    protected virtual void OnMinimumChanged(float oldMinimum, float newMinimum)
    {
        Log.Information("[RangeBase] OnMinimumChanged oldMinimum={OldMinimum} newMinimum={NewMinimum}", oldMinimum, newMinimum);
    }

    protected virtual void OnMaximumChanged(float oldMaximum, float newMaximum)
    {
        Log.Information("[RangeBase] OnMaximumChanged oldMaximum={OldMaximum} newMaximum={NewMaximum}", oldMaximum, newMaximum);
    }

    protected virtual void OnValueChanged(float oldValue, float newValue)
    {
        Log.Debug("[RangeBase] OnValueChanged oldValue={OldValue} newValue={NewValue}", oldValue, newValue);

        if (AreClose(oldValue, newValue))
        {
            Log.Debug("[RangeBase] OnValueChanged early exit - values are close (epsilon={Epsilon})", ValueChangeEpsilon);
            return;
        }

        Log.Information("[RangeBase] OnValueChanged raising ValueChangedEvent");
        RaiseRoutedEvent(ValueChangedEvent, new RoutedSimpleEventArgs(ValueChangedEvent));
    }

    internal static FrameworkPropertyMetadata CreateDerivedMetadata(
        DependencyProperty property,
        object defaultValue,
        FrameworkPropertyMetadataOptions options)
    {
        Log.Debug("[RangeBase] CreateDerivedMetadata property={PropertyName} defaultValue={DefaultValue} options={Options}",
            property.Name, defaultValue, options);

        var result = CreateDerivedMetadata(property, defaultValue, options, null, null);

        Log.Information("[RangeBase] CreateDerivedMetadata created metadata for property={PropertyName}", property.Name);
        return result;
    }

    internal static FrameworkPropertyMetadata CreateDerivedMetadata(
        DependencyProperty property,
        object defaultValue,
        FrameworkPropertyMetadataOptions options,
        PropertyChangedCallback? propertyChangedCallback,
        CoerceValueCallback? coerceValueCallback)
    {
        Log.Debug("[RangeBase] CreateDerivedMetadata overload property={PropertyName} defaultValue={DefaultValue} options={Options} " +
            "hasPropertyChangedCallback={HasPropertyChangedCallback} hasCoerceValueCallback={HasCoerceValueCallback}",
            property.Name, defaultValue, options,
            propertyChangedCallback is not null, coerceValueCallback is not null);

        var baseMetadata = property.GetMetadata(typeof(RangeBase));

        FrameworkPropertyMetadata result;
        if (propertyChangedCallback is null && coerceValueCallback is null)
        {
            Log.Debug("[RangeBase] CreateDerivedMetadata using base metadata callbacks");
            result = new FrameworkPropertyMetadata(
                defaultValue,
                options,
                baseMetadata.PropertyChangedCallback,
                baseMetadata.CoerceValueCallback);
        }
        else if (propertyChangedCallback is null)
        {
            Log.Debug("[RangeBase] CreateDerivedMetadata using base property changed callback, custom coerce");
            result = new FrameworkPropertyMetadata(
                defaultValue,
                options,
                baseMetadata.PropertyChangedCallback,
                (dependencyObject, value) =>
                {
                    var coerced = baseMetadata.CoerceValueCallback?.Invoke(dependencyObject, value) ?? value;
                    return coerceValueCallback(dependencyObject, coerced);
                });
        }
        else if (coerceValueCallback is null)
        {
            Log.Debug("[RangeBase] CreateDerivedMetadata using custom property changed callback, base coerce");
            result = new FrameworkPropertyMetadata(
                defaultValue,
                options,
                (dependencyObject, args) =>
                {
                    baseMetadata.PropertyChangedCallback?.Invoke(dependencyObject, args);
                    propertyChangedCallback(dependencyObject, args);
                },
                baseMetadata.CoerceValueCallback);
        }
        else
        {
            Log.Debug("[RangeBase] CreateDerivedMetadata using both custom callbacks");
            result = new FrameworkPropertyMetadata(
                defaultValue,
                options,
                (dependencyObject, args) =>
                {
                    baseMetadata.PropertyChangedCallback?.Invoke(dependencyObject, args);
                    propertyChangedCallback(dependencyObject, args);
                },
                (dependencyObject, value) =>
                {
                    var coerced = baseMetadata.CoerceValueCallback?.Invoke(dependencyObject, value) ?? value;
                    return coerceValueCallback(dependencyObject, coerced);
                });
        }

        Log.Information("[RangeBase] CreateDerivedMetadata overload created metadata for property={PropertyName}", property.Name);
        return result;
    }
}
