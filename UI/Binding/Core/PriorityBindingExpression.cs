using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class PriorityBindingExpression : IBindingExpression
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PriorityBindingExpression>();

    private readonly DependencyObject _target;
    private readonly DependencyProperty _targetProperty;
    private readonly PriorityBinding _priorityBinding;
    private readonly BindingMode _effectiveMode;
    private readonly UpdateSourceTrigger _effectiveUpdateSourceTrigger;
    private readonly List<ChildSubscription> _childSubscriptions = new();
    private readonly List<ValidationError> _persistentValidationErrors = new();
    private EventHandler<FocusChangedRoutedEventArgs>? _lostFocusHandler;
    private bool _isUpdatingTarget;
    private bool _isUpdatingSource;
    private int _activeBindingIndex = -1;
    private BindingGroup? _bindingGroup;

    public PriorityBindingExpression(DependencyObject target, DependencyProperty targetProperty, PriorityBinding priorityBinding)
    {
        Log.Debug("[PriorityBindingExpression] Constructor entry: target={Target}, targetProperty={TargetProperty}, priorityBinding={PriorityBinding}",
            target, targetProperty.Name, priorityBinding);

        _target = target;
        _targetProperty = targetProperty;
        _priorityBinding = priorityBinding;
        _effectiveMode = BindingExpressionUtilities.ResolveEffectiveMode(priorityBinding, target, targetProperty);
        _effectiveUpdateSourceTrigger = BindingExpressionUtilities.ResolveEffectiveUpdateSourceTrigger(priorityBinding, target, targetProperty);

        Log.Debug("[PriorityBindingExpression] Resolved effectiveMode={EffectiveMode}, effectiveUpdateSourceTrigger={EffectiveUpdateSourceTrigger}",
            _effectiveMode, _effectiveUpdateSourceTrigger);

        _target.DependencyPropertyChanged += OnTargetDependencyPropertyChanged;
        AttachLostFocusHandlerIfNeeded();
        RebindSourceSubscriptions();
        RebindBindingGroup();

        if (_effectiveMode == BindingMode.OneWayToSource)
        {
            Log.Debug("[PriorityBindingExpression] Constructor: effectiveMode is OneWayToSource, calling UpdateSource");
            UpdateSource();
        }
        else
        {
            Log.Debug("[PriorityBindingExpression] Constructor: effectiveMode is {EffectiveMode}, calling UpdateTarget", _effectiveMode);
            UpdateTarget();
        }

        Log.Information("[PriorityBindingExpression] PriorityBindingExpression created: target={TargetType}, property={PropertyName}, activeBindingIndex={ActiveBindingIndex}",
            target.GetType().Name, targetProperty.Name, _activeBindingIndex);
    }

    public DependencyObject Target => _target;

    public DependencyProperty TargetProperty => _targetProperty;

    public BindingBase Binding => _priorityBinding;

    public void UpdateTarget()
    {
        Log.Debug("[PriorityBindingExpression] UpdateTarget entry: activeBindingIndex={ActiveBindingIndex}", _activeBindingIndex);

        if (!BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
        {
            Log.Debug("[PriorityBindingExpression] UpdateTarget early return: SupportsSourceToTarget=false, effectiveMode={EffectiveMode}", _effectiveMode);
            return;
        }

        _isUpdatingTarget = true;
        try
        {
            Log.Debug("[PriorityBindingExpression] UpdateTarget: setting _isUpdatingTarget=true");

            _activeBindingIndex = -1;
            _persistentValidationErrors.Clear();

            Log.Debug("[PriorityBindingExpression] UpdateTarget: cleared activeBindingIndex and persistentValidationErrors, bindingsCount={BindingsCount}",
                _priorityBinding.Bindings.Count);

            for (var i = 0; i < _priorityBinding.Bindings.Count; i++)
            {
                Log.Debug("[PriorityBindingExpression] UpdateTarget loop: i={Index}, checking binding", i);

                if (!TryResolveBindingValue(_priorityBinding.Bindings[i], out var resolvedValue))
                {
                    Log.Debug("[PriorityBindingExpression] UpdateTarget: TryResolveBindingValue returned false for binding i={Index}, continuing", i);
                    continue;
                }

                _activeBindingIndex = i;
                Log.Debug("[PriorityBindingExpression] UpdateTarget: resolved binding at i={Index}, applying target value", i);

                ApplyTargetValue(resolvedValue);
                Validation.ClearErrors(_target, this);
                Log.Information("[PriorityBindingExpression] UpdateTarget success: activeBindingIndex={ActiveBindingIndex}, value applied", i);
                return;
            }

            Log.Warning("[PriorityBindingExpression] UpdateTarget: no binding resolved a value, applying FallbackValue");
            ApplyTargetValue(_priorityBinding.FallbackValue);
            _persistentValidationErrors.Add(new ValidationError(null, _priorityBinding, "PriorityBinding could not resolve a value."));
            Validation.SetErrors(_target, this, new List<ValidationError>(_persistentValidationErrors));
        }
        finally
        {
            _isUpdatingTarget = false;
            Log.Debug("[PriorityBindingExpression] UpdateTarget: setting _isUpdatingTarget=false, completed");
        }
    }

    public void UpdateSource()
    {
        Log.Debug("[PriorityBindingExpression] UpdateSource entry: activeBindingIndex={ActiveBindingIndex}", _activeBindingIndex);

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[PriorityBindingExpression] UpdateSource early return: SupportsTargetToSource=false, effectiveMode={EffectiveMode}", _effectiveMode);
            return;
        }

        _isUpdatingSource = true;
        try
        {
            Log.Debug("[PriorityBindingExpression] UpdateSource: setting _isUpdatingSource=true");

            var errors = new List<ValidationError>();
            if (!TryUpdateSourceCore(applySourceUpdates: true, errors))
            {
                Log.Warning("[PriorityBindingExpression] UpdateSource: TryUpdateSourceCore returned false, errorsCount={ErrorsCount}", errors.Count);
                Validation.SetErrors(_target, this, errors);
                return;
            }

            Validation.ClearErrors(_target, this);
            Log.Information("[PriorityBindingExpression] UpdateSource success: source updated for activeBindingIndex={ActiveBindingIndex}", _activeBindingIndex);
        }
        finally
        {
            _isUpdatingSource = false;
            Log.Debug("[PriorityBindingExpression] UpdateSource: setting _isUpdatingSource=false, completed");
        }
    }

    public void OnTargetTreeChanged()
    {
        Log.Debug("[PriorityBindingExpression] OnTargetTreeChanged entry");

        RebindSourceSubscriptions();
        RebindBindingGroup();

        if (BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
        {
            Log.Debug("[PriorityBindingExpression] OnTargetTreeChanged: SupportsSourceToTarget=true, calling UpdateTarget");
            UpdateTarget();
            return;
        }

        if (_effectiveMode == BindingMode.OneWayToSource)
        {
            Log.Debug("[PriorityBindingExpression] OnTargetTreeChanged: effectiveMode is OneWayToSource, calling UpdateSource");
            UpdateSource();
        }

        Log.Debug("[PriorityBindingExpression] OnTargetTreeChanged completed");
    }

    public bool TryValidateForBindingGroup(List<ValidationError> errors)
    {
        Log.Debug("[PriorityBindingExpression] TryValidateForBindingGroup entry: effectiveMode={EffectiveMode}", _effectiveMode);

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[PriorityBindingExpression] TryValidateForBindingGroup early return: SupportsTargetToSource=false, returning true");
            return true;
        }

        var result = TryUpdateSourceCore(applySourceUpdates: false, errors);
        Log.Debug("[PriorityBindingExpression] TryValidateForBindingGroup result: {Result}, errorsCount={ErrorsCount}", result, errors.Count);
        return result;
    }

    public bool TryUpdateSourceForBindingGroup(List<ValidationError> errors)
    {
        Log.Debug("[PriorityBindingExpression] TryUpdateSourceForBindingGroup entry: effectiveMode={EffectiveMode}", _effectiveMode);

        if (!BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[PriorityBindingExpression] TryUpdateSourceForBindingGroup early return: SupportsTargetToSource=false, returning true");
            return true;
        }

        var result = TryUpdateSourceCore(applySourceUpdates: true, errors);
        Log.Debug("[PriorityBindingExpression] TryUpdateSourceForBindingGroup result: {Result}, errorsCount={ErrorsCount}", result, errors.Count);
        return result;
    }

    public void Dispose()
    {
        Log.Debug("[PriorityBindingExpression] Dispose entry: activeBindingIndex={ActiveBindingIndex}, childSubscriptionsCount={ChildSubscriptionsCount}",
            _activeBindingIndex, _childSubscriptions.Count);

        _target.DependencyPropertyChanged -= OnTargetDependencyPropertyChanged;
        DetachLostFocusHandler();
        DetachSourceSubscriptions();
        AttachToBindingGroup(null);
        Validation.ClearErrors(_target, this);

        Log.Information("[PriorityBindingExpression] Dispose completed");
    }

    private bool TryUpdateSourceCore(bool applySourceUpdates, List<ValidationError> errors)
    {
        Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore entry: applySourceUpdates={ApplySourceUpdates}", applySourceUpdates);

        var activeBinding = GetActiveBinding();
        Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: GetActiveBinding returned {ActiveBinding}, activeBindingIndex={ActiveBindingIndex}",
            activeBinding != null, _activeBindingIndex);

        if (activeBinding == null)
        {
            Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: activeBinding is null, calling UpdateTarget to resolve");
            UpdateTarget();
            activeBinding = GetActiveBinding();
            Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: after UpdateTarget, activeBinding={ActiveBinding}", activeBinding != null);
        }

        if (activeBinding == null)
        {
            errors.Add(new ValidationError(null, _priorityBinding, "PriorityBinding has no active child binding to update source."));
            Log.Warning("[PriorityBindingExpression] TryUpdateSourceCore: no active binding after resolution, returning false");
            return false;
        }

        var source = BindingExpressionUtilities.ResolveSource(_target, activeBinding);
        Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: ResolveSource returned {Source}", source != null);

        if (source == null)
        {
            Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: source is null, returning true (no-op)");
            return true;
        }

        object? candidateValue = _target.GetValue(_targetProperty);
        Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: candidateValue={CandidateValue}", candidateValue);

        if (activeBinding.Converter != null)
        {
            Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: using converter {ConverterType}", activeBinding.Converter.GetType().Name);

            try
            {
                candidateValue = activeBinding.Converter.ConvertBack(
                    candidateValue,
                    ResolveLeafTargetType(source, activeBinding),
                    activeBinding.ConverterParameter,
                    activeBinding.ConverterCulture ?? CultureInfo.CurrentCulture);

                Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: ConvertBack succeeded, converted value={CandidateValue}", candidateValue);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[PriorityBindingExpression] TryUpdateSourceCore: ConvertBack threw exception");

                if (!activeBinding.ValidatesOnExceptions)
                {
                    Log.Warning("[PriorityBindingExpression] TryUpdateSourceCore: ValidatesOnExceptions=false, rethrowing exception");
                    throw;
                }

                errors.Add(BindingExpressionUtilities.CreateExceptionValidationError(
                    activeBinding,
                    this,
                    ex,
                    activeBinding.UpdateSourceExceptionFilter ?? _priorityBinding.UpdateSourceExceptionFilter));

                Log.Warning("[PriorityBindingExpression] TryUpdateSourceCore: ConvertBack failed, added exception validation error, returning false");
                return false;
            }
        }

        Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: validating with {ValidationRulesCount} validation rules", activeBinding.ValidationRules.Count);

        foreach (var validationRule in activeBinding.ValidationRules)
        {
            var validationResult = validationRule.Validate(candidateValue, activeBinding.ConverterCulture ?? CultureInfo.CurrentCulture);
            if (!validationResult.IsValid)
            {
                Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: validation rule {RuleType} failed: {ErrorContent}",
                    validationRule.GetType().Name, validationResult.ErrorContent);
                errors.Add(new ValidationError(validationRule, activeBinding, validationResult.ErrorContent));
            }
        }

        if (errors.Count > 0 || !applySourceUpdates)
        {
            Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: errors.Count={ErrorsCount}, applySourceUpdates={ApplySourceUpdates}, returning {Result}",
                errors.Count, applySourceUpdates, errors.Count == 0);
            return errors.Count == 0;
        }

        try
        {
            Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: attempting to set path '{Path}' on source", activeBinding.Path);

            if (!BindingExpressionUtilities.TrySetPathValue(source, activeBinding.Path, candidateValue))
            {
                errors.Add(new ValidationError(null, activeBinding, $"Failed to assign value to path '{activeBinding.Path}'."));
                Log.Warning("[PriorityBindingExpression] TryUpdateSourceCore: TrySetPathValue returned false for path '{Path}'", activeBinding.Path);
                return false;
            }

            Log.Information("[PriorityBindingExpression] TryUpdateSourceCore: successfully set path '{Path}'", activeBinding.Path);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[PriorityBindingExpression] TryUpdateSourceCore: TrySetPathValue threw exception");

            if (!activeBinding.ValidatesOnExceptions)
            {
                Log.Warning("[PriorityBindingExpression] TryUpdateSourceCore: ValidatesOnExceptions=false, rethrowing exception");
                throw;
            }

            errors.Add(BindingExpressionUtilities.CreateExceptionValidationError(
                activeBinding,
                this,
                ex,
                activeBinding.UpdateSourceExceptionFilter ?? _priorityBinding.UpdateSourceExceptionFilter));

            Log.Warning("[PriorityBindingExpression] TryUpdateSourceCore: TrySetPathValue failed, added exception validation error, returning false");
            return false;
        }

        Log.Debug("[PriorityBindingExpression] TryUpdateSourceCore: returning true");
        return true;
    }

    private void RebindSourceSubscriptions()
    {
        Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions entry: childSubscriptionsCount={ChildSubscriptionsCount}",
            _childSubscriptions.Count);

        DetachSourceSubscriptions();

        Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions: detached existing subscriptions, bindingsCount={BindingsCount}",
            _priorityBinding.Bindings.Count);

        foreach (var binding in _priorityBinding.Bindings)
        {
            var source = BindingExpressionUtilities.ResolveSource(_target, binding);
            Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions: binding, resolved source={Source}", source != null);

            if (source == null)
            {
                Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions: source is null for binding, skipping");
                continue;
            }

            if (string.IsNullOrWhiteSpace(binding.Path))
            {
                Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions: binding.Path is empty, adding subscription without path");
                AddSourceSubscription(source, null);
                continue;
            }

            var segments = BindingExpressionUtilities.GetPathSegments(binding.Path);
            Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions: path='{Path}', segmentsCount={SegmentsCount}",
                binding.Path, segments.Length);

            object? current = source;
            for (var i = 0; i < segments.Length && current != null; i++)
            {
                var observedProperty = segments[i];
                Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions: segment i={Index}, property='{Property}'", i, observedProperty);

                AddSourceSubscription(current, observedProperty);
                current = BindingExpressionUtilities.TryGetPropertyValue(current, observedProperty, out var next) ? next : null;
                Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions: moved to next={Next}, i={Index}", current != null, i);
            }
        }

        Log.Debug("[PriorityBindingExpression] RebindSourceSubscriptions completed: new childSubscriptionsCount={ChildSubscriptionsCount}",
            _childSubscriptions.Count);
    }

    private void AddSourceSubscription(object source, string? observedPropertyName)
    {
        Log.Debug("[PriorityBindingExpression] AddSourceSubscription entry: source={SourceType}, observedPropertyName={ObservedPropertyName}",
            source.GetType().Name, observedPropertyName ?? "(null)");

        if (source is INotifyPropertyChanged notifier)
        {
            Log.Debug("[PriorityBindingExpression] AddSourceSubscription: source implements INotifyPropertyChanged");

            PropertyChangedEventHandler handler = (_, args) =>
            {
                Log.Debug("[PriorityBindingExpression] AddSourceSubscription PropertyChanged handler: effectiveMode={EffectiveMode}, isUpdatingSource={IsUpdatingSource}, propertyName={PropertyName}",
                    _effectiveMode, _isUpdatingSource, args.PropertyName);

                if (_effectiveMode == BindingMode.OneTime || _isUpdatingSource)
                {
                    Log.Debug("[PriorityBindingExpression] AddSourceSubscription PropertyChanged: early return due to OneTime mode or isUpdatingSource");
                    return;
                }

                if (!BindingExpressionUtilities.ShouldReactToObservedPropertyChange(observedPropertyName, args.PropertyName))
                {
                    Log.Debug("[PriorityBindingExpression] AddSourceSubscription PropertyChanged: ShouldReactToObservedPropertyChange=false, returning");
                    return;
                }

                Log.Debug("[PriorityBindingExpression] AddSourceSubscription PropertyChanged: reacting to property change");
                RebindSourceSubscriptions();
                UpdateTarget();
            };

            notifier.PropertyChanged += handler;
            _childSubscriptions.Add(new ChildSubscription(notifier, handler));
            Log.Debug("[PriorityBindingExpression] AddSourceSubscription: added INotifyPropertyChanged subscription");
        }

        if (source is DependencyObject dependencyObject)
        {
            Log.Debug("[PriorityBindingExpression] AddSourceSubscription: source is DependencyObject");

            EventHandler<DependencyPropertyChangedEventArgs> handler = (_, args) =>
            {
                Log.Debug("[PriorityBindingExpression] AddSourceSubscription DependencyPropertyChanged handler: effectiveMode={EffectiveMode}, isUpdatingSource={IsUpdatingSource}, propertyName={PropertyName}",
                    _effectiveMode, _isUpdatingSource, args.Property.Name);

                if (_effectiveMode == BindingMode.OneTime || _isUpdatingSource)
                {
                    Log.Debug("[PriorityBindingExpression] AddSourceSubscription DependencyPropertyChanged: early return due to OneTime mode or isUpdatingSource");
                    return;
                }

                if (!BindingExpressionUtilities.ShouldReactToObservedPropertyChange(observedPropertyName, args.Property.Name))
                {
                    Log.Debug("[PriorityBindingExpression] AddSourceSubscription DependencyPropertyChanged: ShouldReactToObservedPropertyChange=false, returning");
                    return;
                }

                Log.Debug("[PriorityBindingExpression] AddSourceSubscription DependencyPropertyChanged: reacting to property change");
                RebindSourceSubscriptions();
                UpdateTarget();
            };

            dependencyObject.DependencyPropertyChanged += handler;
            _childSubscriptions.Add(new ChildSubscription(dependencyObject, handler));
            Log.Debug("[PriorityBindingExpression] AddSourceSubscription: added DependencyPropertyChanged subscription");
        }
    }

    private void DetachSourceSubscriptions()
    {
        Log.Debug("[PriorityBindingExpression] DetachSourceSubscriptions entry: count={Count}", _childSubscriptions.Count);

        foreach (var subscription in _childSubscriptions)
        {
            subscription.Detach();
        }

        _childSubscriptions.Clear();
        Log.Debug("[PriorityBindingExpression] DetachSourceSubscriptions: all subscriptions detached and cleared");
    }

    private void OnTargetDependencyPropertyChanged(object? sender, DependencyPropertyChangedEventArgs e)
    {
        Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged entry: property={PropertyName}", e.Property?.Name);

        if (!ReferenceEquals(e.Property, _targetProperty))
        {
            Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: property does not match targetProperty");

            if (_target is FrameworkElement && ReferenceEquals(e.Property, FrameworkElement.BindingGroupProperty))
            {
                Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: BindingGroupProperty changed, rebinding");
                RebindBindingGroup();
            }

            if (UsesDataContextSource() &&
                _target is FrameworkElement &&
                ReferenceEquals(e.Property, FrameworkElement.DataContextProperty))
            {
                Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: DataContextProperty changed and uses DataContext source");
                RebindSourceSubscriptions();

                if (BindingExpressionUtilities.SupportsSourceToTarget(_effectiveMode))
                {
                    Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: SupportsSourceToTarget=true, calling UpdateTarget");
                    UpdateTarget();
                }
                else if (_effectiveMode == BindingMode.OneWayToSource)
                {
                    Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: effectiveMode is OneWayToSource, calling UpdateSource");
                    UpdateSource();
                }
            }

            Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: property mismatch, returning early");
            return;
        }

        Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: property matches targetProperty, isUpdatingTarget={IsUpdatingTarget}", _isUpdatingTarget);

        if (_isUpdatingTarget || !BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode))
        {
            Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: early return due to isUpdatingTarget or not supporting TargetToSource");
            return;
        }

        Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: effectiveUpdateSourceTrigger={EffectiveUpdateSourceTrigger}",
            _effectiveUpdateSourceTrigger);

        if (_effectiveUpdateSourceTrigger == UpdateSourceTrigger.PropertyChanged)
        {
            Log.Debug("[PriorityBindingExpression] OnTargetDependencyPropertyChanged: UpdateSourceTrigger is PropertyChanged, calling UpdateSource");
            UpdateSource();
        }
    }

    private bool UsesDataContextSource()
    {
        Log.Debug("[PriorityBindingExpression] UsesDataContextSource entry");

        foreach (var binding in _priorityBinding.Bindings)
        {
            if (binding.Source != null ||
                !string.IsNullOrWhiteSpace(binding.ElementName) ||
                binding.RelativeSourceMode != RelativeSourceMode.None)
            {
                Log.Debug("[PriorityBindingExpression] UsesDataContextSource: binding has explicit source, elementName, or RelativeSource, returning false");
                return false;
            }
        }

        Log.Debug("[PriorityBindingExpression] UsesDataContextSource: all bindings use DataContext, returning true");
        return true;
    }

    private Binding? GetActiveBinding()
    {
        Log.Debug("[PriorityBindingExpression] GetActiveBinding entry: activeBindingIndex={ActiveBindingIndex}, bindingsCount={BindingsCount}",
            _activeBindingIndex, _priorityBinding.Bindings.Count);

        if (_activeBindingIndex >= 0 && _activeBindingIndex < _priorityBinding.Bindings.Count)
        {
            var binding = _priorityBinding.Bindings[_activeBindingIndex];
            Log.Debug("[PriorityBindingExpression] GetActiveBinding: returning binding at index {Index}", _activeBindingIndex);
            return binding;
        }

        Log.Debug("[PriorityBindingExpression] GetActiveBinding: index out of range, returning null");
        return null;
    }

    private bool TryResolveBindingValue(Binding binding, out object? resolvedValue)
    {
        Log.Debug("[PriorityBindingExpression] TryResolveBindingValue entry: bindingPath={BindingPath}", binding.Path);

        var source = BindingExpressionUtilities.ResolveSource(_target, binding);
        Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: ResolveSource returned {Source}", source != null);

        if (source == null)
        {
            resolvedValue = null;
            Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: source is null, returning false");
            return false;
        }

        var value = BindingExpressionUtilities.ResolvePathValue(source, binding.Path);
        Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: resolved value={Value}", value);

        if (binding.Converter != null)
        {
            Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: using converter {ConverterType}", binding.Converter.GetType().Name);

            try
            {
                value = binding.Converter.Convert(
                    value,
                    _targetProperty.PropertyType,
                    binding.ConverterParameter,
                    binding.ConverterCulture ?? CultureInfo.CurrentCulture);

                Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: Convert succeeded, value={Value}", value);
            }
            catch (Exception ex)
            {
                Log.Error(ex, "[PriorityBindingExpression] TryResolveBindingValue: Convert threw exception");

                if (!binding.ValidatesOnExceptions)
                {
                    Log.Warning("[PriorityBindingExpression] TryResolveBindingValue: ValidatesOnExceptions=false, rethrowing");
                    throw;
                }

                _persistentValidationErrors.Add(BindingExpressionUtilities.CreateExceptionValidationError(
                    binding,
                    this,
                    ex,
                    binding.UpdateSourceExceptionFilter ?? _priorityBinding.UpdateSourceExceptionFilter));

                resolvedValue = null;
                Log.Warning("[PriorityBindingExpression] TryResolveBindingValue: Convert failed, added exception validation error, returning false");
                return false;
            }
        }

        if (value == null)
        {
            Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: value is null, checking TargetNullValue/FallbackValue");
            value = binding.TargetNullValue ?? binding.FallbackValue;
            Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: after fallback, value={Value}", value);
        }

        if (value == null &&
            _targetProperty.PropertyType.IsValueType &&
            Nullable.GetUnderlyingType(_targetProperty.PropertyType) == null)
        {
            Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: value is null, target property is non-nullable value type, returning false");
            resolvedValue = null;
            return false;
        }

        if (value != null && !_targetProperty.PropertyType.IsInstanceOfType(value))
        {
            Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: value type {ValueType} is not instance of target property type {TargetType}",
                value.GetType().Name, _targetProperty.PropertyType.Name);
            resolvedValue = null;
            return false;
        }

        resolvedValue = value;
        Log.Debug("[PriorityBindingExpression] TryResolveBindingValue: returning true, resolvedValue={ResolvedValue}", resolvedValue);
        return true;
    }

    private void ApplyTargetValue(object? value)
    {
        Log.Debug("[PriorityBindingExpression] ApplyTargetValue entry: value={Value}", value);

        if (value == null &&
            _targetProperty.PropertyType.IsValueType &&
            Nullable.GetUnderlyingType(_targetProperty.PropertyType) == null)
        {
            Log.Debug("[PriorityBindingExpression] ApplyTargetValue: value is null, target property is non-nullable value type, returning early");
            return;
        }

        var current = _target.GetValue(_targetProperty);
        Log.Debug("[PriorityBindingExpression] ApplyTargetValue: current={Current}", current);

        if (Equals(current, value))
        {
            Log.Debug("[PriorityBindingExpression] ApplyTargetValue: current equals value, skipping set");
            return;
        }

        _target.SetValue(_targetProperty, value);
        Log.Information("[PriorityBindingExpression] ApplyTargetValue: set target property to value={Value}", value);
    }

    private static Type ResolveLeafTargetType(object source, Binding binding)
    {
        Log.Debug("[PriorityBindingExpression] ResolveLeafTargetType entry: source={SourceType}, path={Path}",
            source.GetType().Name, binding.Path);

        if (BindingExpressionUtilities.TryGetPathSourceAndLeafProperty(source, binding.Path, out var leafSource, out var leafProperty) &&
            leafSource != null &&
            !string.IsNullOrWhiteSpace(leafProperty))
        {
            var property = leafSource.GetType().GetProperty(leafProperty);
            if (property != null)
            {
                Log.Debug("[PriorityBindingExpression] ResolveLeafTargetType: found property type={PropertyType}", property.PropertyType.Name);
                return property.PropertyType;
            }
        }

        Log.Debug("[PriorityBindingExpression] ResolveLeafTargetType: could not resolve leaf property, returning typeof(object)");
        return typeof(object);
    }

    private void AttachLostFocusHandlerIfNeeded()
    {
        Log.Debug("[PriorityBindingExpression] AttachLostFocusHandlerIfNeeded entry: effectiveUpdateSourceTrigger={EffectiveUpdateSourceTrigger}",
            _effectiveUpdateSourceTrigger);

        if (_effectiveUpdateSourceTrigger != UpdateSourceTrigger.LostFocus ||
            !BindingExpressionUtilities.SupportsTargetToSource(_effectiveMode) ||
            _target is not UIElement targetElement)
        {
            Log.Debug("[PriorityBindingExpression] AttachLostFocusHandlerIfNeeded: conditions not met (trigger != LostFocus or not supporting TargetToSource or target is not UIElement), returning early");
            return;
        }

        Log.Debug("[PriorityBindingExpression] AttachLostFocusHandlerIfNeeded: attaching lost focus handler");

        _lostFocusHandler = (_, _) =>
        {
            Log.Debug("[PriorityBindingExpression] LostFocus handler: isUpdatingTarget={IsUpdatingTarget}", _isUpdatingTarget);

            if (!_isUpdatingTarget)
            {
                Log.Debug("[PriorityBindingExpression] LostFocus handler: calling UpdateSource");
                UpdateSource();
            }
        };

        targetElement.AddHandler(UIElement.LostFocusEvent, _lostFocusHandler);
        Log.Information("[PriorityBindingExpression] AttachLostFocusHandlerIfNeeded: lost focus handler attached");
    }

    private void DetachLostFocusHandler()
    {
        Log.Debug("[PriorityBindingExpression] DetachLostFocusHandler entry: lostFocusHandler={HandlerExists}, targetIsUIElement={IsUIElement}",
            _lostFocusHandler != null, _target is UIElement);

        if (_lostFocusHandler == null || _target is not UIElement targetElement)
        {
            Log.Debug("[PriorityBindingExpression] DetachLostFocusHandler: handler is null or target is not UIElement, returning early");
            return;
        }

        targetElement.RemoveHandler(UIElement.LostFocusEvent, _lostFocusHandler);
        _lostFocusHandler = null;
        Log.Information("[PriorityBindingExpression] DetachLostFocusHandler: handler detached and nulled");
    }

    private void RebindBindingGroup()
    {
        Log.Debug("[PriorityBindingExpression] RebindBindingGroup entry");
        var bindingGroup = BindingExpressionUtilities.ResolveBindingGroup(_target, _priorityBinding.BindingGroupName);
        Log.Debug("[PriorityBindingExpression] RebindBindingGroup: resolved bindingGroup={BindingGroupName}", bindingGroup?.Name ?? "(null)");
        AttachToBindingGroup(bindingGroup);
    }

    private void AttachToBindingGroup(BindingGroup? bindingGroup)
    {
        Log.Debug("[PriorityBindingExpression] AttachToBindingGroup entry: bindingGroup={BindingGroupName}", bindingGroup?.Name ?? "(null)");

        if (ReferenceEquals(_bindingGroup, bindingGroup))
        {
            Log.Debug("[PriorityBindingExpression] AttachToBindingGroup: binding group reference unchanged, returning early");
            return;
        }

        if (_bindingGroup != null)
        {
            Log.Debug("[PriorityBindingExpression] AttachToBindingGroup: unregistering from current binding group");
            _bindingGroup.UnregisterExpression(this);
        }

        _bindingGroup = bindingGroup;
        _bindingGroup?.RegisterExpression(this);

        Log.Information("[PriorityBindingExpression] AttachToBindingGroup: attached to binding group={BindingGroupName}", bindingGroup?.Name ?? "(null)");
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
            Log.Debug("[ChildSubscription] Constructor (INotifyPropertyChanged) entry: notifier={NotifierType}", notifier.GetType().Name);

            _notifier = notifier;
            _propertyChangedHandler = propertyChangedHandler;

            Log.Debug("[ChildSubscription] Constructor (INotifyPropertyChanged) completed");
        }

        public ChildSubscription(DependencyObject dependencyObject, EventHandler<DependencyPropertyChangedEventArgs> dependencyPropertyChangedHandler)
        {
            Log.Debug("[ChildSubscription] Constructor (DependencyObject) entry: dependencyObject={DependencyObjectType}",
                dependencyObject.GetType().Name);

            _dependencyObject = dependencyObject;
            _dependencyPropertyChangedHandler = dependencyPropertyChangedHandler;

            Log.Debug("[ChildSubscription] Constructor (DependencyObject) completed");
        }

        public void Detach()
        {
            Log.Debug("[ChildSubscription] Detach entry: notifier={NotifierExists}, propertyChangedHandler={HandlerExists}, dependencyObject={DependencyObjectExists}, dependencyPropertyChangedHandler={HandlerExists}",
                _notifier != null, _propertyChangedHandler != null, _dependencyObject != null, _dependencyPropertyChangedHandler != null);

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
}
