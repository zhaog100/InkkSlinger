using System;
using System.Globalization;
using System.Reflection;
using System.Xml.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static void AssignName(object target, string name, object? codeBehind)
    {
        Log.Debug("[XamlLoader] AssignName entered: target={TargetType}, name={Name}, codeBehind={HasCodeBehind}",
            target.GetType().Name, name, codeBehind != null);

        if (target is FrameworkElement frameworkElement)
        {
            Log.Debug("[XamlLoader] AssignName: setting Name={Name} on FrameworkElement", name);
            frameworkElement.Name = name;
        }

        var nameScopeOwner = GetCurrentNameScopeOwner();
        Log.Debug("[XamlLoader] AssignName: nameScopeOwner={HasNameScopeOwner}", nameScopeOwner != null);

        if (nameScopeOwner != null)
        {
            Log.Debug("[XamlLoader] AssignName: registering name {Name} in local scope", name);
            nameScopeOwner.RegisterNameInLocalScope(name, target);
        }

        if (codeBehind == null)
        {
            Log.Debug("[XamlLoader] AssignName: early exit, codeBehind is null");
            return;
        }

        var codeBehindType = codeBehind.GetType();
        Log.Debug("[XamlLoader] AssignName: resolving code-behind assigner for type={CodeBehindType}", codeBehindType.Name);

        var assigner = XamlTypeResolver.GetCodeBehindNameAssigner(codeBehindType, name);
        if (assigner != null)
        {
            Log.Debug("[XamlLoader] AssignName: assigner found, attempting assignment");
            try
            {
                assigner(codeBehind, target);
                Log.Debug("[XamlLoader] AssignName: assignment succeeded, returning");
                return;
            }
            catch (InvalidCastException ex)
            {
                Log.Warning("[XamlLoader] AssignName: InvalidCastException during assignment, falling through ex={Message}", ex.Message);
                // Fall through when the cached member exists but isn't assignable from the actual target.
            }
        }

        Log.Debug("[XamlLoader] AssignName: exiting without assignment");
    }


    private static FrameworkElement? GetCurrentNameScopeOwner()
    {
        var result = CurrentConstructionRootScope ?? CurrentLoadRootScope;
        Log.Debug("[XamlLoader] GetCurrentNameScopeOwner: returning={HasResult}", result != null);
        return result;
    }


    private static bool TryAttachEventHandler(object target, string eventName, string handlerName, object? codeBehind)
    {
        Log.Debug("[XamlLoader] TryAttachEventHandler entered: target={TargetType}, eventName={EventName}, handlerName={HandlerName}, codeBehind={HasCodeBehind}",
            target.GetType().Name, eventName, handlerName, codeBehind != null);

        var eventInfo = XamlTypeResolver.GetEvent(target.GetType(), eventName);
        Log.Debug("[XamlLoader] TryAttachEventHandler: eventInfo={Found}", eventInfo != null);

        if (eventInfo == null)
        {
            Log.Debug("[XamlLoader] TryAttachEventHandler: early exit, event not found");
            return false;
        }

        if (codeBehind == null)
        {
            Log.Error("[XamlLoader] TryAttachEventHandler: codeBehind is null, throwing InvalidOperationException");
            throw new InvalidOperationException(
                $"Event '{eventName}' requires a code-behind instance to resolve handler '{handlerName}'.");
        }

        var method = ResolveCodeBehindHandlerMethod(codeBehind, handlerName);
        Log.Debug("[XamlLoader] TryAttachEventHandler: resolved method={MethodName}", method.Name);

        var delegateInstance = Delegate.CreateDelegate(eventInfo.EventHandlerType!, codeBehind, method);
        eventInfo.AddEventHandler(target, delegateInstance);
        Log.Information("[XamlLoader] TryAttachEventHandler: attached handler {HandlerName} to event {EventName}", handlerName, eventName);
        return true;
    }


    private static MethodInfo ResolveCodeBehindHandlerMethod(object codeBehind, string handlerName)
    {
        Log.Debug("[XamlLoader] ResolveCodeBehindHandlerMethod entered: codeBehind={CodeBehindType}, handlerName={HandlerName}",
            codeBehind.GetType().Name, handlerName);

        var method = XamlTypeResolver.GetInstanceMethod(codeBehind.GetType(), handlerName);
        Log.Debug("[XamlLoader] ResolveCodeBehindHandlerMethod: method={Found}", method != null);

        if (method == null)
        {
            Log.Error("[XamlLoader] ResolveCodeBehindHandlerMethod: method not found, throwing InvalidOperationException");
            throw new InvalidOperationException(
                $"Handler method '{handlerName}' was not found on code-behind type '{codeBehind.GetType().Name}'.");
        }

        Log.Debug("[XamlLoader] ResolveCodeBehindHandlerMethod: returning method={MethodName}", method.Name);
        return method;
    }


    private static bool IsSupportedEventSetterHandlerSignature(MethodInfo method, Type eventSourceType)
    {
        Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature entered: method={MethodName}, eventSourceType={EventSourceType}",
            method.Name, eventSourceType.Name);

        var parameters = XamlTypeResolver.GetMethodParameters(method);
        Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature: parameters.Length={ParametersLength}", parameters.Length);

        if (parameters.Length > 2)
        {
            Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature: early exit false, parameters.Length={Length} > 2", parameters.Length);
            return false;
        }

        if (parameters.Length == 0)
        {
            Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature: early exit true, no parameters");
            return true;
        }

        foreach (var parameter in parameters)
        {
            var parameterType = parameter.ParameterType;
            Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature: checking parameter type={ParameterType}", parameterType.Name);

            if (parameterType.IsValueType)
            {
                Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature: parameter is value type, returning false");
                return false;
            }

            if (parameterType == typeof(object) ||
                typeof(RoutedEventArgs).IsAssignableFrom(parameterType) ||
                parameterType.IsAssignableFrom(eventSourceType))
            {
                Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature: parameter is acceptable, continuing");
                continue;
            }

            Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature: parameter type not supported, returning false");
            return false;
        }

        Log.Debug("[XamlLoader] IsSupportedEventSetterHandlerSignature: all parameters acceptable, returning true");
        return true;
    }


    private static void ApplyProperty(
        object target,
        string propertyName,
        string valueText,
        FrameworkElement? resourceScope,
        XObject? location = null)
    {
        Log.Debug("[XamlLoader] ApplyProperty entered: target={TargetType}, propertyName={PropertyName}, valueText={ValueText}, resourceScope={HasResourceScope}",
            target.GetType().Name, propertyName, valueText, resourceScope != null);

        var property = XamlTypeResolver.GetWritableProperty(target.GetType(), propertyName);
        Log.Debug("[XamlLoader] ApplyProperty: property={Found}, canWrite={CanWrite}", property != null, property?.CanWrite ?? false);

        if (property == null || !property.CanWrite)
        {
            Log.Error("[XamlLoader] ApplyProperty: property not writable, throwing exception");
            throw CreateXamlException(
                $"Property '{propertyName}' was not found on type '{target.GetType().Name}'.",
                code: XamlDiagnosticCode.UnknownProperty,
                propertyName: propertyName,
                elementName: target.GetType().Name,
                hint: $"Check whether '{propertyName}' exists as a writable property on '{target.GetType().Name}'.");
        }

        object converted;
        if (TryParseStaticResourceKey(valueText, out var staticResourceKey))
        {
            Log.Debug("[XamlLoader] ApplyProperty: parsing as StaticResource key={StaticResourceKey}", staticResourceKey);
            var scopedOwner = target as FrameworkElement;
            var resolved = ResolveStaticResourceValue(staticResourceKey, scopedOwner, resourceScope);
            converted = CoerceResolvedResourceValue(
                resolved,
                property.PropertyType,
                $"{target.GetType().Name}.{propertyName}");
            Log.Debug("[XamlLoader] ApplyProperty: StaticResource resolved to type={ResolvedType}", resolved?.GetType().Name ?? "null");
        }
        else if (TryResolveXStatic(valueText, out var xStaticResolved))
        {
            Log.Debug("[XamlLoader] ApplyProperty: parsing as x:Static");
            converted = CoerceResolvedResourceValue(
                xStaticResolved,
                property.PropertyType,
                $"{target.GetType().Name}.{propertyName}");
        }
        else if (TryResolveXType(valueText, out var xType))
        {
            Log.Debug("[XamlLoader] ApplyProperty: parsing as x:Type, propertyType={PropertyType}", property.PropertyType.Name);
            if (property.PropertyType != typeof(object) && property.PropertyType != typeof(Type))
            {
                Log.Error("[XamlLoader] ApplyProperty: x:Type not assignable, throwing exception");
                throw CreateXamlException(
                    $"x:Type is not assignable to property '{target.GetType().Name}.{propertyName}' of type '{property.PropertyType.Name}'.",
                    location);
            }

            converted = xType;
        }
        else if (TryResolveXNull(valueText, out var isXNull) && isXNull)
        {
            Log.Debug("[XamlLoader] ApplyProperty: parsing as x:Null, propertyType={PropertyType}", property.PropertyType.Name);
            if (property.PropertyType.IsValueType && Nullable.GetUnderlyingType(property.PropertyType) == null)
            {
                Log.Error("[XamlLoader] ApplyProperty: x:Null not assignable to non-nullable value type, throwing exception");
                throw CreateXamlException(
                    $"x:Null is not assignable to property '{target.GetType().Name}.{propertyName}' of type '{property.PropertyType.Name}'.",
                    location);
            }

            converted = null!;
        }
        else if (TryResolveXReference(valueText, target as FrameworkElement ?? resourceScope, out var xReferenceValue, location))
        {
            Log.Debug("[XamlLoader] ApplyProperty: parsing as x:Reference");
            if (xReferenceValue is DeferredXReference deferredReference)
            {
                Log.Debug("[XamlLoader] ApplyProperty: x:Reference is deferred, queueing finalization");
                QueueDeferredFinalizeAction(() =>
                {
                    var resolvedReference = ResolveDeferredXReference(
                        deferredReference,
                        target as FrameworkElement ?? resourceScope,
                        location);
                    var coerced = CoerceResolvedResourceValue(
                        resolvedReference,
                        property.PropertyType,
                        $"{target.GetType().Name}.{propertyName}");
                    property.SetValue(target, coerced);
                });
                Log.Debug("[XamlLoader] ApplyProperty: deferred x:Reference queued, early return");
                return;
            }

            converted = CoerceResolvedResourceValue(
                xReferenceValue,
                property.PropertyType,
                $"{target.GetType().Name}.{propertyName}");
        }
        else if (TryApplyRawNameReferenceProperty(target, property, valueText, target as FrameworkElement ?? resourceScope, location))
        {
            Log.Debug("[XamlLoader] ApplyProperty: raw name reference applied, early return");
            return;
        }
        else
        {
            Log.Debug("[XamlLoader] ApplyProperty: treating as raw value");
            if (IsMarkupExtensionSyntax(valueText))
            {
                Log.Warning("[XamlLoader] ApplyProperty: value has markup extension syntax but was not recognized");
                ThrowUnsupportedMarkupExtension(
                    valueText,
                    $"property '{target.GetType().Name}.{propertyName}'");
            }

            converted = ConvertValue(valueText, property.PropertyType);
        }

        Log.Debug("[XamlLoader] ApplyProperty: setting value of type={ConvertedType}", converted?.GetType().Name ?? "null");
        property.SetValue(target, converted);
        Log.Information("[XamlLoader] ApplyProperty: completed for {TargetType}.{PropertyName}", target.GetType().Name, propertyName);
    }


    private static bool TryApplyRawNameReferenceProperty(
        object target,
        PropertyInfo property,
        string rawValue,
        FrameworkElement? scope,
        XObject? location)
    {
        Log.Debug("[XamlLoader] TryApplyRawNameReferenceProperty entered: target={TargetType}, property={PropertyName}, rawValue={RawValue}",
            target.GetType().Name, property.Name, rawValue);

        if (!SupportsRawNameReferenceProperty(target, property) ||
            string.IsNullOrWhiteSpace(rawValue) ||
            IsMarkupExtensionSyntax(rawValue))
        {
            Log.Debug("[XamlLoader] TryApplyRawNameReferenceProperty: early exit false, conditions not met");
            return false;
        }

        var name = rawValue.Trim();
        Log.Debug("[XamlLoader] TryApplyRawNameReferenceProperty: resolved name={Name}", name);

        var resolved = ResolveNameReference(scope, name);
        Log.Debug("[XamlLoader] TryApplyRawNameReferenceProperty: resolved={HasResolved}", resolved != null);

        if (resolved != null)
        {
            var converted = CoerceResolvedResourceValue(
                resolved,
                property.PropertyType,
                $"{target.GetType().Name}.{property.Name}");
            property.SetValue(target, converted);
            Log.Debug("[XamlLoader] TryApplyRawNameReferenceProperty: resolved and set, returning true");
            return true;
        }

        Log.Debug("[XamlLoader] TryApplyRawNameReferenceProperty: unresolved, queueing deferred finalization");
        QueueDeferredFinalizeAction(() =>
        {
            var deferred = ResolveDeferredXReference(new DeferredXReference(name), scope, location);
            var converted = CoerceResolvedResourceValue(
                deferred,
                property.PropertyType,
                $"{target.GetType().Name}.{property.Name}");
            property.SetValue(target, converted);
        });

        Log.Debug("[XamlLoader] TryApplyRawNameReferenceProperty: deferred queued, returning true");
        return true;
    }


    private static bool SupportsRawNameReferenceProperty(object target, PropertyInfo property)
    {
        var result = target is Label &&
               string.Equals(property.Name, nameof(Label.Target), StringComparison.Ordinal) &&
               typeof(UIElement).IsAssignableFrom(property.PropertyType);
        Log.Debug("[XamlLoader] SupportsRawNameReferenceProperty: target={IsLabel}, property={IsLabelTarget}, result={Result}",
            target is Label, string.Equals(property.Name, nameof(Label.Target), StringComparison.Ordinal), result);
        return result;
    }


    private static bool TryApplyBindingExpression(object target, string propertyName, string valueText, FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] TryApplyBindingExpression entered: target={TargetType}, propertyName={PropertyName}, valueText={ValueText}",
            target.GetType().Name, propertyName, valueText);

        if (!TryParseMarkupExtensionExpression(valueText, out var expression) ||
            !string.Equals(expression.Name, "Binding", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] TryApplyBindingExpression: early exit false, not a Binding expression");
            return false;
        }

        Log.Debug("[XamlLoader] TryApplyBindingExpression: parsed Binding expression");

        if (target is not DependencyObject dependencyObject)
        {
            Log.Error("[XamlLoader] TryApplyBindingExpression: target is not DependencyObject, throwing exception");
            throw CreateXamlException(
                $"Binding markup on '{target.GetType().Name}.{propertyName}' requires a DependencyObject target.");
        }

        var dependencyProperty = ResolveDependencyProperty(target.GetType(), propertyName);
        Log.Debug("[XamlLoader] TryApplyBindingExpression: dependencyProperty={Found}", dependencyProperty != null);

        if (dependencyProperty == null)
        {
            Log.Error("[XamlLoader] TryApplyBindingExpression: dependency property not found, throwing exception");
            throw CreateXamlException(
                $"Binding markup on '{target.GetType().Name}.{propertyName}' requires a dependency property named '{propertyName}Property}}'.");
        }

        var bindingScope = target as FrameworkElement ?? resourceScope;
        Log.Debug("[XamlLoader] TryApplyBindingExpression: bindingScope={HasBindingScope}", bindingScope != null);

        var binding = ParseBinding(expression.Body, dependencyProperty.PropertyType, bindingScope);
        Log.Debug("[XamlLoader] TryApplyBindingExpression: binding parsed");

        if (TryQueueDeferredBindingReferenceResolution(
                dependencyObject,
                dependencyProperty,
                binding,
                bindingScope))
        {
            Log.Debug("[XamlLoader] TryApplyBindingExpression: deferred binding queued, returning true");
            return true;
        }

        Log.Debug("[XamlLoader] TryApplyBindingExpression: setting binding directly");
        BindingOperations.SetBinding(dependencyObject, dependencyProperty, binding);
        Log.Information("[XamlLoader] TryApplyBindingExpression: binding set on {TargetType}.{PropertyName}", target.GetType().Name, propertyName);
        return true;
    }


    private static bool TryApplyDynamicResourceExpression(object target, string propertyName, string valueText)
    {
        Log.Debug("[XamlLoader] TryApplyDynamicResourceExpression entered: target={TargetType}, propertyName={PropertyName}, valueText={ValueText}",
            target.GetType().Name, propertyName, valueText);

        if (!TryParseDynamicResourceKey(valueText, out var dynamicResourceKey))
        {
            Log.Debug("[XamlLoader] TryApplyDynamicResourceExpression: early exit false, not a DynamicResource");
            return false;
        }

        Log.Debug("[XamlLoader] TryApplyDynamicResourceExpression: parsed DynamicResource key={DynamicResourceKey}", dynamicResourceKey);

        if (target is not FrameworkElement frameworkElement)
        {
            Log.Error("[XamlLoader] TryApplyDynamicResourceExpression: target is not FrameworkElement, throwing exception");
            throw CreateXamlException(
                $"DynamicResource markup on '{target.GetType().Name}.{propertyName}' requires a FrameworkElement target.");
        }

        var dependencyProperty = ResolveDependencyProperty(target.GetType(), propertyName);
        Log.Debug("[XamlLoader] TryApplyDynamicResourceExpression: dependencyProperty={Found}", dependencyProperty != null);

        if (dependencyProperty == null)
        {
            Log.Error("[XamlLoader] TryApplyDynamicResourceExpression: dependency property not found, throwing exception");
            throw CreateXamlException(
                $"DynamicResource markup on '{target.GetType().Name}.{propertyName}' requires a dependency property named '{propertyName}Property}}'.");
        }

        frameworkElement.SetResourceReference(dependencyProperty, dynamicResourceKey);
        Log.Information("[XamlLoader] TryApplyDynamicResourceExpression: DynamicResource set on {TargetType}.{PropertyName}", target.GetType().Name, propertyName);
        return true;
    }


    private static void ApplyAttachedProperty(
        object target,
        string attachedPropertyName,
        string valueText,
        FrameworkElement? resourceScope,
        XObject? location = null)
    {
        Log.Debug("[XamlLoader] ApplyAttachedProperty entered: target={TargetType}, attachedPropertyName={AttachedPropertyName}, valueText={ValueText}",
            target.GetType().Name, attachedPropertyName, valueText);

        var separatorIndex = attachedPropertyName.IndexOf('.');
        var ownerTypeName = attachedPropertyName[..separatorIndex];
        var propertyName = attachedPropertyName[(separatorIndex + 1)..];
        Log.Debug("[XamlLoader] ApplyAttachedProperty: ownerTypeName={OwnerTypeName}, propertyName={PropertyName}", ownerTypeName, propertyName);

        var ownerType = ResolveElementType(ownerTypeName);
        Log.Debug("[XamlLoader] ApplyAttachedProperty: resolved ownerType={OwnerType}", ownerType.Name);

        if (TryParseDynamicResourceKey(valueText, out var dynamicResourceKey))
        {
            Log.Debug("[XamlLoader] ApplyAttachedProperty: parsing as DynamicResource key={DynamicResourceKey}", dynamicResourceKey);
            var dependencyProperty = ResolveDependencyProperty(ownerType, propertyName);
            if (dependencyProperty == null)
            {
                Log.Error("[XamlLoader] ApplyAttachedProperty: dependency property not found for DynamicResource, throwing exception");
                throw CreateXamlException(
                    $"Attached property '{ownerType.Name}.{propertyName}' requires a dependency property named '{propertyName}Property' for DynamicResource usage.");
            }

            if (target is not FrameworkElement frameworkElement)
            {
                Log.Error("[XamlLoader] ApplyAttachedProperty: target is not FrameworkElement for DynamicResource, throwing exception");
                throw CreateXamlException(
                    $"DynamicResource markup on attached property '{ownerType.Name}.{propertyName}' requires a FrameworkElement target.");
            }

            frameworkElement.SetResourceReference(dependencyProperty, dynamicResourceKey);
            Log.Information("[XamlLoader] ApplyAttachedProperty: DynamicResource set on attached property, returning");
            return;
        }

        var setter = XamlTypeResolver.ResolveAttachedSetterForTarget(ownerType, target.GetType(), propertyName);
        Log.Debug("[XamlLoader] ApplyAttachedProperty: setter={Found}", setter != null);

        if (setter == null)
        {
            Log.Error("[XamlLoader] ApplyAttachedProperty: setter not found, throwing exception");
            throw CreateXamlException(
                $"Attached property setter '{ownerType.Name}.Set{propertyName}(..., ...)' was not found.");
        }

        var setterParameters = XamlTypeResolver.GetMethodParameters(setter);
        var firstParameter = setterParameters[0].ParameterType;
        Log.Debug("[XamlLoader] ApplyAttachedProperty: firstParameter={FirstParameter}, targetType={TargetType}",
            firstParameter.Name, target.GetType().Name);

        if (!firstParameter.IsAssignableFrom(target.GetType()))
        {
            Log.Error("[XamlLoader] ApplyAttachedProperty: target type not assignable to setter first parameter, throwing exception");
            throw CreateXamlException(
                $"Attached property '{ownerType.Name}.{propertyName}' is not applicable to '{target.GetType().Name}'.");
        }

        var valueType = setterParameters[1].ParameterType;
        Log.Debug("[XamlLoader] ApplyAttachedProperty: valueType={ValueType}", valueType.Name);

        object converted;
        if (TryParseStaticResourceKey(valueText, out var staticResourceKey))
        {
            Log.Debug("[XamlLoader] ApplyAttachedProperty: parsing as StaticResource key={StaticResourceKey}", staticResourceKey);
            var resolved = ResolveStaticResourceValue(staticResourceKey, target as FrameworkElement, resourceScope);
            if (valueType.IsInstanceOfType(resolved))
            {
                Log.Debug("[XamlLoader] ApplyAttachedProperty: StaticResource resolved directly");
                converted = resolved;
            }
            else if (DependencyValueCoercion.TryCoerce(resolved, valueType, out var coerced))
            {
                Log.Debug("[XamlLoader] ApplyAttachedProperty: StaticResource coerced to type={CoercedType}", coerced?.GetType().Name ?? "null");
                converted = coerced!;
            }
            else
            {
                Log.Error("[XamlLoader] ApplyAttachedProperty: resolved value not assignable and could not be coerced, throwing exception");
                throw CreateXamlException(
                    $"Attached property '{ownerType.Name}.{propertyName}' requires a value assignable to '{valueType.Name}', but resource resolved to '{resolved.GetType().Name}'.");
            }
        }
        else if (TryResolveXStatic(valueText, out var xStaticResolved))
        {
            Log.Debug("[XamlLoader] ApplyAttachedProperty: parsing as x:Static");
            converted = CoerceResolvedResourceValue(
                xStaticResolved,
                valueType,
                $"attached property '{ownerType.Name}.{propertyName}'");
        }
        else if (TryResolveXType(valueText, out var xType))
        {
            Log.Debug("[XamlLoader] ApplyAttachedProperty: parsing as x:Type, valueType={ValueType}", valueType.Name);
            if (valueType != typeof(object) && valueType != typeof(Type))
            {
                Log.Error("[XamlLoader] ApplyAttachedProperty: x:Type not assignable to value type, throwing exception");
                throw CreateXamlException(
                    $"Attached property '{ownerType.Name}.{propertyName}' requires a value assignable to '{valueType.Name}', but x:Type was provided.",
                    location);
            }

            converted = xType;
        }
        else if (TryResolveXNull(valueText, out var isXNull) && isXNull)
        {
            Log.Debug("[XamlLoader] ApplyAttachedProperty: parsing as x:Null, valueType={ValueType}", valueType.Name);
            if (valueType.IsValueType && Nullable.GetUnderlyingType(valueType) == null)
            {
                Log.Error("[XamlLoader] ApplyAttachedProperty: x:Null not assignable to non-nullable value type, throwing exception");
                throw CreateXamlException(
                    $"Attached property '{ownerType.Name}.{propertyName}' does not accept x:Null for non-nullable type '{valueType.Name}'.",
                    location);
            }

            converted = null!;
        }
        else if (TryResolveXReference(valueText, target as FrameworkElement ?? resourceScope, out var xReferenceValue, location))
        {
            Log.Debug("[XamlLoader] ApplyAttachedProperty: parsing as x:Reference");
            if (xReferenceValue is DeferredXReference deferredReference)
            {
                Log.Debug("[XamlLoader] ApplyAttachedProperty: x:Reference is deferred, queueing finalization");
                QueueDeferredFinalizeAction(() =>
                {
                    var resolvedReference = ResolveDeferredXReference(
                        deferredReference,
                        target as FrameworkElement ?? resourceScope,
                        location);
                    var resolvedCoerced = CoerceResolvedResourceValue(
                        resolvedReference,
                        valueType,
                        $"attached property '{ownerType.Name}.{propertyName}'");
                    setter.Invoke(null, new[] { target, resolvedCoerced });
                });
                Log.Debug("[XamlLoader] ApplyAttachedProperty: deferred x:Reference queued, early return");
                return;
            }

            converted = CoerceResolvedResourceValue(
                xReferenceValue,
                valueType,
                $"attached property '{ownerType.Name}.{propertyName}'");
        }
        else
        {
            Log.Debug("[XamlLoader] ApplyAttachedProperty: treating as raw value");
            if (IsMarkupExtensionSyntax(valueText))
            {
                Log.Warning("[XamlLoader] ApplyAttachedProperty: unrecognized markup extension syntax in value");
                ThrowUnsupportedMarkupExtension(
                    valueText,
                    $"attached property '{ownerType.Name}.{propertyName}'");
            }

            converted = ConvertValue(valueText, valueType);
        }

        Log.Debug("[XamlLoader] ApplyAttachedProperty: invoking setter with converted value of type={ConvertedType}", converted?.GetType().Name ?? "null");
        setter.Invoke(null, new[] { target, converted });
        Log.Information("[XamlLoader] ApplyAttachedProperty: completed for attached property {OwnerType}.{PropertyName}", ownerType.Name, propertyName);
    }

    private static bool TryResolveXStatic(string rawValue, out object resolved, XObject? location = null)
    {
        Log.Debug("[XamlLoader] TryResolveXStatic entered: rawValue={RawValue}", rawValue);
        resolved = null!;

        if (!TryParseMarkupExtensionExpression(rawValue, out var expression) ||
            !string.Equals(expression.Name, "x:Static", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] TryResolveXStatic: early exit false, not an x:Static expression");
            return false;
        }

        Log.Debug("[XamlLoader] TryResolveXStatic: parsed x:Static expression");

        if (!TryParseNamedOrPositionalValue(expression, "Member", out var memberReference) ||
            string.IsNullOrWhiteSpace(memberReference))
        {
            Log.Error("[XamlLoader] TryResolveXStatic: member reference missing or whitespace, throwing exception");
            throw CreateXamlException(
                "x:Static markup requires a member reference, e.g. {x:Static EditingCommands.Copy}.",
                location,
                code: XamlDiagnosticCode.InvalidValue);
        }

        var trimmedMemberReference = memberReference.Trim();
        Log.Debug("[XamlLoader] TryResolveXStatic: trimmedMemberReference={TrimmedMemberReference}", trimmedMemberReference);

        var separatorIndex = trimmedMemberReference.LastIndexOf('.');
        Log.Debug("[XamlLoader] TryResolveXStatic: separatorIndex={SeparatorIndex}, length={Length}", separatorIndex, trimmedMemberReference.Length);

        if (separatorIndex <= 0 || separatorIndex == trimmedMemberReference.Length - 1)
        {
            Log.Error("[XamlLoader] TryResolveXStatic: invalid member reference format, throwing exception");
            throw CreateXamlException(
                $"x:Static member reference '{trimmedMemberReference}' is invalid. Expected 'TypeName.MemberName'.",
                location,
                code: XamlDiagnosticCode.InvalidValue);
        }

        var typeReference = trimmedMemberReference[..separatorIndex].Trim();
        var memberName = trimmedMemberReference[(separatorIndex + 1)..].Trim();
        Log.Debug("[XamlLoader] TryResolveXStatic: typeReference={TypeReference}, memberName={MemberName}", typeReference, memberName);

        Type ownerType;
        try
        {
            ownerType = ResolveTypeReference(typeReference);
            Log.Debug("[XamlLoader] TryResolveXStatic: resolved ownerType={OwnerType}", ownerType.Name);
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
        {
            Log.Error(ex, "[XamlLoader] TryResolveXStatic: type could not be resolved, throwing exception");
            throw CreateXamlException(
                $"x:Static type '{typeReference}' could not be resolved.",
                location,
                ex,
                code: XamlDiagnosticCode.UnknownElement);
        }

        if (XamlTypeResolver.TryResolveStaticMember(ownerType, memberName, out resolved))
        {
            Log.Debug("[XamlLoader] TryResolveXStatic: static member resolved, returning true");
            return true;
        }

        Log.Error("[XamlLoader] TryResolveXStatic: static member not found on type, throwing exception");
        throw CreateXamlException(
            $"x:Static member '{memberName}' was not found on type '{ownerType.Name}'.",
            location,
            code: XamlDiagnosticCode.UnknownProperty);
    }


}
