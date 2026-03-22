using System;
using System.Collections;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class BindingExpression : IBindingExpression
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<BindingExpression>();

    private readonly DependencyObject _target;
    private readonly DependencyProperty _targetProperty;
    private readonly Binding _binding;
    private readonly BindingMode _effectiveMode;
    private readonly UpdateSourceTrigger _effectiveUpdateSourceTrigger;

    private readonly List<SourceSubscription> _sourceSubscriptions = new();
    private readonly List<NotifyDataErrorSubscription> _notifyDataErrorSubscriptions = new();
    private readonly List<ValidationError> _persistentValidationErrors = new();

    private bool _isUpdatingTarget;
    private bool _isUpdatingSource;
    private EventHandler<FocusChangedRoutedEventArgs>? _lostFocusHandler;
    private BindingGroup? _bindingGroup;

    public DependencyObject Target => _target;

    public DependencyProperty TargetProperty => _targetProperty;

    public BindingBase Binding => _binding;

    public BindingExpression(DependencyObject target, DependencyProperty targetProperty, Binding binding)
    {
        Log.Debug("[BindingExpression] Constructor entry: target={Target}, targetProperty={TargetProperty}, binding={Binding}",
            target, targetProperty.Name, binding.Path);

        _target = target;
        _targetProperty = targetProperty;
        _binding = binding;
        _effectiveMode = BindingExpressionUtilities.ResolveEffectiveMode(binding, target, targetProperty);
        _effectiveUpdateSourceTrigger = BindingExpressionUtilities.ResolveEffectiveUpdateSourceTrigger(binding, target, targetProperty);

        Log.Debug("[BindingExpression] Resolved effectiveMode={EffectiveMode}, effectiveUpdateSourceTrigger={EffectiveUpdateSourceTrigger}",
            _effectiveMode, _effectiveUpdateSourceTrigger);

        _target.DependencyPropertyChanged += OnTargetDependencyPropertyChanged;
        AttachLostFocusHandlerIfNeeded();

        RebindSourceSubscriptions();
        RebindBindingGroup();

        if (_effectiveMode == BindingMode.OneWayToSource)
        {
            Log.Debug("[BindingExpression] Constructor: using OneWayToSource mode, calling UpdateSource");
            UpdateSource();
        }
        else
        {
            Log.Debug("[BindingExpression] Constructor: using non-OneWayToSource mode, calling UpdateTarget");
            UpdateTarget();
        }

        Log.Information("[BindingExpression] BindingExpression created: targetProperty={TargetProperty}, effectiveMode={EffectiveMode}",
            targetProperty.Name, _effectiveMode);
    }

    public void UpdateTarget()
    {
        Log.Debug("[BindingExpression] UpdateTarget entry");

        if (!BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
        {
            Log.Debug("[BindingExpression] UpdateTarget early return: mode {EffectiveMode} does not support SourceToTarget", _effectiveMode);
            return;
        }

        _isUpdatingTarget = true;
        try
        {
            Log.Debug("[BindingExpression] UpdateTarget: _isUpdatingTarget set to true");

            var source = ResolveSource();
            if (source == null)
            {
                Log.Debug("[BindingExpression] UpdateTarget: source is null, applying FallbackValue={FallbackValue}", _binding.FallbackValue);
                ApplyTargetValue(_binding.FallbackValue);
                PublishValidationErrors(source);
                return;
            }

            Log.Debug("[BindingExpression] UpdateTarget: resolved source={Source}", source);

            var value = BindingExpressionUtilities.ResolvePathValue(source, _binding.Path);
            if (_binding.Converter != null)
            {
                try
                {
                    Log.Debug("[BindingExpression] UpdateTarget: applying converter, input value={Value}", value);
                    value = _binding.Converter.Convert(
                        value,
                        _targetProperty.PropertyType,
                        _binding.ConverterParameter,
                        _binding.ConverterCulture ?? CultureInfo.CurrentCulture);
                    Log.Debug("[BindingExpression] UpdateTarget: converter returned value={Value}", value);
                }
                catch (Exception ex)
                {
                    Log.Warning("[BindingExpression] UpdateTarget: converter threw exception, ValidatesOnExceptions={ValidatesOnExceptions}, ex={Exception}",
                        _binding.ValidatesOnExceptions, ex.Message);

                    if (!_binding.ValidatesOnExceptions)
                    {
                        throw;
                    }

                    SetPersistentValidationError(new ValidationError(null, _binding, ex));
                    ApplyTargetValue(_binding.FallbackValue);
                    PublishValidationErrors(source);
                    return;
                }
            }

            if (value == null)
            {
                Log.Debug("[BindingExpression] UpdateTarget: value is null, TargetNullValue={TargetNullValue}, FallbackValue={FallbackValue}",
                    _binding.TargetNullValue, _binding.FallbackValue);
                value = _binding.TargetNullValue ?? _binding.FallbackValue;
            }

            ApplyTargetValue(value);
            PublishValidationErrors(source);
        }
        finally
        {
            _isUpdatingTarget = false;
            Log.Debug("[BindingExpression] UpdateTarget: _isUpdatingTarget set to false");
        }
    }

    public void UpdateSource()
    {
        Log.Debug("[BindingExpression] UpdateSource entry");

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[BindingExpression] UpdateSource early return: mode {EffectiveMode} does not support TargetToSource", _effectiveMode);
            return;
        }

        var source = ResolveSource();
        if (source == null)
        {
            Log.Debug("[BindingExpression] UpdateSource early return: source is null");
            return;
        }

        Log.Debug("[BindingExpression] UpdateSource: resolved source={Source}", source);

        var targetValue = _target.GetValue(_targetProperty);
        Log.Debug("[BindingExpression] UpdateSource: targetValue={TargetValue}", targetValue);

        _isUpdatingSource = true;
        try
        {
            Log.Debug("[BindingExpression] UpdateSource: _isUpdatingSource set to true");

            var candidateValue = targetValue;

            if (_binding.Converter != null)
            {
                try
                {
                    Log.Debug("[BindingExpression] UpdateSource: applying converter, input value={Value}", candidateValue);
                    candidateValue = _binding.Converter.ConvertBack(
                        targetValue,
                        ResolveLeafTargetType(source),
                        _binding.ConverterParameter,
                        _binding.ConverterCulture ?? CultureInfo.CurrentCulture);
                    Log.Debug("[BindingExpression] UpdateSource: converter returned candidateValue={CandidateValue}", candidateValue);
                }
                catch (Exception ex)
                {
                    Log.Warning("[BindingExpression] UpdateSource: converter threw exception, ValidatesOnExceptions={ValidatesOnExceptions}, ex={Exception}",
                        _binding.ValidatesOnExceptions, ex.Message);

                    if (!_binding.ValidatesOnExceptions)
                    {
                        throw;
                    }

                    SetPersistentValidationError(
                        BindingExpressionUtilities.CreateExceptionValidationError(
                            _binding,
                            this,
                            ex,
                            _binding.UpdateSourceExceptionFilter));
                    PublishValidationErrors(source);
                    return;
                }
            }

            if (!ValidateCandidateValue(candidateValue))
            {
                Log.Debug("[BindingExpression] UpdateSource: ValidateCandidateValue failed, publishing validation errors");
                PublishValidationErrors(source);
                return;
            }

            Log.Debug("[BindingExpression] UpdateSource: candidateValue={CandidateValue} passed validation", candidateValue);

            try
            {
                Log.Debug("[BindingExpression] UpdateSource: attempting to set path value: path={Path}", _binding.Path);
                _ = BindingExpressionUtilities.TrySetPathValue(source, _binding.Path, candidateValue);
                Log.Information("[BindingExpression] UpdateSource: successfully set path value: path={Path}", _binding.Path);
            }
            catch (Exception ex)
            {
                Log.Warning("[BindingExpression] UpdateSource: TrySetPathValue threw exception, ValidatesOnExceptions={ValidatesOnExceptions}, ex={Exception}",
                    _binding.ValidatesOnExceptions, ex.Message);

                if (!_binding.ValidatesOnExceptions)
                {
                    throw;
                }

                SetPersistentValidationError(
                    BindingExpressionUtilities.CreateExceptionValidationError(
                        _binding,
                        this,
                        ex,
                        _binding.UpdateSourceExceptionFilter));
                PublishValidationErrors(source);
                return;
            }

            Log.Debug("[BindingExpression] UpdateSource: clearing _persistentValidationErrors, count before={Count}", _persistentValidationErrors.Count);
            _persistentValidationErrors.Clear();
            PublishValidationErrors(source);
        }
        finally
        {
            _isUpdatingSource = false;
            Log.Debug("[BindingExpression] UpdateSource: _isUpdatingSource set to false");
        }
    }

    public void Dispose()
    {
        Log.Information("[BindingExpression] Dispose entry");

        _target.DependencyPropertyChanged -= OnTargetDependencyPropertyChanged;
        DetachLostFocusHandler();
        DetachSourceSubscriptions();
        DetachNotifyDataErrorSubscriptions();
        AttachToBindingGroup(null);
        Validation.ClearErrors(_target, this);

        Log.Information("[BindingExpression] Dispose completed");
    }

    public void OnTargetTreeChanged()
    {
        Log.Debug("[BindingExpression] OnTargetTreeChanged entry");

        RebindSourceSubscriptions();
        RebindBindingGroup();

        if (BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
        {
            Log.Debug("[BindingExpression] OnTargetTreeChanged: SupportsSourceToTarget, calling UpdateTarget");
            UpdateTarget();
            return;
        }

        if (_effectiveMode == BindingMode.OneWayToSource)
        {
            Log.Debug("[BindingExpression] OnTargetTreeChanged: OneWayToSource mode, calling UpdateSource");
            UpdateSource();
        }
        else
        {
            Log.Debug("[BindingExpression] OnTargetTreeChanged: no update triggered, effectiveMode={EffectiveMode}", _effectiveMode);
        }
    }

    private object? ResolveSource()
    {
        Log.Debug("[BindingExpression] ResolveSource entry");
        var result = BindingExpressionUtilities.ResolveSource(_target, _binding);
        Log.Debug("[BindingExpression] ResolveSource result: {Result}", result != null ? result.GetType().Name : "null");
        return result;
    }

    private void RebindSourceSubscriptions()
    {
        Log.Debug("[BindingExpression] RebindSourceSubscriptions entry");

        DetachSourceSubscriptions();
        DetachNotifyDataErrorSubscriptions();

        var source = ResolveSource();
        if (source == null)
        {
            Log.Debug("[BindingExpression] RebindSourceSubscriptions: source is null, publishing validation errors and returning");
            PublishValidationErrors(source);
            return;
        }

        Log.Debug("[BindingExpression] RebindSourceSubscriptions: source={Source}", source);

        if (string.IsNullOrWhiteSpace(_binding.Path))
        {
            Log.Debug("[BindingExpression] RebindSourceSubscriptions: path is empty, adding subscriptions with null property name");
            AddSourceSubscription(source, observedPropertyName: null);
            AddNotifyDataErrorSubscription(source, observedPropertyName: null);
            PublishValidationErrors(source);
            return;
        }

        Log.Debug("[BindingExpression] RebindSourceSubscriptions: path={Path}", _binding.Path);

        var segments = BindingExpressionUtilities.GetPathSegments(_binding.Path);
        Log.Debug("[BindingExpression] RebindSourceSubscriptions: path segments count={Count}", segments.Length);

        object? current = source;

        for (var i = 0; i < segments.Length && current != null; i++)
        {
            var observedProperty = segments[i];
            Log.Debug("[BindingExpression] RebindSourceSubscriptions: iteration i={Index}, observedProperty={ObservedProperty}", i, observedProperty);
            AddSourceSubscription(current, observedProperty);
            AddNotifyDataErrorSubscription(current, observedProperty);
            current = BindingExpressionUtilities.TryGetPropertyValue(current, observedProperty, out var next) ? next : null;
        }

        Log.Debug("[BindingExpression] RebindSourceSubscriptions: final current={Current}", current != null ? current.GetType().Name : "null");

        PublishValidationErrors(source);
    }

    private void DetachSourceSubscriptions()
    {
        Log.Debug("[BindingExpression] DetachSourceSubscriptions entry: subscription count={Count}", _sourceSubscriptions.Count);

        foreach (var subscription in _sourceSubscriptions)
        {
            if (subscription.Notifier != null && subscription.PropertyChangedHandler != null)
            {
                subscription.Notifier.PropertyChanged -= subscription.PropertyChangedHandler;
                Log.Debug("[BindingExpression] DetachSourceSubscriptions: detached INotifyPropertyChanged handler");
            }

            if (subscription.DependencyObject != null && subscription.DependencyPropertyChangedHandler != null)
            {
                subscription.DependencyObject.DependencyPropertyChanged -= subscription.DependencyPropertyChangedHandler;
                Log.Debug("[BindingExpression] DetachSourceSubscriptions: detached DependencyPropertyChanged handler");
            }
        }

        Log.Debug("[BindingExpression] DetachSourceSubscriptions: clearing _sourceSubscriptions, count={Count}", _sourceSubscriptions.Count);
        _sourceSubscriptions.Clear();
    }

    private void AddSourceSubscription(object source, string? observedPropertyName)
    {
        Log.Debug("[BindingExpression] AddSourceSubscription entry: source={Source}, observedPropertyName={ObservedPropertyName}",
            source.GetType().Name, observedPropertyName);

        var subscription = new SourceSubscription();

        if (source is INotifyPropertyChanged notifier)
        {
            Log.Debug("[BindingExpression] AddSourceSubscription: source implements INotifyPropertyChanged");
            subscription.Notifier = notifier;
            subscription.PropertyChangedHandler = (_, args) => OnObservedSourcePropertyChanged(observedPropertyName, args.PropertyName);
            notifier.PropertyChanged += subscription.PropertyChangedHandler;
        }

        if (source is DependencyObject dependencyObject)
        {
            Log.Debug("[BindingExpression] AddSourceSubscription: source is DependencyObject");
            subscription.DependencyObject = dependencyObject;
            subscription.DependencyPropertyChangedHandler = (_, args) => OnObservedSourceDependencyPropertyChanged(observedPropertyName, args.Property.Name);
            dependencyObject.DependencyPropertyChanged += subscription.DependencyPropertyChangedHandler;
        }

        if (subscription.HasHandlers)
        {
            Log.Debug("[BindingExpression] AddSourceSubscription: subscription has handlers, adding to collection");
            _sourceSubscriptions.Add(subscription);
        }
        else
        {
            Log.Debug("[BindingExpression] AddSourceSubscription: subscription has no handlers, discarding");
        }
    }

    private void AddNotifyDataErrorSubscription(object source, string? observedPropertyName)
    {
        Log.Debug("[BindingExpression] AddNotifyDataErrorSubscription entry: ValidatesOnNotifyDataErrors={ValidatesOnNotifyDataErrors}",
            _binding.ValidatesOnNotifyDataErrors);

        if (!_binding.ValidatesOnNotifyDataErrors || source is not INotifyDataErrorInfo notifier)
        {
            Log.Debug("[BindingExpression] AddNotifyDataErrorSubscription early return: not INotifyDataErrorInfo or ValidatesOnNotifyDataErrors=false");
            return;
        }

        Log.Debug("[BindingExpression] AddNotifyDataErrorSubscription: source implements INotifyDataErrorInfo");

        foreach (var existing in _notifyDataErrorSubscriptions)
        {
            if (ReferenceEquals(existing.Notifier, notifier))
            {
                Log.Debug("[BindingExpression] AddNotifyDataErrorSubscription early return: notifier already subscribed");
                return;
            }
        }

        Log.Debug("[BindingExpression] AddNotifyDataErrorSubscription: subscribing to ErrorsChanged event");

        EventHandler<DataErrorsChangedEventArgs> handler = (_, args) =>
        {
            Log.Debug("[BindingExpression] AddNotifyDataErrorSubscription handler: args.PropertyName={PropertyName}", args.PropertyName);

            if (!BindingExpressionUtilities.ShouldReactToObservedPropertyChange(observedPropertyName, args.PropertyName))
            {
                Log.Debug("[BindingExpression] AddNotifyDataErrorSubscription handler: ShouldReactToObservedPropertyChange=false, returning early");
                return;
            }

            PublishValidationErrors(ResolveSource());
        };

        notifier.ErrorsChanged += handler;
        _notifyDataErrorSubscriptions.Add(new NotifyDataErrorSubscription(notifier, handler));

        Log.Debug("[BindingExpression] AddNotifyDataErrorSubscription: subscription added, total count={Count}", _notifyDataErrorSubscriptions.Count);
    }

    private void DetachNotifyDataErrorSubscriptions()
    {
        Log.Debug("[BindingExpression] DetachNotifyDataErrorSubscriptions entry: subscription count={Count}", _notifyDataErrorSubscriptions.Count);

        foreach (var subscription in _notifyDataErrorSubscriptions)
        {
            subscription.Notifier.ErrorsChanged -= subscription.Handler;
            Log.Debug("[BindingExpression] DetachNotifyDataErrorSubscriptions: detached ErrorsChanged handler for notifier");
        }

        Log.Debug("[BindingExpression] DetachNotifyDataErrorSubscriptions: clearing _notifyDataErrorSubscriptions");
        _notifyDataErrorSubscriptions.Clear();
    }

    private void OnObservedSourcePropertyChanged(string? observedPropertyName, string? changedPropertyName)
    {
        Log.Debug("[BindingExpression] OnObservedSourcePropertyChanged entry: observedPropertyName={ObservedPropertyName}, changedPropertyName={ChangedPropertyName}",
            observedPropertyName, changedPropertyName);

        if (_effectiveMode == BindingMode.OneTime || _isUpdatingSource)
        {
            Log.Debug("[BindingExpression] OnObservedSourcePropertyChanged early return: OneTime mode or _isUpdatingSource=true, mode={Mode}, _isUpdatingSource={IsUpdatingSource}",
                _effectiveMode, _isUpdatingSource);
            return;
        }

        if (BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode) &&
            BindingExpressionUtilities.ShouldReactToObservedPropertyChange(observedPropertyName, changedPropertyName))
        {
            Log.Debug("[BindingExpression] OnObservedSourcePropertyChanged: conditions met, rebinding and updating target");
            RebindSourceSubscriptions();
            UpdateTarget();
            return;
        }

        if (_binding.ValidatesOnNotifyDataErrors)
        {
            Log.Debug("[BindingExpression] OnObservedSourcePropertyChanged: ValidatesOnNotifyDataErrors=true, publishing validation errors");
            PublishValidationErrors(ResolveSource());
        }
        else
        {
            Log.Debug("[BindingExpression] OnObservedSourcePropertyChanged: no action taken");
        }
    }

    private void OnObservedSourceDependencyPropertyChanged(string? observedPropertyName, string changedPropertyName)
    {
        Log.Debug("[BindingExpression] OnObservedSourceDependencyPropertyChanged entry: observedPropertyName={ObservedPropertyName}, changedPropertyName={ChangedPropertyName}",
            observedPropertyName, changedPropertyName);

        if (_effectiveMode == BindingMode.OneTime || _isUpdatingSource)
        {
            Log.Debug("[BindingExpression] OnObservedSourceDependencyPropertyChanged early return: OneTime mode or _isUpdatingSource=true, mode={Mode}, _isUpdatingSource={IsUpdatingSource}",
                _effectiveMode, _isUpdatingSource);
            return;
        }

        if (BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode) &&
            BindingExpressionUtilities.ShouldReactToObservedPropertyChange(observedPropertyName, changedPropertyName))
        {
            Log.Debug("[BindingExpression] OnObservedSourceDependencyPropertyChanged: conditions met, rebinding and updating target");
            RebindSourceSubscriptions();
            UpdateTarget();
            return;
        }

        if (_binding.ValidatesOnNotifyDataErrors)
        {
            Log.Debug("[BindingExpression] OnObservedSourceDependencyPropertyChanged: ValidatesOnNotifyDataErrors=true, publishing validation errors");
            PublishValidationErrors(ResolveSource());
        }
        else
        {
            Log.Debug("[BindingExpression] OnObservedSourceDependencyPropertyChanged: no action taken");
        }
    }

    private void OnTargetDependencyPropertyChanged(object? sender, DependencyPropertyChangedEventArgs e)
    {
        Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged entry: sender={Sender}, property={Property}", sender, e.Property.Name);

        if (!ReferenceEquals(e.Property, _targetProperty))
        {
            Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged: property does not match target property");

            if (_target is FrameworkElement && ReferenceEquals(e.Property, FrameworkElement.BindingGroupProperty))
            {
                Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged: BindingGroupProperty changed, rebinding");
                RebindBindingGroup();
            }

            if (UsesDataContextSource() &&
                _target is FrameworkElement &&
                ReferenceEquals(e.Property, FrameworkElement.DataContextProperty))
            {
                Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged: DataContext changed, rebinding source subscriptions");

                RebindSourceSubscriptions();
                if (BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
                {
                    Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged: SupportsSourceToTarget, calling UpdateTarget");
                    UpdateTarget();
                }
                else if (_effectiveMode == BindingMode.OneWayToSource)
                {
                    Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged: OneWayToSource, calling UpdateSource");
                    UpdateSource();
                }
            }

            return;
        }

        Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged: property matches target property");

        if (_isUpdatingTarget || !BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged early return: _isUpdatingTarget={IsUpdatingTarget}, SupportsTargetToSource={Supports}",
                _isUpdatingTarget, BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode));
            return;
        }

        if (_effectiveUpdateSourceTrigger == UpdateSourceTrigger.PropertyChanged)
        {
            Log.Information("[BindingExpression] OnTargetDependencyPropertyChanged: UpdateSourceTrigger=PropertyChanged, calling UpdateSource");
            UpdateSource();
        }
        else
        {
            Log.Debug("[BindingExpression] OnTargetDependencyPropertyChanged: UpdateSourceTrigger={Trigger}, no UpdateSource called",
                _effectiveUpdateSourceTrigger);
        }
    }

    public bool TryValidateForBindingGroup(List<ValidationError> errors)
    {
        Log.Debug("[BindingExpression] TryValidateForBindingGroup entry: errors={ErrorCount}", errors.Count);

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[BindingExpression] TryValidateForBindingGroup early return: SupportsTargetToSource=false, returning true");
            return true;
        }

        var result = TryUpdateSourceCore(applySourceUpdate: false, errors);
        Log.Debug("[BindingExpression] TryValidateForBindingGroup result: {Result}", result);
        return result;
    }

    public bool TryUpdateSourceForBindingGroup(List<ValidationError> errors)
    {
        Log.Debug("[BindingExpression] TryUpdateSourceForBindingGroup entry: errors={ErrorCount}", errors.Count);

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[BindingExpression] TryUpdateSourceForBindingGroup early return: SupportsTargetToSource=false, returning true");
            return true;
        }

        var result = TryUpdateSourceCore(applySourceUpdate: true, errors);
        Log.Information("[BindingExpression] TryUpdateSourceForBindingGroup result: {Result}", result);
        return result;
    }

    private void AttachLostFocusHandlerIfNeeded()
    {
        Log.Debug("[BindingExpression] AttachLostFocusHandlerIfNeeded entry: UpdateSourceTrigger={Trigger}, effectiveMode={Mode}",
            _effectiveUpdateSourceTrigger, _effectiveMode);

        if (_effectiveUpdateSourceTrigger != UpdateSourceTrigger.LostFocus ||
            !BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode) ||
            _target is not UIElement targetElement)
        {
            Log.Debug("[BindingExpression] AttachLostFocusHandlerIfNeeded early return: conditions not met");
            return;
        }

        Log.Debug("[BindingExpression] AttachLostFocusHandlerIfNeeded: attaching lost focus handler");

        _lostFocusHandler = (_, _) =>
        {
            Log.Debug("[BindingExpression] LostFocus handler triggered: _isUpdatingTarget={IsUpdatingTarget}", _isUpdatingTarget);

            if (!_isUpdatingTarget)
            {
                UpdateSource();
            }
        };

        targetElement.AddHandler(UIElement.LostFocusEvent, _lostFocusHandler);
        Log.Information("[BindingExpression] AttachLostFocusHandlerIfNeeded: lost focus handler attached");
    }

    private void DetachLostFocusHandler()
    {
        Log.Debug("[BindingExpression] DetachLostFocusHandler entry: _lostFocusHandler={Handler}", _lostFocusHandler != null);

        if (_lostFocusHandler == null || _target is not UIElement targetElement)
        {
            Log.Debug("[BindingExpression] DetachLostFocusHandler early return: no handler or not UIElement");
            return;
        }

        targetElement.RemoveHandler(UIElement.LostFocusEvent, _lostFocusHandler);
        _lostFocusHandler = null;
        Log.Information("[BindingExpression] DetachLostFocusHandler: handler detached and nulled");
    }

    private bool UsesDataContextSource()
    {
        var result = _binding.Source == null &&
               string.IsNullOrWhiteSpace(_binding.ElementName) &&
               _binding.RelativeSourceMode == RelativeSourceMode.None;

        Log.Debug("[BindingExpression] UsesDataContextSource: {Result}", result);
        return result;
    }

    private void ApplyTargetValue(object? value)
    {
        Log.Debug("[BindingExpression] ApplyTargetValue entry: value={Value}", value);

        if (value == null &&
            _targetProperty.PropertyType.IsValueType &&
            Nullable.GetUnderlyingType(_targetProperty.PropertyType) == null)
        {
            Log.Debug("[BindingExpression] ApplyTargetValue early return: value is null, target is non-nullable value type");
            return;
        }

        var current = _target.GetValue(_targetProperty);
        if (Equals(current, value))
        {
            Log.Debug("[BindingExpression] ApplyTargetValue early return: current={Current} equals value={Value}, no update needed", current, value);
            return;
        }

        Log.Information("[BindingExpression] ApplyTargetValue: setting target property: current={Current}, new value={Value}", current, value);
        _target.SetValue(_targetProperty, value);
    }

    private Type ResolveLeafTargetType(object source)
    {
        Log.Debug("[BindingExpression] ResolveLeafTargetType entry: source={Source}", source.GetType().Name);

        if (BindingExpressionUtilities.TryGetPathSourceAndLeafProperty(source, _binding.Path, out var leafSource, out var leafProperty) &&
            leafSource != null &&
            !string.IsNullOrWhiteSpace(leafProperty))
        {
            var property = leafSource.GetType().GetProperty(leafProperty);
            if (property != null)
            {
                Log.Debug("[BindingExpression] ResolveLeafTargetType: resolved leafProperty={LeafProperty}, type={PropertyType}", leafProperty, property.PropertyType);
                return property.PropertyType;
            }
        }

        Log.Debug("[BindingExpression] ResolveLeafTargetType: could not resolve leaf type, returning typeof(object)");
        return typeof(object);
    }

    private bool ValidateCandidateValue(object? candidateValue)
    {
        Log.Debug("[BindingExpression] ValidateCandidateValue entry: candidateValue={CandidateValue}", candidateValue);

        Log.Debug("[BindingExpression] ValidateCandidateValue: clearing _persistentValidationErrors, count before={Count}", _persistentValidationErrors.Count);
        _persistentValidationErrors.Clear();

        var hasErrors = false;
        foreach (var validationRule in _binding.ValidationRules)
        {
            var validationResult = validationRule.Validate(candidateValue, _binding.ConverterCulture ?? CultureInfo.CurrentCulture);
            if (validationResult.IsValid)
            {
                Log.Debug("[BindingExpression] ValidateCandidateValue: rule {Rule} passed", validationRule);
                continue;
            }

            Log.Debug("[BindingExpression] ValidateCandidateValue: rule {Rule} failed with error={Error}", validationRule, validationResult.ErrorContent);
            hasErrors = true;
            _persistentValidationErrors.Add(new ValidationError(validationRule, _binding, validationResult.ErrorContent));
        }

        Log.Debug("[BindingExpression] ValidateCandidateValue result: isValid={IsValid}, errorCount={ErrorCount}", !hasErrors, _persistentValidationErrors.Count);
        return _persistentValidationErrors.Count == 0;
    }

    private void SetPersistentValidationError(ValidationError validationError)
    {
        Log.Debug("[BindingExpression] SetPersistentValidationError entry: error={Error}", validationError.ErrorContent);

        Log.Debug("[BindingExpression] SetPersistentValidationError: clearing _persistentValidationErrors, count before={Count}", _persistentValidationErrors.Count);
        _persistentValidationErrors.Clear();

        Log.Information("[BindingExpression] SetPersistentValidationError: adding error={Error}", validationError.ErrorContent);
        _persistentValidationErrors.Add(validationError);
    }

    private void PublishValidationErrors(object? source)
    {
        Log.Debug("[BindingExpression] PublishValidationErrors entry: source={Source}", source != null ? source.GetType().Name : "null");

        var errors = new List<ValidationError>(_persistentValidationErrors);
        Log.Debug("[BindingExpression] PublishValidationErrors: starting with {Count} persistent errors", errors.Count);

        if (source != null)
        {
            if (_binding.ValidatesOnDataErrors)
            {
                var dataErrors = GetDataErrors(source).ToList();
                Log.Debug("[BindingExpression] PublishValidationErrors: ValidatesOnDataErrors=true, got {Count} data errors", dataErrors.Count);
                errors.AddRange(dataErrors);
            }

            if (_binding.ValidatesOnNotifyDataErrors)
            {
                var notifyDataErrors = GetNotifyDataErrors(source).ToList();
                Log.Debug("[BindingExpression] PublishValidationErrors: ValidatesOnNotifyDataErrors=true, got {Count} notify data errors", notifyDataErrors.Count);
                errors.AddRange(notifyDataErrors);
            }
        }

        if (errors.Count == 0)
        {
            Log.Information("[BindingExpression] PublishValidationErrors: no errors, clearing validation errors on target");
            Validation.ClearErrors(_target, this);
            return;
        }

        Log.Warning("[BindingExpression] PublishValidationErrors: publishing {Count} errors", errors.Count);
        Validation.SetErrors(_target, this, errors);
    }

    private IEnumerable<ValidationError> GetDataErrors(object source)
    {
        Log.Debug("[BindingExpression] GetDataErrors entry: source={Source}", source.GetType().Name);

        if (source is not IDataErrorInfo dataErrorInfo)
        {
            Log.Debug("[BindingExpression] GetDataErrors early return: source is not IDataErrorInfo");
            yield break;
        }

        Log.Debug("[BindingExpression] GetDataErrors: source is IDataErrorInfo");

        if (BindingExpressionUtilities.TryGetPathSourceAndLeafProperty(source, _binding.Path, out _, out var leafProperty) &&
            !string.IsNullOrWhiteSpace(leafProperty))
        {
            var propertyError = dataErrorInfo[leafProperty];
            if (!string.IsNullOrWhiteSpace(propertyError))
            {
                Log.Debug("[BindingExpression] GetDataErrors: leaf property error: property={Property}, error={Error}", leafProperty, propertyError);
                yield return new ValidationError(null, _binding, propertyError);
            }
        }

        if (!string.IsNullOrWhiteSpace(dataErrorInfo.Error))
        {
            Log.Debug("[BindingExpression] GetDataErrors: source error: error={Error}", dataErrorInfo.Error);
            yield return new ValidationError(null, _binding, dataErrorInfo.Error);
        }
    }

    private IEnumerable<ValidationError> GetNotifyDataErrors(object source)
    {
        Log.Debug("[BindingExpression] GetNotifyDataErrors entry: source={Source}", source.GetType().Name);

        _ = BindingExpressionUtilities.TryGetPathSourceAndLeafProperty(source, _binding.Path, out _, out var leafProperty);

        var subscriptionCount = 0;
        foreach (var subscription in _notifyDataErrorSubscriptions)
        {
            subscriptionCount++;
            Log.Debug("[BindingExpression] GetNotifyDataErrors: processing subscription {Index}", subscriptionCount);

            foreach (var error in EnumerateErrors(subscription.Notifier, leafProperty))
            {
                Log.Debug("[BindingExpression] GetNotifyDataErrors: yielding error={Error}", error);
                yield return new ValidationError(null, _binding, error);
            }
        }

        Log.Debug("[BindingExpression] GetNotifyDataErrors: processed {Count} subscriptions", subscriptionCount);
    }

    private static IEnumerable<object?> EnumerateErrors(INotifyDataErrorInfo notifier, string? leafProperty)
    {
        Log.Debug("[BindingExpression] EnumerateErrors entry: leafProperty={LeafProperty}", leafProperty);

        if (!string.IsNullOrWhiteSpace(leafProperty))
        {
            Log.Debug("[BindingExpression] EnumerateErrors: getting errors for leafProperty={LeafProperty}", leafProperty);
            foreach (var error in EnumerateErrors(notifier.GetErrors(leafProperty)))
            {
                yield return error;
            }
        }

        Log.Debug("[BindingExpression] EnumerateErrors: getting errors for string.Empty");
        foreach (var error in EnumerateErrors(notifier.GetErrors(string.Empty)))
        {
            yield return error;
        }
    }

    private static IEnumerable<object?> EnumerateErrors(IEnumerable? errors)
    {
        Log.Debug("[BindingExpression] EnumerateErrors (IEnumerable) entry: errors={Errors}", errors != null);

        if (errors == null)
        {
            Log.Debug("[BindingExpression] EnumerateErrors (IEnumerable) early return: errors is null");
            yield break;
        }

        var count = 0;
        foreach (var error in errors)
        {
            count++;
            Log.Debug("[BindingExpression] EnumerateErrors (IEnumerable): error {Count}: {Error}", count, error);
            yield return error;
        }

        Log.Debug("[BindingExpression] EnumerateErrors (IEnumerable): yielded {Count} errors", count);
    }

    private sealed class SourceSubscription
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<SourceSubscription>();

        public INotifyPropertyChanged? Notifier { get; set; }

        public PropertyChangedEventHandler? PropertyChangedHandler { get; set; }

        public DependencyObject? DependencyObject { get; set; }

        public EventHandler<DependencyPropertyChangedEventArgs>? DependencyPropertyChangedHandler { get; set; }

        public bool HasHandlers => PropertyChangedHandler != null || DependencyPropertyChangedHandler != null;

        public SourceSubscription()
        {
            Log.Debug("[BindingExpression+SourceSubscription] Constructor");
        }
    }

    private sealed class NotifyDataErrorSubscription
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<NotifyDataErrorSubscription>();

        public NotifyDataErrorSubscription(INotifyDataErrorInfo notifier, EventHandler<DataErrorsChangedEventArgs> handler)
        {
            Log.Debug("[BindingExpression+NotifyDataErrorSubscription] Constructor: notifier={Notifier}", notifier.GetType().Name);
            Notifier = notifier;
            Handler = handler;
        }

        public INotifyDataErrorInfo Notifier { get; }

        public EventHandler<DataErrorsChangedEventArgs> Handler { get; }
    }

    private bool TryUpdateSourceCore(bool applySourceUpdate, List<ValidationError> errors)
    {
        Log.Debug("[BindingExpression] TryUpdateSourceCore entry: applySourceUpdate={ApplySourceUpdate}, errors={ErrorCount}", applySourceUpdate, errors.Count);

        var source = ResolveSource();
        if (source == null)
        {
            Log.Debug("[BindingExpression] TryUpdateSourceCore early return: source is null, returning true");
            return true;
        }

        Log.Debug("[BindingExpression] TryUpdateSourceCore: source={Source}", source);

        var targetValue = _target.GetValue(_targetProperty);
        object? candidateValue = targetValue;

        Log.Debug("[BindingExpression] TryUpdateSourceCore: targetValue={TargetValue}", targetValue);

        if (_binding.Converter != null)
        {
            try
            {
                Log.Debug("[BindingExpression] TryUpdateSourceCore: applying converter");
                candidateValue = _binding.Converter.ConvertBack(
                    targetValue,
                    ResolveLeafTargetType(source),
                    _binding.ConverterParameter,
                    _binding.ConverterCulture ?? CultureInfo.CurrentCulture);
                Log.Debug("[BindingExpression] TryUpdateSourceCore: converter returned candidateValue={CandidateValue}", candidateValue);
            }
            catch (Exception ex)
            {
                Log.Warning("[BindingExpression] TryUpdateSourceCore: converter threw exception, ValidatesOnExceptions={ValidatesOnExceptions}, ex={Exception}",
                    _binding.ValidatesOnExceptions, ex.Message);

                if (!_binding.ValidatesOnExceptions)
                {
                    throw;
                }

                errors.Add(BindingExpressionUtilities.CreateExceptionValidationError(
                    _binding,
                    this,
                    ex,
                    _binding.UpdateSourceExceptionFilter));
                return false;
            }
        }

        var isValid = ValidateCandidateValue(candidateValue);
        if (!isValid)
        {
            Log.Debug("[BindingExpression] TryUpdateSourceCore: ValidateCandidateValue failed, adding {Count} errors", _persistentValidationErrors.Count);
            errors.AddRange(_persistentValidationErrors);
            return false;
        }

        Log.Debug("[BindingExpression] TryUpdateSourceCore: candidateValue={CandidateValue} passed validation", candidateValue);

        if (!applySourceUpdate)
        {
            Log.Debug("[BindingExpression] TryUpdateSourceCore: applySourceUpdate=false, returning true");
            return true;
        }

        try
        {
            Log.Debug("[BindingExpression] TryUpdateSourceCore: attempting to set path value: path={Path}", _binding.Path);
            if (!BindingExpressionUtilities.TrySetPathValue(source, _binding.Path, candidateValue))
            {
                Log.Warning("[BindingExpression] TryUpdateSourceCore: TrySetPathValue returned false");
                errors.Add(new ValidationError(null, _binding, $"Failed to assign value to path '{_binding.Path}'."));
                return false;
            }

            Log.Information("[BindingExpression] TryUpdateSourceCore: successfully set path value");
        }
        catch (Exception ex)
        {
            Log.Warning("[BindingExpression] TryUpdateSourceCore: TrySetPathValue threw exception, ValidatesOnExceptions={ValidatesOnExceptions}, ex={Exception}",
                _binding.ValidatesOnExceptions, ex.Message);

            if (!_binding.ValidatesOnExceptions)
            {
                throw;
            }

            errors.Add(BindingExpressionUtilities.CreateExceptionValidationError(
                _binding,
                this,
                ex,
                _binding.UpdateSourceExceptionFilter));
            return false;
        }

        Log.Debug("[BindingExpression] TryUpdateSourceCore returning: true");
        return true;
    }

    private void RebindBindingGroup()
    {
        Log.Debug("[BindingExpression] RebindBindingGroup entry: BindingGroupName={BindingGroupName}", _binding.BindingGroupName);
        AttachToBindingGroup(BindingExpressionUtilities.ResolveBindingGroup(_target, _binding.BindingGroupName));
    }

    private void AttachToBindingGroup(BindingGroup? bindingGroup)
    {
        Log.Debug("[BindingExpression] AttachToBindingGroup entry: bindingGroup={BindingGroup}", bindingGroup != null);

        if (ReferenceEquals(_bindingGroup, bindingGroup))
        {
            Log.Debug("[BindingExpression] AttachToBindingGroup early return: bindingGroup is same reference");
            return;
        }

        if (_bindingGroup != null)
        {
            Log.Debug("[BindingExpression] AttachToBindingGroup: unregistering from previous binding group");
            _bindingGroup.UnregisterExpression(this);
        }

        _bindingGroup = bindingGroup;
        _bindingGroup?.RegisterExpression(this);

        Log.Information("[BindingExpression] AttachToBindingGroup: attached to bindingGroup={BindingGroup}", bindingGroup != null);
    }
}
