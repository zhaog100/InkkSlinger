using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class MultiBindingExpression : IBindingExpression
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MultiBindingExpression>();

    private readonly DependencyObject _target;
    private readonly DependencyProperty _targetProperty;
    private readonly MultiBinding _multiBinding;
    private readonly BindingMode _effectiveMode;
    private readonly UpdateSourceTrigger _effectiveUpdateSourceTrigger;
    private readonly List<ChildSubscription> _childSubscriptions = new();
    private readonly List<NotifyDataErrorSubscription> _notifyDataErrorSubscriptions = new();
    private readonly List<ValidationError> _persistentValidationErrors = new();

    private bool _isUpdatingTarget;
    private bool _isUpdatingSource;
    private EventHandler<FocusChangedRoutedEventArgs>? _lostFocusHandler;
    private BindingGroup? _bindingGroup;

    public DependencyObject Target => _target;

    public DependencyProperty TargetProperty => _targetProperty;

    public BindingBase Binding => _multiBinding;

    public MultiBindingExpression(DependencyObject target, DependencyProperty targetProperty, MultiBinding multiBinding)
    {
        Log.Debug("[MultiBindingExpression] Constructor entered with target={Target}, targetProperty={TargetProperty}, multiBinding={MultiBinding}", target, targetProperty, multiBinding);

        _target = target;
        _targetProperty = targetProperty;
        _multiBinding = multiBinding;
        _effectiveMode = BindingExpressionUtilities.ResolveEffectiveMode(multiBinding, target, targetProperty);
        _effectiveUpdateSourceTrigger = BindingExpressionUtilities.ResolveEffectiveUpdateSourceTrigger(multiBinding, target, targetProperty);

        Log.Debug("[MultiBindingExpression] Resolved effectiveMode={EffectiveMode}, effectiveUpdateSourceTrigger={EffectiveUpdateSourceTrigger}", _effectiveMode, _effectiveUpdateSourceTrigger);

        _target.DependencyPropertyChanged += OnTargetDependencyPropertyChanged;
        AttachLostFocusHandlerIfNeeded();

        RebindSourceSubscriptions();
        RebindBindingGroup();

        if (_effectiveMode == BindingMode.OneWayToSource)
        {
            Log.Debug("[MultiBindingExpression] Constructor triggering UpdateSource for OneWayToSource mode");
            UpdateSource();
        }
        else
        {
            Log.Debug("[MultiBindingExpression] Constructor triggering UpdateTarget for non-OneWayToSource mode");
            UpdateTarget();
        }

        Log.Information("[MultiBindingExpression] MultiBindingExpression created successfully with {BindingCount} child bindings", _multiBinding.Bindings.Count);
    }

    public void UpdateTarget()
    {
        Log.Debug("[MultiBindingExpression] UpdateTarget entered");

        if (!BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
        {
            Log.Debug("[MultiBindingExpression] UpdateTarget early return: mode {EffectiveMode} does not support SourceToTarget", _effectiveMode);
            return;
        }

        if (_multiBinding.Converter == null)
        {
            Log.Warning("[MultiBindingExpression] UpdateTarget: MultiBinding requires a Converter, setting validation error");
            SetPersistentValidationError(new ValidationError(null, _multiBinding, "MultiBinding requires a Converter."));
            PublishValidationErrors();
            return;
        }

        _isUpdatingTarget = true;
        Log.Debug("[MultiBindingExpression] UpdateTarget: _isUpdatingTarget set to true");
        try
        {
            var values = new object?[_multiBinding.Bindings.Count];
            for (var i = 0; i < _multiBinding.Bindings.Count; i++)
            {
                var childBinding = _multiBinding.Bindings[i];
                var source = BindingExpressionUtilities.ResolveSource(_target, childBinding);
                if (source == null)
                {
                    Log.Debug("[MultiBindingExpression] UpdateTarget: child binding {Index} has null source, using FallbackValue", i);
                    values[i] = childBinding.FallbackValue;
                    continue;
                }

                var value = BindingExpressionUtilities.ResolvePathValue(source, childBinding.Path);
                if (value == null)
                {
                    value = childBinding.TargetNullValue ?? childBinding.FallbackValue;
                    Log.Debug("[MultiBindingExpression] UpdateTarget: child binding {Index} resolved value is null, using TargetNullValue or FallbackValue", i);
                }

                values[i] = value;
            }

            Log.Debug("[MultiBindingExpression] UpdateTarget: collected {ValueCount} values for converter", values.Length);

            object? converted;
            try
            {
                converted = _multiBinding.Converter.Convert(
                    values,
                    _targetProperty.PropertyType,
                    _multiBinding.ConverterParameter,
                    _multiBinding.ConverterCulture ?? CultureInfo.CurrentCulture);
                Log.Debug("[MultiBindingExpression] UpdateTarget: converter returned converted={Converted}", converted);
            }
            catch (Exception ex)
            {
                Log.Warning("[MultiBindingExpression] UpdateTarget: converter threw exception {ExceptionType}, ValidatesOnExceptions={ValidatesOnExceptions}", ex.GetType().Name, _multiBinding.ValidatesOnExceptions);

                if (!_multiBinding.ValidatesOnExceptions)
                {
                    Log.Error(ex, "[MultiBindingExpression] UpdateTarget: rethrowing converter exception (ValidatesOnExceptions is false)");
                    throw;
                }

                SetPersistentValidationError(
                    BindingExpressionUtilities.CreateExceptionValidationError(
                        _multiBinding,
                        this,
                        ex,
                        _multiBinding.UpdateSourceExceptionFilter));
                ApplyTargetValue(_multiBinding.FallbackValue);
                PublishValidationErrors();
                return;
            }

            if (converted == null)
            {
                converted = _multiBinding.TargetNullValue ?? _multiBinding.FallbackValue;
                Log.Debug("[MultiBindingExpression] UpdateTarget: converted was null, adjusted to TargetNullValue or FallbackValue: {Converted}", converted);
            }

            Log.Debug("[MultiBindingExpression] UpdateTarget: clearing persistentValidationErrors, count={Count}", _persistentValidationErrors.Count);
            _persistentValidationErrors.Clear();
            ApplyTargetValue(converted);
            PublishValidationErrors();

            Log.Information("[MultiBindingExpression] UpdateTarget completed successfully");
        }
        finally
        {
            _isUpdatingTarget = false;
            Log.Debug("[MultiBindingExpression] UpdateTarget: _isUpdatingTarget set to false");
        }
    }

    public void UpdateSource()
    {
        Log.Debug("[MultiBindingExpression] UpdateSource entered");

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[MultiBindingExpression] UpdateSource early return: mode {EffectiveMode} does not support TargetToSource", _effectiveMode);
            return;
        }

        if (_multiBinding.Converter == null)
        {
            Log.Warning("[MultiBindingExpression] UpdateSource: MultiBinding requires a Converter, setting validation error");
            SetPersistentValidationError(new ValidationError(null, _multiBinding, "MultiBinding requires a Converter."));
            PublishValidationErrors();
            return;
        }

        var targetValue = _target.GetValue(_targetProperty);
        Log.Debug("[MultiBindingExpression] UpdateSource: targetValue={TargetValue}", targetValue);

        _isUpdatingSource = true;
        Log.Debug("[MultiBindingExpression] UpdateSource: _isUpdatingSource set to true");
        try
        {
            _persistentValidationErrors.Clear();
            Log.Debug("[MultiBindingExpression] UpdateSource: clearing persistentValidationErrors, count={Count}", _persistentValidationErrors.Count);

            foreach (var validationRule in _multiBinding.ValidationRules)
            {
                var validationResult = validationRule.Validate(targetValue, _multiBinding.ConverterCulture ?? CultureInfo.CurrentCulture);
                if (!validationResult.IsValid)
                {
                    Log.Debug("[MultiBindingExpression] UpdateSource: validation rule {ValidationRule} failed with error={ErrorContent}", validationRule, validationResult.ErrorContent);
                    _persistentValidationErrors.Add(new ValidationError(validationRule, _multiBinding, validationResult.ErrorContent));
                }
            }

            if (_persistentValidationErrors.Count > 0)
            {
                Log.Debug("[MultiBindingExpression] UpdateSource: {ErrorCount} validation errors found, publishing", _persistentValidationErrors.Count);
                PublishValidationErrors();
                return;
            }

            var targetTypes = new Type[_multiBinding.Bindings.Count];
            for (var i = 0; i < _multiBinding.Bindings.Count; i++)
            {
                targetTypes[i] = ResolveLeafTargetType(_multiBinding.Bindings[i]);
            }

            Log.Debug("[MultiBindingExpression] UpdateSource: resolved {TypeCount} target types for ConvertBack", targetTypes.Length);

            object?[] convertedBack;
            try
            {
                convertedBack = _multiBinding.Converter.ConvertBack(
                    targetValue,
                    targetTypes,
                    _multiBinding.ConverterParameter,
                    _multiBinding.ConverterCulture ?? CultureInfo.CurrentCulture);
                Log.Debug("[MultiBindingExpression] UpdateSource: ConvertBack returned {ResultCount} values", convertedBack.Length);
            }
            catch (Exception ex)
            {
                Log.Warning("[MultiBindingExpression] UpdateSource: ConvertBack threw exception {ExceptionType}, ValidatesOnExceptions={ValidatesOnExceptions}", ex.GetType().Name, _multiBinding.ValidatesOnExceptions);

                if (!_multiBinding.ValidatesOnExceptions)
                {
                    Log.Error(ex, "[MultiBindingExpression] UpdateSource: rethrowing ConvertBack exception (ValidatesOnExceptions is false)");
                    throw;
                }

                SetPersistentValidationError(
                    BindingExpressionUtilities.CreateExceptionValidationError(
                        _multiBinding,
                        this,
                        ex,
                        _multiBinding.UpdateSourceExceptionFilter));
                PublishValidationErrors();
                return;
            }

            if (convertedBack.Length != _multiBinding.Bindings.Count)
            {
                Log.Warning("[MultiBindingExpression] UpdateSource: ConvertBack result count {ResultCount} does not match child binding count {BindingCount}", convertedBack.Length, _multiBinding.Bindings.Count);
                SetPersistentValidationError(new ValidationError(null, _multiBinding, "ConvertBack result count does not match child binding count."));
                PublishValidationErrors();
                return;
            }

            for (var i = 0; i < _multiBinding.Bindings.Count; i++)
            {
                var childBinding = _multiBinding.Bindings[i];
                var source = BindingExpressionUtilities.ResolveSource(_target, childBinding);
                if (source == null)
                {
                    Log.Debug("[MultiBindingExpression] UpdateSource: child binding {Index} has null source, skipping", i);
                    continue;
                }

                if (BindingExpressionUtilities.TrySetPathValue(source, childBinding.Path, convertedBack[i]))
                {
                    Log.Debug("[MultiBindingExpression] UpdateSource: child binding {Index} path '{Path}' set successfully", i, childBinding.Path);
                    continue;
                }

                Log.Warning("[MultiBindingExpression] UpdateSource: failed to assign ConvertBack value to child binding path '{Path}'", childBinding.Path);
                SetPersistentValidationError(new ValidationError(
                    null,
                    _multiBinding,
                    $"Failed to assign ConvertBack value to child binding path '{childBinding.Path}'."));
                PublishValidationErrors();
                return;
            }

            _persistentValidationErrors.Clear();
            PublishValidationErrors();
            Log.Information("[MultiBindingExpression] UpdateSource completed successfully");
        }
        finally
        {
            _isUpdatingSource = false;
            Log.Debug("[MultiBindingExpression] UpdateSource: _isUpdatingSource set to false");
        }
    }

    public void Dispose()
    {
        Log.Debug("[MultiBindingExpression] Dispose entered");

        _target.DependencyPropertyChanged -= OnTargetDependencyPropertyChanged;
        Log.Debug("[MultiBindingExpression] Dispose: detached TargetDependencyPropertyChanged handler");

        DetachLostFocusHandler();
        DetachSourceSubscriptions();
        DetachNotifyDataErrorSubscriptions();
        AttachToBindingGroup(null);
        Validation.ClearErrors(_target, this);

        Log.Information("[MultiBindingExpression] Dispose completed");
    }

    public void OnTargetTreeChanged()
    {
        Log.Debug("[MultiBindingExpression] OnTargetTreeChanged entered");

        RebindSourceSubscriptions();
        RebindBindingGroup();
        if (BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
        {
            Log.Debug("[MultiBindingExpression] OnTargetTreeChanged: mode supports SourceToTarget, calling UpdateTarget");
            UpdateTarget();
            return;
        }

        if (_effectiveMode == BindingMode.OneWayToSource)
        {
            Log.Debug("[MultiBindingExpression] OnTargetTreeChanged: mode is OneWayToSource, calling UpdateSource");
            UpdateSource();
        }
    }

    private void RebindSourceSubscriptions()
    {
        Log.Debug("[MultiBindingExpression] RebindSourceSubscriptions entered");

        DetachSourceSubscriptions();
        DetachNotifyDataErrorSubscriptions();

        Log.Debug("[MultiBindingExpression] RebindSourceSubscriptions: detached existing subscriptions, reattaching for {BindingCount} child bindings", _multiBinding.Bindings.Count);

        foreach (var childBinding in _multiBinding.Bindings)
        {
            var source = BindingExpressionUtilities.ResolveSource(_target, childBinding);
            if (source == null)
            {
                Log.Debug("[MultiBindingExpression] RebindSourceSubscriptions: child binding path '{Path}' has null source, skipping", childBinding.Path);
                continue;
            }

            if (string.IsNullOrWhiteSpace(childBinding.Path))
            {
                Log.Debug("[MultiBindingExpression] RebindSourceSubscriptions: child binding has empty/whitespace path, adding subscription without property observation");
                AddSourceSubscription(source, null);
                AddNotifyDataErrorSubscription(source, null);
                continue;
            }

            var segments = BindingExpressionUtilities.GetPathSegments(childBinding.Path);
            object? current = source;

            Log.Debug("[MultiBindingExpression] RebindSourceSubscriptions: path '{Path}' has {SegmentCount} segments", childBinding.Path, segments.Length);

            for (var i = 0; i < segments.Length && current != null; i++)
            {
                var observedProperty = segments[i];
                AddSourceSubscription(current, observedProperty);
                AddNotifyDataErrorSubscription(current, observedProperty);
                current = BindingExpressionUtilities.TryGetPropertyValue(current, observedProperty, out var next) ? next : null;
            }
        }
    }

    private void AddSourceSubscription(object source, string? observedPropertyName)
    {
        Log.Debug("[MultiBindingExpression] AddSourceSubscription entered with source={Source}, observedPropertyName={ObservedPropertyName}", source, observedPropertyName);

        if (source is INotifyPropertyChanged notifier)
        {
            Log.Debug("[MultiBindingExpression] AddSourceSubscription: source implements INotifyPropertyChanged, attaching PropertyChanged handler");

            PropertyChangedEventHandler handler = (_, args) =>
            {
                Log.Debug("[MultiBindingExpression] AddSourceSubscription: PropertyChanged event fired for property={PropertyName}", args.PropertyName);

                if (_effectiveMode == BindingMode.OneTime || _isUpdatingSource)
                {
                    Log.Debug("[MultiBindingExpression] AddSourceSubscription: skipping rebind - mode is OneTime or _isUpdatingSource is true");
                    return;
                }

                if (!BindingExpressionUtilities.ShouldReactToObservedPropertyChange(observedPropertyName, args.PropertyName))
                {
                    Log.Debug("[MultiBindingExpression] AddSourceSubscription: skipping - property '{PropertyName}' does not match observed '{ObservedPropertyName}'", args.PropertyName, observedPropertyName);
                    return;
                }

                RebindSourceSubscriptions();
                UpdateTarget();
            };

            notifier.PropertyChanged += handler;
            _childSubscriptions.Add(new ChildSubscription(notifier, handler));
            Log.Debug("[MultiBindingExpression] AddSourceSubscription: INotifyPropertyChanged subscription added, total subscriptions={Count}", _childSubscriptions.Count);
        }

        if (source is DependencyObject dependencyObject)
        {
            Log.Debug("[MultiBindingExpression] AddSourceSubscription: source is DependencyObject, attaching DependencyPropertyChanged handler");

            EventHandler<DependencyPropertyChangedEventArgs> handler = (_, args) =>
            {
                Log.Debug("[MultiBindingExpression] AddSourceSubscription: DependencyPropertyChanged event fired for property={PropertyName}", args.Property.Name);

                if (_effectiveMode == BindingMode.OneTime || _isUpdatingSource)
                {
                    Log.Debug("[MultiBindingExpression] AddSourceSubscription: skipping rebind - mode is OneTime or _isUpdatingSource is true");
                    return;
                }

                if (!BindingExpressionUtilities.ShouldReactToObservedPropertyChange(observedPropertyName, args.Property.Name))
                {
                    Log.Debug("[MultiBindingExpression] AddSourceSubscription: skipping - property '{PropertyName}' does not match observed '{ObservedPropertyName}'", args.Property.Name, observedPropertyName);
                    return;
                }

                RebindSourceSubscriptions();
                UpdateTarget();
            };

            dependencyObject.DependencyPropertyChanged += handler;
            _childSubscriptions.Add(new ChildSubscription(dependencyObject, handler));
            Log.Debug("[MultiBindingExpression] AddSourceSubscription: DependencyObject subscription added, total subscriptions={Count}", _childSubscriptions.Count);
        }
    }

    private void DetachSourceSubscriptions()
    {
        Log.Debug("[MultiBindingExpression] DetachSourceSubscriptions entered with {Count} subscriptions to detach", _childSubscriptions.Count);

        foreach (var childSubscription in _childSubscriptions)
        {
            childSubscription.Detach();
        }

        _childSubscriptions.Clear();
        Log.Debug("[MultiBindingExpression] DetachSourceSubscriptions: all subscriptions detached and cleared");
    }

    private void AddNotifyDataErrorSubscription(object source, string? observedPropertyName)
    {
        Log.Debug("[MultiBindingExpression] AddNotifyDataErrorSubscription entered with source={Source}, observedPropertyName={ObservedPropertyName}", source, observedPropertyName);

        if (!_multiBinding.ValidatesOnNotifyDataErrors || source is not INotifyDataErrorInfo notifier)
        {
            Log.Debug("[MultiBindingExpression] AddNotifyDataErrorSubscription: early return - ValidatesOnNotifyDataErrors={ValidatesOnNotifyDataErrors}, is INotifyDataErrorInfo={IsINotifyDataErrorInfo}", _multiBinding.ValidatesOnNotifyDataErrors, source is INotifyDataErrorInfo);
            return;
        }

        var normalizedObservedProperty = string.IsNullOrWhiteSpace(observedPropertyName)
            ? null
            : observedPropertyName;

        Log.Debug("[MultiBindingExpression] AddNotifyDataErrorSubscription: normalizedObservedProperty={NormalizedObservedProperty}", normalizedObservedProperty);

        foreach (var existing in _notifyDataErrorSubscriptions)
        {
            if (ReferenceEquals(existing.Notifier, notifier))
            {
                Log.Debug("[MultiBindingExpression] AddNotifyDataErrorSubscription: found existing subscription for same notifier, adding observed property");
                existing.AddObservedProperty(normalizedObservedProperty);
                return;
            }
        }

        NotifyDataErrorSubscription? subscription = null;
        EventHandler<DataErrorsChangedEventArgs> handler = (_, args) =>
        {
            Log.Debug("[MultiBindingExpression] AddNotifyDataErrorSubscription: ErrorsChanged event fired for property={PropertyName}", args.PropertyName);

            if (subscription == null || !subscription.ShouldReact(args.PropertyName))
            {
                Log.Debug("[MultiBindingExpression] AddNotifyDataErrorSubscription: skipping - subscription is null or ShouldReact returned false");
                return;
            }

            PublishValidationErrors();
        };

        subscription = new NotifyDataErrorSubscription(notifier, handler);
        subscription.AddObservedProperty(normalizedObservedProperty);
        notifier.ErrorsChanged += handler;
        _notifyDataErrorSubscriptions.Add(subscription);
        Log.Information("[MultiBindingExpression] AddNotifyDataErrorSubscription: new subscription added, total subscriptions={Count}", _notifyDataErrorSubscriptions.Count);
    }

    private void DetachNotifyDataErrorSubscriptions()
    {
        Log.Debug("[MultiBindingExpression] DetachNotifyDataErrorSubscriptions entered with {Count} subscriptions to detach", _notifyDataErrorSubscriptions.Count);

        foreach (var subscription in _notifyDataErrorSubscriptions)
        {
            subscription.Notifier.ErrorsChanged -= subscription.Handler;
        }

        _notifyDataErrorSubscriptions.Clear();
        Log.Debug("[MultiBindingExpression] DetachNotifyDataErrorSubscriptions: all subscriptions detached and cleared");
    }

    private void OnTargetDependencyPropertyChanged(object? sender, DependencyPropertyChangedEventArgs e)
    {
        Log.Debug("[MultiBindingExpression] OnTargetDependencyPropertyChanged entered with property={Property}", e.Property);

        if (!ReferenceEquals(e.Property, _targetProperty))
        {
            Log.Debug("[MultiBindingExpression] OnTargetDependencyPropertyChanged: property does not match _targetProperty");

            if (_target is FrameworkElement && ReferenceEquals(e.Property, FrameworkElement.BindingGroupProperty))
            {
                Log.Debug("[MultiBindingExpression] OnTargetDependencyPropertyChanged: property is BindingGroupProperty, rebinding");
                RebindBindingGroup();
            }

            if (UsesDataContextSource() &&
                _target is FrameworkElement &&
                ReferenceEquals(e.Property, FrameworkElement.DataContextProperty))
            {
                Log.Debug("[MultiBindingExpression] OnTargetDependencyPropertyChanged: DataContext changed on FrameworkElement, rebinding subscriptions");
                RebindSourceSubscriptions();
                if (BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
                {
                    Log.Debug("[MultiBindingExpression] OnTargetDependencyPropertyChanged: mode supports SourceToTarget, calling UpdateTarget");
                    UpdateTarget();
                }
                else if (_effectiveMode == BindingMode.OneWayToSource)
                {
                    Log.Debug("[MultiBindingExpression] OnTargetDependencyPropertyChanged: mode is OneWayToSource, calling UpdateSource");
                    UpdateSource();
                }
            }

            return;
        }

        if (_isUpdatingTarget || !BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[MultiBindingExpression] OnTargetDependencyPropertyChanged: early return - _isUpdatingTarget={IsUpdatingTarget}, supportsTargetToSource={SupportsTargetToSource}", _isUpdatingTarget, BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode));
            return;
        }

        if (_effectiveUpdateSourceTrigger == UpdateSourceTrigger.PropertyChanged)
        {
            Log.Debug("[MultiBindingExpression] OnTargetDependencyPropertyChanged: UpdateSourceTrigger is PropertyChanged, calling UpdateSource");
            UpdateSource();
        }
    }

    public bool TryValidateForBindingGroup(List<ValidationError> errors)
    {
        Log.Debug("[MultiBindingExpression] TryValidateForBindingGroup entered");

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[MultiBindingExpression] TryValidateForBindingGroup: mode {EffectiveMode} does not support TargetToSource, returning true", _effectiveMode);
            return true;
        }

        var result = TryUpdateSourceCore(applySourceUpdates: false, errors);
        Log.Debug("[MultiBindingExpression] TryValidateForBindingGroup returning {Result}", result);
        return result;
    }

    public bool TryUpdateSourceForBindingGroup(List<ValidationError> errors)
    {
        Log.Debug("[MultiBindingExpression] TryUpdateSourceForBindingGroup entered");

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[MultiBindingExpression] TryUpdateSourceForBindingGroup: mode {EffectiveMode} does not support TargetToSource, returning true", _effectiveMode);
            return true;
        }

        var result = TryUpdateSourceCore(applySourceUpdates: true, errors);
        Log.Debug("[MultiBindingExpression] TryUpdateSourceForBindingGroup returning {Result}", result);
        return result;
    }

    private bool UsesDataContextSource()
    {
        Log.Debug("[MultiBindingExpression] UsesDataContextSource entered");

        foreach (var binding in _multiBinding.Bindings)
        {
            if (binding.Source != null ||
                !string.IsNullOrWhiteSpace(binding.ElementName) ||
                binding.RelativeSourceMode != RelativeSourceMode.None)
            {
                Log.Debug("[MultiBindingExpression] UsesDataContextSource: binding has explicit source or element name or RelativeSource, returning false. Source={Source}, ElementName={ElementName}, RelativeSourceMode={RelativeSourceMode}", binding.Source, binding.ElementName, binding.RelativeSourceMode);
                return false;
            }
        }

        Log.Debug("[MultiBindingExpression] UsesDataContextSource: all bindings use DataContext source, returning true");
        return true;
    }

    private void AttachLostFocusHandlerIfNeeded()
    {
        Log.Debug("[MultiBindingExpression] AttachLostFocusHandlerIfNeeded entered");

        if (_effectiveUpdateSourceTrigger != UpdateSourceTrigger.LostFocus ||
            !BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode) ||
            _target is not UIElement targetElement)
        {
            Log.Debug("[MultiBindingExpression] AttachLostFocusHandlerIfNeeded: early return - UpdateSourceTrigger={UpdateSourceTrigger}, supportsTargetToSource={SupportsTargetToSource}, isUIElement={IsUIElement}",
                _effectiveUpdateSourceTrigger, BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode), _target is UIElement);
            return;
        }

        Log.Debug("[MultiBindingExpression] AttachLostFocusHandlerIfNeeded: attaching LostFocus handler");

        _lostFocusHandler = (_, _) =>
        {
            Log.Debug("[MultiBindingExpression] AttachLostFocusHandlerIfNeeded: LostFocus event fired");

            if (!_isUpdatingTarget)
            {
                Log.Debug("[MultiBindingExpression] AttachLostFocusHandlerIfNeeded: _isUpdatingTarget is false, calling UpdateSource");
                UpdateSource();
            }
        };

        targetElement.AddHandler(UIElement.LostFocusEvent, _lostFocusHandler);
        Log.Information("[MultiBindingExpression] AttachLostFocusHandlerIfNeeded: LostFocus handler attached successfully");
    }

    private void DetachLostFocusHandler()
    {
        Log.Debug("[MultiBindingExpression] DetachLostFocusHandler entered");

        if (_lostFocusHandler == null || _target is not UIElement targetElement)
        {
            Log.Debug("[MultiBindingExpression] DetachLostFocusHandler: early return - _lostFocusHandler is null={IsNull}, isUIElement={IsUIElement}", _lostFocusHandler == null, _target is UIElement);
            return;
        }

        targetElement.RemoveHandler(UIElement.LostFocusEvent, _lostFocusHandler);
        _lostFocusHandler = null;
        Log.Information("[MultiBindingExpression] DetachLostFocusHandler: LostFocus handler detached successfully");
    }

    private Type ResolveLeafTargetType(Binding binding)
    {
        Log.Debug("[MultiBindingExpression] ResolveLeafTargetType entered with binding.Path={Path}", binding.Path);

        var source = BindingExpressionUtilities.ResolveSource(_target, binding);
        if (source != null &&
            BindingExpressionUtilities.TryGetPathSourceAndLeafProperty(source, binding.Path, out var leafSource, out var leafProperty) &&
            leafSource != null &&
            !string.IsNullOrWhiteSpace(leafProperty))
        {
            var property = leafSource.GetType().GetProperty(leafProperty);
            if (property != null)
            {
                Log.Debug("[MultiBindingExpression] ResolveLeafTargetType: resolved to type={PropertyType}", property.PropertyType);
                return property.PropertyType;
            }
        }

        Log.Debug("[MultiBindingExpression] ResolveLeafTargetType: could not resolve leaf property, returning typeof(object)");
        return typeof(object);
    }

    private void ApplyTargetValue(object? value)
    {
        Log.Debug("[MultiBindingExpression] ApplyTargetValue entered with value={Value}", value);

        if (value == null &&
            _targetProperty.PropertyType.IsValueType &&
            Nullable.GetUnderlyingType(_targetProperty.PropertyType) == null)
        {
            Log.Debug("[MultiBindingExpression] ApplyTargetValue: early return - value is null but property type {PropertyType} is non-nullable value type", _targetProperty.PropertyType);
            return;
        }

        var current = _target.GetValue(_targetProperty);
        if (Equals(current, value))
        {
            Log.Debug("[MultiBindingExpression] ApplyTargetValue: current value equals new value, skipping SetValue. Current={Current}, Value={Value}", current, value);
            return;
        }

        Log.Debug("[MultiBindingExpression] ApplyTargetValue: setting value. Current={Current}, NewValue={NewValue}", current, value);
        _target.SetValue(_targetProperty, value);
    }

    private void SetPersistentValidationError(ValidationError validationError)
    {
        Log.Debug("[MultiBindingExpression] SetPersistentValidationError entered with error={ErrorContent}", validationError.ErrorContent);

        _persistentValidationErrors.Clear();
        _persistentValidationErrors.Add(validationError);
        Log.Debug("[MultiBindingExpression] SetPersistentValidationError: validation error set, count={Count}", _persistentValidationErrors.Count);
    }

    private void PublishValidationErrors()
    {
        Log.Debug("[MultiBindingExpression] PublishValidationErrors entered");

        var errors = new List<ValidationError>(_persistentValidationErrors);
        errors.AddRange(GetSourceValidationErrors());

        Log.Debug("[MultiBindingExpression] PublishValidationErrors: total errors to publish={ErrorCount}", errors.Count);

        if (errors.Count == 0)
        {
            Log.Debug("[MultiBindingExpression] PublishValidationErrors: no errors, clearing errors on target");
            Validation.ClearErrors(_target, this);
            return;
        }

        Validation.SetErrors(_target, this, errors);
        Log.Information("[MultiBindingExpression] PublishValidationErrors: published {ErrorCount} validation errors", errors.Count);
    }

    private IEnumerable<ValidationError> GetSourceValidationErrors()
    {
        Log.Debug("[MultiBindingExpression] GetSourceValidationErrors entered");

        foreach (var binding in _multiBinding.Bindings)
        {
            var source = BindingExpressionUtilities.ResolveSource(_target, binding);
            if (source == null)
            {
                Log.Debug("[MultiBindingExpression] GetSourceValidationErrors: binding path '{Path}' has null source, skipping", binding.Path);
                continue;
            }

            if (_multiBinding.ValidatesOnDataErrors && source is IDataErrorInfo dataErrorInfo)
            {
                Log.Debug("[MultiBindingExpression] GetSourceValidationErrors: source implements IDataErrorInfo, checking errors");

                if (BindingExpressionUtilities.TryGetPathSourceAndLeafProperty(source, binding.Path, out _, out var leafProperty) &&
                    !string.IsNullOrWhiteSpace(leafProperty))
                {
                    var propertyError = dataErrorInfo[leafProperty];
                    if (!string.IsNullOrWhiteSpace(propertyError))
                    {
                        Log.Debug("[MultiBindingExpression] GetSourceValidationErrors: property '{LeafProperty}' has error={Error}", leafProperty, propertyError);
                        yield return new ValidationError(null, _multiBinding, propertyError);
                    }
                }

                if (!string.IsNullOrWhiteSpace(dataErrorInfo.Error))
                {
                    Log.Debug("[MultiBindingExpression] GetSourceValidationErrors: IDataErrorInfo.Error={Error}", dataErrorInfo.Error);
                    yield return new ValidationError(null, _multiBinding, dataErrorInfo.Error);
                }
            }

            if (!_multiBinding.ValidatesOnNotifyDataErrors)
            {
                Log.Debug("[MultiBindingExpression] GetSourceValidationErrors: ValidatesOnNotifyDataErrors is false, skipping notify errors");
                continue;
            }

            Log.Debug("[MultiBindingExpression] GetSourceValidationErrors: checking INotifyDataErrorInfo errors");

            _ = BindingExpressionUtilities.TryGetPathSourceAndLeafProperty(source, binding.Path, out _, out var notifyLeafProperty);
            foreach (var subscription in _notifyDataErrorSubscriptions)
            {
                foreach (var error in EnumerateErrors(subscription.Notifier, notifyLeafProperty))
                {
                    yield return (ValidationError)error!;
                }
            }
        }
    }

    private static IEnumerable<object?> EnumerateErrors(INotifyDataErrorInfo notifier, string? leafProperty)
    {
        Log.Debug("[MultiBindingExpression] EnumerateErrors entered with leafProperty={LeafProperty}", leafProperty);

        if (!string.IsNullOrWhiteSpace(leafProperty))
        {
            Log.Debug("[MultiBindingExpression] EnumerateErrors: fetching errors for specific property '{LeafProperty}'", leafProperty);
            foreach (var error in EnumerateErrors(notifier.GetErrors(leafProperty)))
            {
                yield return error;
            }
        }

        Log.Debug("[MultiBindingExpression] EnumerateErrors: fetching errors for empty string (all errors)");
        foreach (var error in EnumerateErrors(notifier.GetErrors(string.Empty)))
        {
            yield return error;
        }
    }

    private static IEnumerable<object?> EnumerateErrors(IEnumerable? errors)
    {
        Log.Debug("[MultiBindingExpression] EnumerateErrors (IEnumerable) entered with errors={Errors}", errors);

        if (errors == null)
        {
            Log.Debug("[MultiBindingExpression] EnumerateErrors (IEnumerable): errors is null, yielding nothing");
            yield break;
        }

        foreach (var error in errors)
        {
            yield return error;
        }
    }

    private sealed class ChildSubscription
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<ChildSubscription>();

        private readonly INotifyPropertyChanged? _notifier;
        private readonly PropertyChangedEventHandler? _propertyChangedHandler;
        private readonly DependencyObject? _dependencyObject;
        private readonly EventHandler<DependencyPropertyChangedEventArgs>? _dependencyPropertyChangedHandler;

        public ChildSubscription(INotifyPropertyChanged notifier, PropertyChangedEventHandler propertyChangedHandler)
        {
            Log.Debug("[ChildSubscription] Constructor (INotifyPropertyChanged) entered");

            _notifier = notifier;
            _propertyChangedHandler = propertyChangedHandler;

            Log.Debug("[ChildSubscription] Constructor (INotifyPropertyChanged) completed");
        }

        public ChildSubscription(DependencyObject dependencyObject, EventHandler<DependencyPropertyChangedEventArgs> dependencyPropertyChangedHandler)
        {
            Log.Debug("[ChildSubscription] Constructor (DependencyObject) entered");

            _dependencyObject = dependencyObject;
            _dependencyPropertyChangedHandler = dependencyPropertyChangedHandler;

            Log.Debug("[ChildSubscription] Constructor (DependencyObject) completed");
        }

        public void Detach()
        {
            Log.Debug("[ChildSubscription] Detach entered");

            if (_notifier != null && _propertyChangedHandler != null)
            {
                Log.Debug("[ChildSubscription] Detach: detaching INotifyPropertyChanged handler");
                _notifier.PropertyChanged -= _propertyChangedHandler;
            }

            if (_dependencyObject != null && _dependencyPropertyChangedHandler != null)
            {
                Log.Debug("[ChildSubscription] Detach: detaching DependencyPropertyChanged handler");
                _dependencyObject.DependencyPropertyChanged -= _dependencyPropertyChangedHandler;
            }

            Log.Debug("[ChildSubscription] Detach completed");
        }
    }

    private sealed class NotifyDataErrorSubscription
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<NotifyDataErrorSubscription>();

        public NotifyDataErrorSubscription(INotifyDataErrorInfo notifier, EventHandler<DataErrorsChangedEventArgs> handler)
        {
            Log.Debug("[NotifyDataErrorSubscription] Constructor entered");

            Notifier = notifier;
            Handler = handler;

            Log.Debug("[NotifyDataErrorSubscription] Constructor completed");
        }

        public INotifyDataErrorInfo Notifier { get; }

        public EventHandler<DataErrorsChangedEventArgs> Handler { get; }

        private HashSet<string?> ObservedProperties { get; } = new();

        public void AddObservedProperty(string? observedPropertyName)
        {
            Log.Debug("[NotifyDataErrorSubscription] AddObservedProperty entered with {ObservedPropertyName}", observedPropertyName);

            ObservedProperties.Add(observedPropertyName);
            Log.Debug("[NotifyDataErrorSubscription] AddObservedProperty: added, total observed properties={Count}", ObservedProperties.Count);
        }

        public bool ShouldReact(string? changedPropertyName)
        {
            Log.Debug("[NotifyDataErrorSubscription] ShouldReact entered with changedPropertyName={ChangedPropertyName}", changedPropertyName);

            foreach (var observedPropertyName in ObservedProperties)
            {
                if (BindingExpressionUtilities.ShouldReactToObservedPropertyChange(observedPropertyName, changedPropertyName))
                {
                    Log.Debug("[NotifyDataErrorSubscription] ShouldReact: found matching observed property '{ObservedPropertyName}', returning true", observedPropertyName);
                    return true;
                }
            }

            Log.Debug("[NotifyDataErrorSubscription] ShouldReact: no matching observed property found, returning false");
            return false;
        }
    }

    private bool TryUpdateSourceCore(bool applySourceUpdates, List<ValidationError> errors)
    {
        Log.Debug("[MultiBindingExpression] TryUpdateSourceCore entered with applySourceUpdates={ApplySourceUpdates}", applySourceUpdates);

        if (_multiBinding.Converter == null)
        {
            Log.Warning("[MultiBindingExpression] TryUpdateSourceCore: MultiBinding requires a Converter, adding error to errors list");
            errors.Add(new ValidationError(null, _multiBinding, "MultiBinding requires a Converter."));
            return false;
        }

        var targetValue = _target.GetValue(_targetProperty);
        Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: targetValue={TargetValue}", targetValue);

        foreach (var validationRule in _multiBinding.ValidationRules)
        {
            var validationResult = validationRule.Validate(targetValue, _multiBinding.ConverterCulture ?? CultureInfo.CurrentCulture);
            if (!validationResult.IsValid)
            {
                Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: validation rule {ValidationRule} failed", validationRule);
                errors.Add(new ValidationError(validationRule, _multiBinding, validationResult.ErrorContent));
            }
        }

        if (errors.Count > 0)
        {
            Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: {ErrorCount} validation errors found, returning false", errors.Count);
            return false;
        }

        var targetTypes = new Type[_multiBinding.Bindings.Count];
        for (var i = 0; i < _multiBinding.Bindings.Count; i++)
        {
            targetTypes[i] = ResolveLeafTargetType(_multiBinding.Bindings[i]);
        }

        Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: resolved {TypeCount} target types", targetTypes.Length);

        object?[] convertedBack;
        try
        {
            convertedBack = _multiBinding.Converter.ConvertBack(
                targetValue,
                targetTypes,
                _multiBinding.ConverterParameter,
                _multiBinding.ConverterCulture ?? CultureInfo.CurrentCulture);
            Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: ConvertBack returned {ResultCount} values", convertedBack.Length);
        }
        catch (Exception ex)
        {
            Log.Warning("[MultiBindingExpression] TryUpdateSourceCore: ConvertBack threw exception {ExceptionType}, ValidatesOnExceptions={ValidatesOnExceptions}", ex.GetType().Name, _multiBinding.ValidatesOnExceptions);

            if (!_multiBinding.ValidatesOnExceptions)
            {
                Log.Error(ex, "[MultiBindingExpression] TryUpdateSourceCore: rethrowing exception (ValidatesOnExceptions is false)");
                throw;
            }

            errors.Add(BindingExpressionUtilities.CreateExceptionValidationError(
                _multiBinding,
                this,
                ex,
                _multiBinding.UpdateSourceExceptionFilter));
            return false;
        }

        if (convertedBack.Length != _multiBinding.Bindings.Count)
        {
            Log.Warning("[MultiBindingExpression] TryUpdateSourceCore: ConvertBack result count {ResultCount} does not match child binding count {BindingCount}", convertedBack.Length, _multiBinding.Bindings.Count);
            errors.Add(new ValidationError(null, _multiBinding, "ConvertBack result count does not match child binding count."));
            return false;
        }

        if (!applySourceUpdates)
        {
            Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: applySourceUpdates is false, returning true without applying updates");
            return true;
        }

        for (var i = 0; i < _multiBinding.Bindings.Count; i++)
        {
            var childBinding = _multiBinding.Bindings[i];
            var source = BindingExpressionUtilities.ResolveSource(_target, childBinding);
            if (source == null)
            {
                Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: child binding {Index} has null source, skipping", i);
                continue;
            }

            if (BindingExpressionUtilities.TrySetPathValue(source, childBinding.Path, convertedBack[i]))
            {
                Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: child binding {Index} path '{Path}' set successfully", i, childBinding.Path);
                continue;
            }

            Log.Warning("[MultiBindingExpression] TryUpdateSourceCore: failed to assign ConvertBack value to child binding path '{Path}'", childBinding.Path);
            errors.Add(new ValidationError(
                null,
                _multiBinding,
                $"Failed to assign ConvertBack value to child binding path '{childBinding.Path}'."));
            return false;
        }

        Log.Debug("[MultiBindingExpression] TryUpdateSourceCore: returning true");
        return true;
    }

    private void RebindBindingGroup()
    {
        Log.Debug("[MultiBindingExpression] RebindBindingGroup entered");

        AttachToBindingGroup(BindingExpressionUtilities.ResolveBindingGroup(_target, _multiBinding.BindingGroupName));
    }

    private void AttachToBindingGroup(BindingGroup? bindingGroup)
    {
        Log.Debug("[MultiBindingExpression] AttachToBindingGroup entered with bindingGroup={BindingGroup}", bindingGroup?.Name ?? "null");

        if (ReferenceEquals(_bindingGroup, bindingGroup))
        {
            Log.Debug("[MultiBindingExpression] AttachToBindingGroup: _bindingGroup reference equals new bindingGroup, early return");
            return;
        }

        if (_bindingGroup != null)
        {
            Log.Debug("[MultiBindingExpression] AttachToBindingGroup: unregistering from existing _bindingGroup");
            _bindingGroup.UnregisterExpression(this);
        }

        _bindingGroup = bindingGroup;
        _bindingGroup?.RegisterExpression(this);
        Log.Information("[MultiBindingExpression] AttachToBindingGroup: attached to bindingGroup={BindingGroupName}", bindingGroup?.Name ?? "null");
    }
}
