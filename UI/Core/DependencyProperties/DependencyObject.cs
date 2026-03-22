using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class DependencyObject
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DependencyObject>();

    public static readonly object UnsetValue = new();

    private readonly Dictionary<DependencyProperty, EffectiveValueEntry> _values = new();

    public event EventHandler<DependencyPropertyChangedEventArgs>? DependencyPropertyChanged;

    public object? GetValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] GetValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);
        var result = GetValueWithSource(dependencyProperty).Value;
        Log.Debug("[DependencyObject] GetValue exit: value={Value}", result);
        return result;
    }

    public T GetValue<T>(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] GetValue<T> entry: dependencyProperty={DependencyProperty}, type={Type}", dependencyProperty, typeof(T));
        var value = GetValue(dependencyProperty);
        if (value is T typed)
        {
            Log.Debug("[DependencyObject] GetValue<T> exit (typed match): typed={Typed}", typed);
            return typed;
        }

        if (value == null)
        {
            Log.Debug("[DependencyObject] GetValue<T> exit (null): returning default(T)");
            return default!;
        }

        Log.Debug("[DependencyObject] GetValue<T> exit (cast): value={Value}", value);
        return (T)value;
    }

    public DependencyPropertyValueSource GetValueSource(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] GetValueSource entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);
        var result = GetValueWithSource(dependencyProperty).Source;
        Log.Debug("[DependencyObject] GetValueSource exit: source={Source}", result);
        return result;
    }

    public void SetValue(DependencyProperty dependencyProperty, object? value)
    {
        Log.Debug("[DependencyObject] SetValue entry: dependencyProperty={DependencyProperty}, value={Value}", dependencyProperty, value);
        Dispatcher.VerifyAccess();
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.Local, value);
        Log.Debug("[DependencyObject] SetValue exit");
    }

    public void ClearValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] ClearValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        Dispatcher.VerifyAccess();
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.Local, UnsetValue);
        Log.Debug("[DependencyObject] ClearValue exit");
    }

    public object? ReadLocalValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] ReadLocalValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);

        if (_values.TryGetValue(dependencyProperty, out var entry) && entry.HasLocalValue)
        {
            Log.Debug("[DependencyObject] ReadLocalValue exit (has local value): localValue={LocalValue}", entry.LocalValue);
            return entry.LocalValue;
        }

        Log.Debug("[DependencyObject] ReadLocalValue exit (no local value): returning UnsetValue");
        return UnsetValue;
    }

    public bool HasLocalValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] HasLocalValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);
        var result = _values.TryGetValue(dependencyProperty, out var entry) && entry.HasLocalValue;
        Log.Debug("[DependencyObject] HasLocalValue exit: hasLocalValue={HasLocalValue}", result);
        return result;
    }

    protected virtual void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[DependencyObject] OnDependencyPropertyChanged entry: args={Args}", args);
        DependencyPropertyChanged?.Invoke(this, args);
        Log.Debug("[DependencyObject] OnDependencyPropertyChanged exit");
    }

    internal void SetStyleValue(DependencyProperty dependencyProperty, object? value)
    {
        Log.Debug("[DependencyObject] SetStyleValue entry: dependencyProperty={DependencyProperty}, value={Value}", dependencyProperty, value);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.Style, value);
        Log.Debug("[DependencyObject] SetStyleValue exit");
    }

    internal void ClearStyleValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] ClearStyleValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.Style, UnsetValue);
        Log.Debug("[DependencyObject] ClearStyleValue exit");
    }

    internal void SetStyleTriggerValue(DependencyProperty dependencyProperty, object? value)
    {
        Log.Debug("[DependencyObject] SetStyleTriggerValue entry: dependencyProperty={DependencyProperty}, value={Value}", dependencyProperty, value);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.StyleTrigger, value);
        Log.Debug("[DependencyObject] SetStyleTriggerValue exit");
    }

    internal void ClearStyleTriggerValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] ClearStyleTriggerValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.StyleTrigger, UnsetValue);
        Log.Debug("[DependencyObject] ClearStyleTriggerValue exit");
    }

    internal void SetTemplateValue(DependencyProperty dependencyProperty, object? value)
    {
        Log.Debug("[DependencyObject] SetTemplateValue entry: dependencyProperty={DependencyProperty}, value={Value}", dependencyProperty, value);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.Template, value);
        Log.Debug("[DependencyObject] SetTemplateValue exit");
    }

    internal void ClearTemplateValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] ClearTemplateValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.Template, UnsetValue);
        Log.Debug("[DependencyObject] ClearTemplateValue exit");
    }

    internal void SetTemplateTriggerValue(DependencyProperty dependencyProperty, object? value)
    {
        Log.Debug("[DependencyObject] SetTemplateTriggerValue entry: dependencyProperty={DependencyProperty}, value={Value}", dependencyProperty, value);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.TemplateTrigger, value);
        Log.Debug("[DependencyObject] SetTemplateTriggerValue exit");
    }

    internal void ClearTemplateTriggerValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] ClearTemplateTriggerValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.TemplateTrigger, UnsetValue);
        Log.Debug("[DependencyObject] ClearTemplateTriggerValue exit");
    }

    internal void SetAnimationValue(DependencyProperty dependencyProperty, object? value)
    {
        Log.Debug("[DependencyObject] SetAnimationValue entry: dependencyProperty={DependencyProperty}, value={Value}", dependencyProperty, value);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.Animation, value);
        Log.Debug("[DependencyObject] SetAnimationValue exit");
    }

    internal void ClearAnimationValue(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] ClearAnimationValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        ValidatePropertyApplicability(dependencyProperty);
        SetValueInternal(dependencyProperty, ValueLayer.Animation, UnsetValue);
        Log.Debug("[DependencyObject] ClearAnimationValue exit");
    }

    internal void NotifyInheritedPropertyChanged(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] NotifyInheritedPropertyChanged entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        if (!dependencyProperty.IsApplicableTo(this))
        {
            Log.Debug("[DependencyObject] NotifyInheritedPropertyChanged early exit (not applicable)");
            return;
        }

        _values.TryGetValue(dependencyProperty, out var previousEntry);
        EvaluateEffectiveValue(dependencyProperty, previousEntry);
        Log.Debug("[DependencyObject] NotifyInheritedPropertyChanged exit");
    }

    private void SetValueInternal(DependencyProperty dependencyProperty, ValueLayer valueLayer, object? value)
    {
        Log.Debug("[DependencyObject] SetValueInternal entry: dependencyProperty={DependencyProperty}, valueLayer={ValueLayer}, value={Value}", dependencyProperty, valueLayer, value);
        Dispatcher.VerifyAccess();

        if (!ReferenceEquals(value, UnsetValue))
        {
            Log.Debug("[DependencyObject] SetValueInternal: value is not UnsetValue, proceeding with coercion");
            if (DependencyValueCoercion.TryCoerce(value, dependencyProperty.PropertyType, out var coercedValue))
            {
                Log.Debug("[DependencyObject] SetValueInternal: first coercion succeeded, coercedValue={CoercedValue}", coercedValue);
                value = coercedValue;
            }

            ValidatePropertyValue(dependencyProperty, value);
            value = CoerceValue(dependencyProperty, value);
            if (DependencyValueCoercion.TryCoerce(value, dependencyProperty.PropertyType, out coercedValue))
            {
                Log.Debug("[DependencyObject] SetValueInternal: second coercion succeeded, coercedValue={CoercedValue}", coercedValue);
                value = coercedValue;
            }

            ValidatePropertyValue(dependencyProperty, value);
        }
        else
        {
            Log.Debug("[DependencyObject] SetValueInternal: value is UnsetValue, skipping coercion");
        }

        _values.TryGetValue(dependencyProperty, out var entry);
        if (IsLayerValueUnchanged(entry, valueLayer, value))
        {
            Log.Debug("[DependencyObject] SetValueInternal early exit (layer value unchanged): valueLayer={ValueLayer}", valueLayer);
            return;
        }

        Log.Debug("[DependencyObject] SetValueInternal: layer value changed, updating");
        var (oldValue, oldSource) = GetValueWithSource(dependencyProperty);
        var previousEntry = entry;
        previousEntry.EffectiveValue = oldValue;
        previousEntry.EffectiveSource = oldSource;
        SetLayerValue(ref entry, valueLayer, value);

        if (!entry.HasAnyValue)
        {
            Log.Debug("[DependencyObject] SetValueInternal: entry has no values, removing from dictionary: dependencyProperty={DependencyProperty}", dependencyProperty);
            _values.Remove(dependencyProperty);
        }
        else
        {
            Log.Debug("[DependencyObject] SetValueInternal: updating dictionary with new entry: dependencyProperty={DependencyProperty}", dependencyProperty);
            _values[dependencyProperty] = entry;
        }

        EvaluateEffectiveValue(dependencyProperty, previousEntry);
        Log.Debug("[DependencyObject] SetValueInternal exit");
    }

    private void EvaluateEffectiveValue(DependencyProperty dependencyProperty, EffectiveValueEntry previousEntry)
    {
        Log.Debug("[DependencyObject] EvaluateEffectiveValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        _values.TryGetValue(dependencyProperty, out var entry);

        var oldEffective = previousEntry.EffectiveValue;
        var oldSource = previousEntry.EffectiveSource;

        var (newEffective, newSource) = ComputeEffectiveValue(dependencyProperty, entry);
        Log.Debug("[DependencyObject] EvaluateEffectiveValue: oldEffective={OldEffective}, oldSource={OldSource}, newEffective={NewEffective}, newSource={NewSource}", oldEffective, oldSource, newEffective, newSource);

        if (Equals(oldEffective, newEffective) && oldSource == newSource)
        {
            Log.Debug("[DependencyObject] EvaluateEffectiveValue early exit (effective value unchanged)");
            return;
        }

        Log.Debug("[DependencyObject] EvaluateEffectiveValue: updating effective value");
        entry.EffectiveValue = newEffective;
        entry.EffectiveSource = newSource;

        if (entry.HasAnyValue)
        {
            Log.Debug("[DependencyObject] EvaluateEffectiveValue: storing updated entry in dictionary: dependencyProperty={DependencyProperty}", dependencyProperty);
            _values[dependencyProperty] = entry;
        }

        var args = new DependencyPropertyChangedEventArgs(dependencyProperty, oldEffective, newEffective);
        var metadata = dependencyProperty.GetMetadata(this);
        Log.Debug("[DependencyObject] EvaluateEffectiveValue: invoking property changed callback");
        metadata.PropertyChangedCallback?.Invoke(this, args);
        OnDependencyPropertyChanged(args);
        Log.Debug("[DependencyObject] EvaluateEffectiveValue exit");
    }

    private (object? Value, DependencyPropertyValueSource Source) ComputeEffectiveValue(
        DependencyProperty dependencyProperty,
        EffectiveValueEntry entry)
    {
        Log.Debug("[DependencyObject] ComputeEffectiveValue entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        object? value;
        DependencyPropertyValueSource source;

        if (entry.HasAnimationValue)
        {
            Log.Debug("[DependencyObject] ComputeEffectiveValue: using animation value, source=Animation");
            value = entry.AnimationValue;
            source = DependencyPropertyValueSource.Animation;
        }
        else if (entry.HasLocalValue)
        {
            Log.Debug("[DependencyObject] ComputeEffectiveValue: using local value, source=Local");
            value = entry.LocalValue;
            source = DependencyPropertyValueSource.Local;
        }
        else if (entry.HasTemplateTriggerValue)
        {
            Log.Debug("[DependencyObject] ComputeEffectiveValue: using template trigger value, source=TemplateTrigger");
            value = entry.TemplateTriggerValue;
            source = DependencyPropertyValueSource.TemplateTrigger;
        }
        else if (entry.HasStyleTriggerValue)
        {
            Log.Debug("[DependencyObject] ComputeEffectiveValue: using style trigger value, source=StyleTrigger");
            value = entry.StyleTriggerValue;
            source = DependencyPropertyValueSource.StyleTrigger;
        }
        else if (entry.HasTemplateValue)
        {
            Log.Debug("[DependencyObject] ComputeEffectiveValue: using template value, source=Template");
            value = entry.TemplateValue;
            source = DependencyPropertyValueSource.Template;
        }
        else if (entry.HasStyleValue)
        {
            Log.Debug("[DependencyObject] ComputeEffectiveValue: using style value, source=Style");
            value = entry.StyleValue;
            source = DependencyPropertyValueSource.Style;
        }
        else
        {
            Log.Debug("[DependencyObject] ComputeEffectiveValue: no layer values found, computing default/inherited");
            var metadata = dependencyProperty.GetMetadata(this);
            if (metadata.Inherits && this is UIElement element)
            {
                Log.Debug("[DependencyObject] ComputeEffectiveValue: property inherits, searching visual parent chain");
                var foundParentValue = false;
                value = null;
                source = DependencyPropertyValueSource.Default;

                for (var parent = element.VisualParent; parent != null; parent = parent.VisualParent)
                {
                    if (!dependencyProperty.IsApplicableTo(parent))
                    {
                        Log.Debug("[DependencyObject] ComputeEffectiveValue: parent not applicable, continuing: parent={Parent}", parent);
                        continue;
                    }

                    value = parent.GetValue(dependencyProperty);
                    source = DependencyPropertyValueSource.Inherited;
                    foundParentValue = true;
                    Log.Debug("[DependencyObject] ComputeEffectiveValue: found inherited value from parent: parent={Parent}, value={Value}", parent, value);
                    break;
                }

                if (!foundParentValue)
                {
                    Log.Debug("[DependencyObject] ComputeEffectiveValue: no parent value found, using metadata default: defaultValue={DefaultValue}", metadata.DefaultValue);
                    value = metadata.DefaultValue;
                    source = DependencyPropertyValueSource.Default;
                }
            }
            else
            {
                Log.Debug("[DependencyObject] ComputeEffectiveValue: no inheritance, using metadata default: defaultValue={DefaultValue}", metadata.DefaultValue);
                value = metadata.DefaultValue;
                source = DependencyPropertyValueSource.Default;
            }
        }

        // WPF-like behavior: IsEnabled cannot be true if any visual ancestor is disabled.
        // (Without this, a child can SetValue(IsEnabled=true) and re-enable itself under a disabled parent.)
        if (ReferenceEquals(dependencyProperty, UIElement.IsEnabledProperty) &&
            this is UIElement enabledElement &&
            value is bool isEnabled &&
            isEnabled)
        {
            Log.Debug("[DependencyObject] ComputeEffectiveValue: IsEnabled check for inherited constraint");
            // If this value already came from inheritance, parent effective IsEnabled already
            // encodes the full ancestor chain constraint, so no extra walk is needed.
            if (source == DependencyPropertyValueSource.Inherited)
            {
                Log.Debug("[DependencyObject] ComputeEffectiveValue: source is already Inherited, returning early without additional walk");
                return (value, source);
            }

            // For non-inherited true values (local/style/template), immediate parent is sufficient:
            // parent effective IsEnabled itself already reflects all of its ancestors.
            var parent = enabledElement.VisualParent;
            if (parent != null && !parent.IsEnabled)
            {
                Log.Debug("[DependencyObject] ComputeEffectiveValue: parent disabled, forcing IsEnabled=false: parent={Parent}", parent);
                value = false;
                source = DependencyPropertyValueSource.Inherited;
            }
            else
            {
                Log.Debug("[DependencyObject] ComputeEffectiveValue: parent enabled or no parent, IsEnabled=true is valid");
            }
        }

        Log.Debug("[DependencyObject] ComputeEffectiveValue exit: value={Value}, source={Source}", value, source);
        return (value, source);
    }

    private (object? Value, DependencyPropertyValueSource Source) GetValueWithSource(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] GetValueWithSource entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        _values.TryGetValue(dependencyProperty, out var entry);
        var (effective, source) = ComputeEffectiveValue(dependencyProperty, entry);

        if (entry.HasAnyValue)
        {
            Log.Debug("[DependencyObject] GetValueWithSource: updating cached entry");
            entry.EffectiveValue = effective;
            entry.EffectiveSource = source;
            _values[dependencyProperty] = entry;
        }

        Log.Debug("[DependencyObject] GetValueWithSource exit: effective={Effective}, source={Source}", effective, source);
        return (effective, source);
    }

    private object? CoerceValue(DependencyProperty dependencyProperty, object? value)
    {
        Log.Debug("[DependencyObject] CoerceValue entry: dependencyProperty={DependencyProperty}, value={Value}", dependencyProperty, value);
        var metadata = dependencyProperty.GetMetadata(this);
        if (metadata.CoerceValueCallback != null)
        {
            Log.Debug("[DependencyObject] CoerceValue: callback found, invoking");
            var result = metadata.CoerceValueCallback(this, value);
            Log.Debug("[DependencyObject] CoerceValue exit (callback): result={Result}", result);
            return result;
        }

        Log.Debug("[DependencyObject] CoerceValue exit (no callback): returning original value");
        return value;
    }

    private void ValidatePropertyApplicability(DependencyProperty dependencyProperty)
    {
        Log.Debug("[DependencyObject] ValidatePropertyApplicability entry: dependencyProperty={DependencyProperty}", dependencyProperty);
        if (!dependencyProperty.IsApplicableTo(this))
        {
            Log.Warning("[DependencyObject] ValidatePropertyApplicability: property not applicable to this object, throwing InvalidOperationException: dependencyProperty={DependencyProperty}, targetType={TargetType}", dependencyProperty, GetType().Name);
            throw new InvalidOperationException(
                $"Dependency property {dependencyProperty} is not applicable to {GetType().Name}.");
        }
        Log.Debug("[DependencyObject] ValidatePropertyApplicability exit (valid)");
    }

    private static void SetLayerValue(ref EffectiveValueEntry entry, ValueLayer layer, object? value)
    {
        Log.Debug("[DependencyObject] SetLayerValue entry: layer={Layer}, value={Value}", layer, value);
        var hasValue = !ReferenceEquals(value, UnsetValue);

        switch (layer)
        {
            case ValueLayer.Local:
                entry.HasLocalValue = hasValue;
                entry.LocalValue = hasValue ? value : null;
                Log.Debug("[DependencyObject] SetLayerValue: set Local, hasValue={HasValue}", hasValue);
                break;
            case ValueLayer.Style:
                entry.HasStyleValue = hasValue;
                entry.StyleValue = hasValue ? value : null;
                Log.Debug("[DependencyObject] SetLayerValue: set Style, hasValue={HasValue}", hasValue);
                break;
            case ValueLayer.StyleTrigger:
                entry.HasStyleTriggerValue = hasValue;
                entry.StyleTriggerValue = hasValue ? value : null;
                Log.Debug("[DependencyObject] SetLayerValue: set StyleTrigger, hasValue={HasValue}", hasValue);
                break;
            case ValueLayer.TemplateTrigger:
                entry.HasTemplateTriggerValue = hasValue;
                entry.TemplateTriggerValue = hasValue ? value : null;
                Log.Debug("[DependencyObject] SetLayerValue: set TemplateTrigger, hasValue={HasValue}", hasValue);
                break;
            case ValueLayer.Animation:
                entry.HasAnimationValue = hasValue;
                entry.AnimationValue = hasValue ? value : null;
                Log.Debug("[DependencyObject] SetLayerValue: set Animation, hasValue={HasValue}", hasValue);
                break;
            case ValueLayer.Template:
                entry.HasTemplateValue = hasValue;
                entry.TemplateValue = hasValue ? value : null;
                Log.Debug("[DependencyObject] SetLayerValue: set Template, hasValue={HasValue}", hasValue);
                break;
            default:
                Log.Error("[DependencyObject] SetLayerValue: unexpected layer value, throwing ArgumentOutOfRangeException: layer={Layer}", layer);
                throw new ArgumentOutOfRangeException(nameof(layer), layer, null);
        }
        Log.Debug("[DependencyObject] SetLayerValue exit");
    }

    private static void ValidatePropertyValue(DependencyProperty dependencyProperty, object? value)
    {
        Log.Debug("[DependencyObject] ValidatePropertyValue entry: dependencyProperty={DependencyProperty}, value={Value}", dependencyProperty, value);
        if (value == null)
        {
            if (dependencyProperty.PropertyType.IsValueType && Nullable.GetUnderlyingType(dependencyProperty.PropertyType) == null)
            {
                Log.Warning("[DependencyObject] ValidatePropertyValue: null assigned to non-nullable value type, throwing ArgumentException: propertyType={PropertyType}", dependencyProperty.PropertyType.Name);
                throw new ArgumentException(
                    $"Null is not a valid value for {dependencyProperty} of type {dependencyProperty.PropertyType.Name}.");
            }
            Log.Debug("[DependencyObject] ValidatePropertyValue exit (null is valid)");
        }
        else if (!dependencyProperty.PropertyType.IsInstanceOfType(value))
        {
            Log.Warning("[DependencyObject] ValidatePropertyValue: value type mismatch, throwing ArgumentException: propertyType={PropertyType}, valueType={ValueType}", dependencyProperty.PropertyType.Name, value.GetType().Name);
            throw new ArgumentException(
                $"Value for {dependencyProperty} must be of type {dependencyProperty.PropertyType.Name}.");
        }
        else
        {
            Log.Debug("[DependencyObject] ValidatePropertyValue exit (type check passed)");
        }

        if (dependencyProperty.ValidateValueCallback != null &&
            !dependencyProperty.ValidateValueCallback(value))
        {
            Log.Warning("[DependencyObject] ValidatePropertyValue: validation callback failed, throwing ArgumentException: dependencyProperty={DependencyProperty}", dependencyProperty);
            throw new ArgumentException($"Validation failed for dependency property {dependencyProperty}.");
        }
        Log.Debug("[DependencyObject] ValidatePropertyValue exit (validation passed)");
    }

    private static bool IsLayerValueUnchanged(EffectiveValueEntry entry, ValueLayer layer, object? value)
    {
        Log.Debug("[DependencyObject] IsLayerValueUnchanged entry: layer={Layer}, value={Value}", layer, value);
        var hasValue = !ReferenceEquals(value, UnsetValue);
        var result = layer switch
        {
            ValueLayer.Local => entry.HasLocalValue == hasValue && Equals(entry.LocalValue, value),
            ValueLayer.Style => entry.HasStyleValue == hasValue && Equals(entry.StyleValue, value),
            ValueLayer.StyleTrigger => entry.HasStyleTriggerValue == hasValue && Equals(entry.StyleTriggerValue, value),
            ValueLayer.TemplateTrigger => entry.HasTemplateTriggerValue == hasValue && Equals(entry.TemplateTriggerValue, value),
            ValueLayer.Animation => entry.HasAnimationValue == hasValue && Equals(entry.AnimationValue, value),
            ValueLayer.Template => entry.HasTemplateValue == hasValue && Equals(entry.TemplateValue, value),
            _ => false
        };
        Log.Debug("[DependencyObject] IsLayerValueUnchanged exit: result={Result}", result);
        return result;
    }

    private enum ValueLayer
    {
        Local,
        Style,
        StyleTrigger,
        TemplateTrigger,
        Animation,
        Template
    }

    private struct EffectiveValueEntry
    {
        public bool HasLocalValue;
        public object? LocalValue;

        public bool HasStyleValue;
        public object? StyleValue;

        public bool HasStyleTriggerValue;
        public object? StyleTriggerValue;

        public bool HasTemplateTriggerValue;
        public object? TemplateTriggerValue;

        public bool HasAnimationValue;
        public object? AnimationValue;

        public bool HasTemplateValue;
        public object? TemplateValue;

        public object? EffectiveValue;
        public DependencyPropertyValueSource EffectiveSource;

        public bool HasAnyValue =>
            HasLocalValue || HasStyleValue || HasStyleTriggerValue || HasTemplateTriggerValue || HasAnimationValue || HasTemplateValue;
    }
}
