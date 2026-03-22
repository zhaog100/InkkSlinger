using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class DynamicResourceReferenceExpression
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DynamicResourceReferenceExpression>();

    public DynamicResourceReferenceExpression(object key)
    {
        Log.Debug("[ResourceReferenceExpressions] DynamicResourceReferenceExpression constructor entered with key={Key}", key);
        Key = key ?? throw new ArgumentNullException(nameof(key));
        Log.Debug("[ResourceReferenceExpressions] DynamicResourceReferenceExpression constructor completed with key={Key}", key);
    }

    public object Key { get; }
}

internal static class ResourceReferenceResolver
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(ResourceReferenceResolver));

    public static bool TryResolve(
        DependencyObject target,
        DependencyProperty property,
        object? candidateValue,
        out object? resolvedValue)
    {
        Log.Debug("[ResourceReferenceExpressions] TryResolve entered with target={TargetType}, property={PropertyName}, candidateValue={CandidateValue}", target?.GetType().Name, property?.Name, candidateValue);
        resolvedValue = candidateValue;
        if (candidateValue is not DynamicResourceReferenceExpression dynamicReference)
        {
            Log.Debug("[ResourceReferenceExpressions] TryResolve early exit: candidateValue is not DynamicResourceReferenceExpression, returning true");
            return true;
        }

        Log.Debug("[ResourceReferenceExpressions] TryResolve detected DynamicResourceReferenceExpression with key={Key}", dynamicReference.Key);
        if (target is not FrameworkElement frameworkElement)
        {
            Log.Error("[ResourceReferenceExpressions] TryResolve throwing InvalidOperationException: target is not FrameworkElement, targetType={TargetType}", target?.GetType().Name);
            throw new InvalidOperationException(
                $"DynamicResource for '{target.GetType().Name}.{property.Name}' requires a FrameworkElement target.");
        }

        if (!frameworkElement.TryFindResource(dynamicReference.Key, out var resource))
        {
            Log.Warning("[ResourceReferenceExpressions] TryResolve resource not found, setting UnsetValue for key={Key}", dynamicReference.Key);
            resolvedValue = DependencyObject.UnsetValue;
            return false;
        }

        Log.Debug("[ResourceReferenceExpressions] TryResolve resource found for key={Key}, coercing to type={TargetType}", dynamicReference.Key, property.PropertyType.Name);
        resolvedValue = Coerce(resource, property.PropertyType, $"{target.GetType().Name}.{property.Name}");
        Log.Information("[ResourceReferenceExpressions] TryResolve completed successfully for key={Key}", dynamicReference.Key);
        return true;
    }

    public static bool TryResolveForType(
        FrameworkElement? scope,
        object? candidateValue,
        Type targetType,
        string location,
        out object? resolvedValue)
    {
        Log.Debug("[ResourceReferenceExpressions] TryResolveForType entered with scope={ScopeType}, candidateValue={CandidateValue}, targetType={TargetType}, location={Location}", scope?.GetType().Name, candidateValue, targetType.Name, location);
        resolvedValue = candidateValue;
        if (candidateValue is not DynamicResourceReferenceExpression dynamicReference)
        {
            Log.Debug("[ResourceReferenceExpressions] TryResolveForType early exit: candidateValue is not DynamicResourceReferenceExpression, returning true");
            return true;
        }

        Log.Debug("[ResourceReferenceExpressions] TryResolveForType detected DynamicResourceReferenceExpression with key={Key}", dynamicReference.Key);
        if (scope == null)
        {
            Log.Error("[ResourceReferenceExpressions] TryResolveForType throwing InvalidOperationException: scope is null for location={Location}", location);
            throw new InvalidOperationException(
                $"DynamicResource for '{location}' requires a FrameworkElement scope.");
        }

        if (!scope.TryFindResource(dynamicReference.Key, out var resource))
        {
            Log.Warning("[ResourceReferenceExpressions] TryResolveForType resource not found, setting UnsetValue for key={Key}", dynamicReference.Key);
            resolvedValue = DependencyObject.UnsetValue;
            return false;
        }

        Log.Debug("[ResourceReferenceExpressions] TryResolveForType resource found for key={Key}, coercing to type={TargetType}", dynamicReference.Key, targetType.Name);
        resolvedValue = Coerce(resource, targetType, location);
        Log.Information("[ResourceReferenceExpressions] TryResolveForType completed successfully for key={Key}", dynamicReference.Key);
        return true;
    }

    public static object? Coerce(object? resourceValue, Type targetType, string location)
    {
        Log.Debug("[ResourceReferenceExpressions] Coerce entered with resourceValue={ResourceValueType}, targetType={TargetType}, location={Location}", resourceValue?.GetType().Name, targetType.Name, location);
        if (targetType == typeof(object) || resourceValue == null)
        {
            Log.Debug("[ResourceReferenceExpressions] Coerce early exit: targetType is object or resourceValue is null, returning resourceValue");
            return resourceValue;
        }

        if (targetType.IsInstanceOfType(resourceValue))
        {
            Log.Debug("[ResourceReferenceExpressions] Coerce early exit: resourceValue is already instance of targetType, returning resourceValue");
            return resourceValue;
        }

        if (DependencyValueCoercion.TryCoerce(resourceValue, targetType, out var coerced))
        {
            Log.Debug("[ResourceReferenceExpressions] Coerce successful, returning coerced value");
            return coerced;
        }

        Log.Error("[ResourceReferenceExpressions] Coerce throwing InvalidOperationException: cannot assign resourceValue of type={ResourceValueType} to targetType={TargetType} for location={Location}", resourceValue?.GetType().Name, targetType.Name, location);
        throw new InvalidOperationException(
            $"Resource value for '{location}' is of type '{resourceValue.GetType().Name}' and cannot be assigned to '{targetType.Name}'.");
    }
}
