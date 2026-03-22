using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Xml.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static bool TryResolveXNull(string rawValue, out bool isXNull)
    {
        Log.Debug("[XamlLoader] TryResolveXNull called with rawValue={RawValue}", rawValue);
        isXNull = false;
        if (!TryParseMarkupExtensionExpression(rawValue, out var expression))
        {
            Log.Debug("[XamlLoader] TryResolveXNull early return: failed to parse markup expression");
            return false;
        }

        if (!string.Equals(expression.Name, "x:Null", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] TryResolveXNull early return: expression name is not x:Null, got={ExpressionName}", expression.Name);
            return false;
        }

        if (expression.Segments.Count > 0 || !string.IsNullOrWhiteSpace(expression.Body))
        {
            Log.Warning("[XamlLoader] TryResolveXNull throwing: x:Null markup does not accept arguments");
            throw CreateXamlException("x:Null markup does not accept arguments.");
        }

        isXNull = true;
        Log.Debug("[XamlLoader] TryResolveXNull returning isXNull=True");
        return true;
    }

    private static bool TryResolveXType(string rawValue, out Type resolvedType, XObject? location = null)
    {
        Log.Debug("[XamlLoader] TryResolveXType called with rawValue={RawValue}, location={Location}", rawValue, location);
        resolvedType = typeof(object);
        if (!TryParseMarkupExtensionExpression(rawValue, out var expression) ||
            !string.Equals(expression.Name, "x:Type", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] TryResolveXType early return: failed to parse or not x:Type expression");
            return false;
        }

        var typeText = expression.Body;
        Log.Debug("[XamlLoader] TryResolveXType expression body={Body}", typeText);
        if (TryParseNamedOrPositionalValue(expression, "TypeName", out var namedOrPositional))
        {
            typeText = namedOrPositional;
            Log.Debug("[XamlLoader] TryResolveXType parsed TypeName={TypeName}", typeText);
        }

        if (string.IsNullOrWhiteSpace(typeText))
        {
            Log.Warning("[XamlLoader] TryResolveXType throwing: x:Type markup requires a type name");
            throw CreateXamlException("x:Type markup requires a type name.", location);
        }

        resolvedType = ResolveTypeReference(typeText);
        Log.Debug("[XamlLoader] TryResolveXType returning resolvedType={ResolvedType}", resolvedType.FullName);
        return true;
    }


    private static bool TryResolveXReference(
        string rawValue,
        FrameworkElement? scope,
        out object resolved,
        XObject? location = null)
    {
        Log.Debug("[XamlLoader] TryResolveXReference called with rawValue={RawValue}, scope={Scope}, location={Location}", rawValue, scope, location);
        resolved = null!;
        if (!TryParseMarkupExtensionExpression(rawValue, out var expression) ||
            !string.Equals(expression.Name, "x:Reference", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] TryResolveXReference early return: failed to parse or not x:Reference expression");
            return false;
        }

        if (!TryParseNamedOrPositionalValue(expression, "Name", out var name) ||
            string.IsNullOrWhiteSpace(name))
        {
            Log.Warning("[XamlLoader] TryResolveXReference throwing: x:Reference markup requires a target name");
            throw CreateXamlException("x:Reference markup requires a target name.", location);
        }

        var targetName = name.Trim();
        Log.Debug("[XamlLoader] TryResolveXReference resolving targetName={TargetName}", targetName);
        var resolvedNow = ResolveNameReference(scope, targetName);
        if (resolvedNow != null)
        {
            resolved = resolvedNow;
            Log.Debug("[XamlLoader] TryResolveXReference returning resolved={Resolved}", resolvedNow);
            return true;
        }

        resolved = new DeferredXReference(targetName);
        Log.Debug("[XamlLoader] TryResolveXReference returning deferred reference for targetName={TargetName}", targetName);
        return true;
    }


    private static object? ResolveNameReference(FrameworkElement? scope, string name)
    {
        Log.Debug("[XamlLoader] ResolveNameReference called with scope={Scope}, name={Name}", scope, name);
        if (scope == null || string.IsNullOrWhiteSpace(name))
        {
            Log.Debug("[XamlLoader] ResolveNameReference early return: scope is null or name is empty");
            return null;
        }

        var result = NameScopeService.FindName(scope, name) ?? scope.FindName(name);
        Log.Debug("[XamlLoader] ResolveNameReference returning result={Result}", result);
        return result;
    }

    private static object ResolveDeferredXReference(DeferredXReference deferred, FrameworkElement? scope, XObject? location = null)
    {
        Log.Debug("[XamlLoader] ResolveDeferredXReference called with deferred.Name={DeferredName}, scope={Scope}, location={Location}", deferred.Name, scope, location);
        var resolved = ResolveNameReference(scope, deferred.Name);
        if (resolved != null)
        {
            Log.Debug("[XamlLoader] ResolveDeferredXReference returning resolved={Resolved}", resolved);
            return resolved;
        }

        if (CurrentLoadRootScope != null)
        {
            Log.Debug("[XamlLoader] ResolveDeferredXReference checking CurrentLoadRootScope={CurrentLoadRootScope}", CurrentLoadRootScope);
            resolved = ResolveNameReference(CurrentLoadRootScope, deferred.Name);
            if (resolved != null)
            {
                Log.Debug("[XamlLoader] ResolveDeferredXReference returning resolved from CurrentLoadRootScope={Resolved}", resolved);
                return resolved;
            }
        }

        Log.Error("[XamlLoader] ResolveDeferredXReference throwing: x:Reference target '{DeferredName}' could not be resolved", deferred.Name);
        throw CreateXamlException($"x:Reference target '{deferred.Name}' could not be resolved.", location);
    }


    private static bool TryQueueDeferredBindingReferenceResolution(
        DependencyObject target,
        DependencyProperty dependencyProperty,
        BindingBase bindingBase,
        FrameworkElement? scope)
    {
        Log.Debug("[XamlLoader] TryQueueDeferredBindingReferenceResolution called with target={Target}, property={Property}, scope={Scope}", target, dependencyProperty.Name, scope);
        var deferredBindings = CollectBindingsWithDeferredReferences(bindingBase, accumulator: null);
        if (deferredBindings == null)
        {
            Log.Debug("[XamlLoader] TryQueueDeferredBindingReferenceResolution early return: no deferred bindings found");
            return false;
        }

        Log.Debug("[XamlLoader] TryQueueDeferredBindingReferenceResolution queuing {Count} deferred bindings", deferredBindings.Count);
        QueueDeferredFinalizeAction(() =>
        {
            foreach (var binding in deferredBindings)
            {
                Log.Debug("[XamlLoader] TryQueueDeferredBindingReferenceResolution processing binding Source={Source}, ConverterParameter={ConverterParameter}", binding.Source, binding.ConverterParameter);
                if (binding.Source is DeferredXReference sourceDeferred)
                {
                    Log.Debug("[XamlLoader] Resolving source deferred reference {Name}", sourceDeferred.Name);
                    binding.Source = ResolveDeferredXReference(sourceDeferred, scope);
                }

                if (binding.ConverterParameter is DeferredXReference parameterDeferred)
                {
                    Log.Debug("[XamlLoader] Resolving converter parameter deferred reference {Name}", parameterDeferred.Name);
                    binding.ConverterParameter = ResolveDeferredXReference(parameterDeferred, scope);
                }
            }

            Log.Information("[XamlLoader] Setting binding for target={Target}, property={Property}", target, dependencyProperty.Name);
            BindingOperations.SetBinding(target, dependencyProperty, bindingBase);
        });

        return true;
    }


    private static List<Binding>? CollectBindingsWithDeferredReferences(BindingBase bindingBase, List<Binding>? accumulator)
    {
        Log.Debug("[XamlLoader] CollectBindingsWithDeferredReferences called with bindingBase type={BindingBaseType}, accumulator is null={AccumulatorIsNull}", bindingBase.GetType().Name, accumulator == null);
        if (bindingBase is Binding binding)
        {
            var hasDeferredSource = binding.Source is DeferredXReference;
            var hasDeferredParameter = binding.ConverterParameter is DeferredXReference;
            Log.Debug("[XamlLoader] Binding has deferred source={HasDeferredSource}, has deferred parameter={HasDeferredParameter}", hasDeferredSource, hasDeferredParameter);
            if (hasDeferredSource || hasDeferredParameter)
            {
                accumulator ??= new List<Binding>();
                accumulator.Add(binding);
                Log.Debug("[XamlLoader] Added binding to accumulator, accumulator count={Count}", accumulator.Count);
            }

            return accumulator;
        }

        if (bindingBase is MultiBinding multiBinding)
        {
            Log.Debug("[XamlLoader] Processing MultiBinding with {ChildCount} child bindings", multiBinding.Bindings.Count);
            foreach (var childBinding in multiBinding.Bindings)
            {
                accumulator = CollectBindingsWithDeferredReferences(childBinding, accumulator);
            }

            return accumulator;
        }

        if (bindingBase is PriorityBinding priorityBinding)
        {
            Log.Debug("[XamlLoader] Processing PriorityBinding with {ChildCount} child bindings", priorityBinding.Bindings.Count);
            foreach (var childBinding in priorityBinding.Bindings)
            {
                accumulator = CollectBindingsWithDeferredReferences(childBinding, accumulator);
            }
        }

        return accumulator;
    }


    private static T RunWithinResourceDictionarySourcePath<T>(string path, Func<T> action)
    {
        Log.Debug("[XamlLoader] RunWithinResourceDictionarySourcePath called with path={Path}", path);
        CurrentResourceDictionarySourcePaths ??= new Stack<string>();
        var normalized = Path.GetFullPath(path);
        Log.Debug("[XamlLoader] Normalized path={NormalizedPath}, stack count before push={Count}", normalized, CurrentResourceDictionarySourcePaths.Count);
        CurrentResourceDictionarySourcePaths.Push(normalized);
        try
        {
            var result = action();
            Log.Debug("[XamlLoader] RunWithinResourceDictionarySourcePath action completed successfully");
            return result;
        }
        finally
        {
            _ = CurrentResourceDictionarySourcePaths.Pop();
            Log.Debug("[XamlLoader] Popped path, stack count after pop={Count}", CurrentResourceDictionarySourcePaths.Count);
            if (CurrentResourceDictionarySourcePaths.Count == 0)
            {
                CurrentResourceDictionarySourcePaths = null;
                Log.Debug("[XamlLoader] ResourceDictionarySourcePaths stack cleared");
            }
        }
    }


    private static bool HasActiveResourceDictionarySourcePath(string path)
    {
        Log.Debug("[XamlLoader] HasActiveResourceDictionarySourcePath called with path={Path}", path);
        if (CurrentResourceDictionarySourcePaths == null || CurrentResourceDictionarySourcePaths.Count == 0)
        {
            Log.Debug("[XamlLoader] HasActiveResourceDictionarySourcePath early return: stack is null or empty");
            return false;
        }

        var normalized = Path.GetFullPath(path);
        Log.Debug("[XamlLoader] Checking {Count} active paths for match with {NormalizedPath}", CurrentResourceDictionarySourcePaths.Count, normalized);
        foreach (var activePath in CurrentResourceDictionarySourcePaths)
        {
            if (string.Equals(activePath, normalized, StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] HasActiveResourceDictionarySourcePath returning true for path={Path}", path);
                return true;
            }
        }

        Log.Debug("[XamlLoader] HasActiveResourceDictionarySourcePath returning false");
        return false;
    }


    private static void QueueDeferredFinalizeAction(Action action)
    {
        Log.Debug("[XamlLoader] QueueDeferredFinalizeAction called, queue is null={QueueIsNull}, queue count={Count}", CurrentDeferredFinalizeActions == null, CurrentDeferredFinalizeActions?.Count ?? 0);
        if (CurrentDeferredFinalizeActions == null || CurrentDeferredFinalizeActions.Count == 0)
        {
            Log.Debug("[XamlLoader] QueueDeferredFinalizeAction executing action directly");
            action();
            return;
        }

        CurrentDeferredFinalizeActions.Peek().Add(action);
        Log.Debug("[XamlLoader] Queued action, queue depth={Depth}", CurrentDeferredFinalizeActions.Count);
    }


    private static void RunWithinDeferredFinalizeActions(Action action)
    {
        Log.Debug("[XamlLoader] RunWithinDeferredFinalizeActions called");
        CurrentDeferredFinalizeActions ??= new Stack<List<Action>>();
        var queue = new List<Action>();
        CurrentDeferredFinalizeActions.Push(queue);
        Log.Debug("[XamlLoader] Pushed new queue, stack depth={Depth}", CurrentDeferredFinalizeActions.Count);
        try
        {
            action();
            Log.Debug("[XamlLoader] Action completed, processing {Count} queued actions", queue.Count);

            // Keep draining in case a finalize action schedules more work.
            for (var i = 0; i < queue.Count; i++)
            {
                Log.Debug("[XamlLoader] Executing queued action {Index} of {Count}", i + 1, queue.Count);
                queue[i]();
            }
        }
        finally
        {
            CurrentDeferredFinalizeActions.Pop();
            Log.Debug("[XamlLoader] Popped queue, stack depth={Depth}", CurrentDeferredFinalizeActions.Count);
            if (CurrentDeferredFinalizeActions.Count == 0)
            {
                CurrentDeferredFinalizeActions = null;
                Log.Debug("[XamlLoader] DeferredFinalizeActions stack cleared");
            }
        }
    }


    private static string GetMarkupExtensionRequiredValue(string rawValue, string extensionName, string argumentLabel)
    {
        Log.Debug("[XamlLoader] GetMarkupExtensionRequiredValue called with rawValue={RawValue}, extensionName={ExtensionName}, argumentLabel={ArgumentLabel}", rawValue, extensionName, argumentLabel);
        if (!TryParseMarkupExtensionExpression(rawValue, out var expression) ||
            !string.Equals(expression.Name, extensionName, StringComparison.OrdinalIgnoreCase))
        {
            Log.Warning("[XamlLoader] GetMarkupExtensionRequiredValue throwing: Markup extension '{ExtensionName}' is invalid", extensionName);
            throw CreateXamlException($"Markup extension '{extensionName}' is invalid.");
        }

        if (TryParseNamedOrPositionalValue(expression, "Key", out var key))
        {
            Log.Debug("[XamlLoader] Parsed Key={Key}", key);
            if (!string.IsNullOrWhiteSpace(key))
            {
                var trimmed = key.Trim();
                Log.Debug("[XamlLoader] GetMarkupExtensionRequiredValue returning trimmed key={Trimmed}", trimmed);
                return trimmed;
            }
        }

        if (!string.IsNullOrWhiteSpace(expression.Body))
        {
            var trimmed = expression.Body.Trim();
            Log.Debug("[XamlLoader] GetMarkupExtensionRequiredValue returning body={Body}", trimmed);
            return trimmed;
        }

        Log.Error("[XamlLoader] GetMarkupExtensionRequiredValue throwing: Markup extension '{ExtensionName}' requires {ArgumentLabel}", extensionName, argumentLabel);
        throw CreateXamlException($"Markup extension '{extensionName}' requires {argumentLabel}.");
    }


    private static object ConvertAssignableTextValue(
        string rawValueText,
        Type targetType,
        FrameworkElement? resourceScope,
        XObject? location,
        string locationLabel)
    {
        Log.Debug("[XamlLoader] ConvertAssignableTextValue called with rawValueText={RawValueText}, targetType={TargetType}, locationLabel={LocationLabel}", rawValueText, targetType.FullName, locationLabel);
        if (TryResolveXNull(rawValueText, out var isXNull) && isXNull)
        {
            Log.Debug("[XamlLoader] Resolved x:Null");
            if (targetType.IsValueType && Nullable.GetUnderlyingType(targetType) == null)
            {
                Log.Error("[XamlLoader] ConvertAssignableTextValue throwing: x:Null is not assignable to '{TargetType}' for '{LocationLabel}'", targetType.Name, locationLabel);
                throw CreateXamlException(
                    $"x:Null is not assignable to '{targetType.Name}' for '{locationLabel}'.",
                    location);
            }

            Log.Debug("[XamlLoader] ConvertAssignableTextValue returning null for x:Null");
            return null!;
        }

        if (TryResolveXType(rawValueText, out var xType, location))
        {
            Log.Debug("[XamlLoader] Resolved x:Type, xType={XType}", xType.FullName);
            if (targetType != typeof(object) && targetType != typeof(Type))
            {
                Log.Error("[XamlLoader] ConvertAssignableTextValue throwing: x:Type is not assignable to '{TargetType}' for '{LocationLabel}'", targetType.Name, locationLabel);
                throw CreateXamlException(
                    $"x:Type is not assignable to '{targetType.Name}' for '{locationLabel}'.",
                    location);
            }

            Log.Debug("[XamlLoader] ConvertAssignableTextValue returning xType={XType}", xType);
            return xType;
        }

        if (TryResolveXReference(rawValueText, resourceScope, out var xReferenceValue, location))
        {
            Log.Debug("[XamlLoader] Resolved x:Reference, value type={ValueType}", xReferenceValue?.GetType().Name ?? "null");
            if (xReferenceValue is DeferredXReference deferredReference)
            {
                Log.Debug("[XamlLoader] ConvertAssignableTextValue returning DeferredXReference for name={Name}", deferredReference.Name);
                return deferredReference;
            }

            var coerced = ResourceReferenceResolver.Coerce(xReferenceValue, targetType, locationLabel);
            Log.Debug("[XamlLoader] ConvertAssignableTextValue returning coerced value={Coerced}", coerced);
            return coerced!;
        }

        if (TryResolveXStatic(rawValueText, out var xStaticValue, location))
        {
            Log.Debug("[XamlLoader] Resolved x:Static, value type={ValueType}", xStaticValue?.GetType().Name ?? "null");
            var coerced = ResourceReferenceResolver.Coerce(xStaticValue, targetType, locationLabel);
            Log.Debug("[XamlLoader] ConvertAssignableTextValue returning coerced xStatic={Coerced}", coerced);
            return coerced!;
        }

        if (IsMarkupExtensionSyntax(rawValueText))
        {
            Log.Warning("[XamlLoader] Detected unsupported markup extension syntax, throwing");
            ThrowUnsupportedMarkupExtension(rawValueText, locationLabel, location);
        }

        var converted = ConvertValue(rawValueText, targetType);
        Log.Debug("[XamlLoader] ConvertAssignableTextValue returning converted value={Converted}", converted);
        return converted;
    }


    private static bool IsMarkupExtensionSyntax(string valueText)
    {
        var trimmed = valueText.Trim();
        var isMarkup = trimmed.StartsWith("{", StringComparison.Ordinal) &&
               trimmed.EndsWith("}", StringComparison.Ordinal);
        Log.Debug("[XamlLoader] IsMarkupExtensionSyntax returning {IsMarkup} for value={Value}", isMarkup, valueText);
        return isMarkup;
    }

    private static void ThrowUnsupportedMarkupExtension(string rawValue, string context, XObject? location = null)
    {
        Log.Debug("[XamlLoader] ThrowUnsupportedMarkupExtension called with rawValue={RawValue}, context={Context}", rawValue, context);
        if (!TryParseMarkupExtensionExpression(rawValue, out var expression))
        {
            Log.Error("[XamlLoader] ThrowUnsupportedMarkupExtension throwing: Markup extension expression '{RawValue}' is invalid for {Context}", rawValue, context);
            throw CreateXamlException(
                $"Markup extension expression '{rawValue}' is invalid for {context}.",
                location,
                code: XamlDiagnosticCode.InvalidValue);
        }

        Log.Error("[XamlLoader] ThrowUnsupportedMarkupExtension throwing: Markup extension '{ExpressionName}' is not supported for {Context}", expression.Name, context);
        throw CreateXamlException(
            $"Markup extension '{expression.Name}' is not supported for {context}.",
            location,
            code: XamlDiagnosticCode.UnsupportedConstruct);
    }


    private static bool TryParseMarkupExtensionExpression(string rawValue, out MarkupExtensionExpression expression)
    {
        Log.Debug("[XamlLoader] TryParseMarkupExtensionExpression called with rawValue={RawValue}", rawValue);
        expression = default;
        var trimmed = rawValue.Trim();
        Log.Debug("[XamlLoader] Trimmed value={Trimmed}", trimmed);
        if (!trimmed.StartsWith("{", StringComparison.Ordinal) ||
            !trimmed.EndsWith("}", StringComparison.Ordinal))
        {
            Log.Debug("[XamlLoader] TryParseMarkupExtensionExpression early return: not enclosed in braces");
            return false;
        }

        var markupBody = trimmed[1..^1].Trim();
        Log.Debug("[XamlLoader] Markup body={MarkupBody}", markupBody);
        if (string.IsNullOrWhiteSpace(markupBody))
        {
            Log.Error("[XamlLoader] TryParseMarkupExtensionExpression throwing: Markup extension expression is empty");
            throw CreateXamlException("Markup extension expression is empty.");
        }

        var separatorIndex = -1;
        for (var i = 0; i < markupBody.Length; i++)
        {
            if (char.IsWhiteSpace(markupBody[i]) || markupBody[i] == ',')
            {
                separatorIndex = i;
                break;
            }
        }

        var name = separatorIndex >= 0
            ? markupBody[..separatorIndex].Trim()
            : markupBody;
        var body = separatorIndex >= 0
            ? markupBody[separatorIndex..].TrimStart().TrimStart(',')
            : string.Empty;

        Log.Debug("[XamlLoader] Parsed name={Name}, body={Body}", name, body);
        if (string.IsNullOrWhiteSpace(name))
        {
            Log.Error("[XamlLoader] TryParseMarkupExtensionExpression throwing: Markup extension expression is missing an extension name");
            throw CreateXamlException("Markup extension expression is missing an extension name.");
        }

        var segments = SplitTopLevelSegments(body);
        expression = new MarkupExtensionExpression(name, body, segments);
        Log.Debug("[XamlLoader] TryParseMarkupExtensionExpression returning expression with {SegmentCount} segments", segments.Count);
        return true;
    }


    private static List<string> SplitTopLevelSegments(string rawBody)
    {
        Log.Debug("[XamlLoader] SplitTopLevelSegments called with rawBody={RawBody}", rawBody);
        var body = rawBody.Trim();
        if (body.Length == 0)
        {
            Log.Debug("[XamlLoader] SplitTopLevelSegments early return: empty body");
            return new List<string>();
        }

        var segments = new List<string>();
        var segmentStart = 0;
        var braceDepth = 0;

        Log.Debug("[XamlLoader] Processing {Length} characters", body.Length);
        for (var i = 0; i < body.Length; i++)
        {
            var ch = body[i];
            if (ch == '{')
            {
                braceDepth++;
                Log.Debug("[XamlLoader] At position {Index}, opened brace, depth={Depth}", i, braceDepth);
                continue;
            }

            if (ch == '}')
            {
                braceDepth--;
                Log.Debug("[XamlLoader] At position {Index}, closed brace, depth={Depth}", i, braceDepth);
                if (braceDepth < 0)
                {
                    Log.Error("[XamlLoader] SplitTopLevelSegments throwing: Markup extension body '{RawBody}' is invalid - unmatched closing brace", rawBody);
                    throw CreateXamlException($"Markup extension body '{rawBody}' is invalid.");
                }

                continue;
            }

            if (ch != ',' || braceDepth != 0)
            {
                continue;
            }

            var segment = body[segmentStart..i].Trim();
            Log.Debug("[XamlLoader] At position {Index}, found segment separator, segment={Segment}", i, segment);
            if (segment.Length > 0)
            {
                segments.Add(segment);
                Log.Debug("[XamlLoader] Added segment, total segments={Count}", segments.Count);
            }

            segmentStart = i + 1;
        }

        if (braceDepth != 0)
        {
            Log.Error("[XamlLoader] SplitTopLevelSegments throwing: Markup extension body '{RawBody}' is invalid - unmatched braces", rawBody);
            throw CreateXamlException($"Markup extension body '{rawBody}' is invalid.");
        }

        var tail = body[segmentStart..].Trim();
        Log.Debug("[XamlLoader] Final tail segment={Tail}", tail);
        if (tail.Length > 0)
        {
            segments.Add(tail);
            Log.Debug("[XamlLoader] Added tail segment, total segments={Count}", segments.Count);
        }

        Log.Debug("[XamlLoader] SplitTopLevelSegments returning {Count} segments", segments.Count);
        return segments;
    }


    private static bool TryParseNamedOrPositionalValue(
        MarkupExtensionExpression expression,
        string namedKey,
        out string value)
    {
        Log.Debug("[XamlLoader] TryParseNamedOrPositionalValue called with namedKey={NamedKey}, expression has {SegmentCount} segments", namedKey, expression.Segments.Count);
        value = string.Empty;
        var namedValue = default(string);
        var positionalValue = default(string);

        foreach (var segment in expression.Segments)
        {
            Log.Debug("[XamlLoader] Processing segment={Segment}", segment);
            var equalsIndex = segment.IndexOf('=');
            if (equalsIndex > 0 && equalsIndex < segment.Length - 1)
            {
                var key = segment[..equalsIndex].Trim();
                var candidateValue = segment[(equalsIndex + 1)..].Trim();
                Log.Debug("[XamlLoader] Found named value: key={Key}, candidateValue={CandidateValue}", key, candidateValue);
                if (string.Equals(key, namedKey, StringComparison.OrdinalIgnoreCase))
                {
                    namedValue = candidateValue;
                    Log.Debug("[XamlLoader] Matched named key={NamedKey}", namedKey);
                }

                continue;
            }

            if (positionalValue == null)
            {
                positionalValue = segment.Trim();
                Log.Debug("[XamlLoader] Set positional value={PositionalValue}", positionalValue);
            }
        }

        if (!string.IsNullOrWhiteSpace(namedValue))
        {
            value = namedValue!;
            Log.Debug("[XamlLoader] TryParseNamedOrPositionalValue returning true with named value={Value}", value);
            return true;
        }

        if (!string.IsNullOrWhiteSpace(positionalValue))
        {
            value = positionalValue!;
            Log.Debug("[XamlLoader] TryParseNamedOrPositionalValue returning true with positional value={Value}", value);
            return true;
        }

        Log.Debug("[XamlLoader] TryParseNamedOrPositionalValue returning false");
        return false;
    }


    private static bool TryApplyAttachedPropertyElement(
        object target,
        Type ownerType,
        string propertyName,
        XElement propertyElement,
        object? codeBehind,
        FrameworkElement? resourceScope)
    {
        Log.Debug("[XamlLoader] TryApplyAttachedPropertyElement called with target={Target}, ownerType={OwnerType}, propertyName={PropertyName}", target, ownerType.FullName, propertyName);
        var contentElement = GetSingleChildElementOrThrow(
            propertyElement,
            $"Property element '{propertyElement.Name.LocalName}' must contain exactly one child element.",
            propertyElement);
        Log.Debug("[XamlLoader] Got single child element={ChildElement}", contentElement.Name.LocalName);
        var value = BuildObject(contentElement, codeBehind, target as FrameworkElement ?? resourceScope);
        Log.Debug("[XamlLoader] Built object value type={ValueType}", value.GetType().Name);
        var setter = ResolveAttachedSetter(ownerType, target.GetType(), propertyName, value.GetType());
        if (setter == null)
        {
            Log.Debug("[XamlLoader] TryApplyAttachedPropertyElement early return: no compatible setter found");
            return false;
        }

        Log.Debug("[XamlLoader] Invoking setter={Setter} on target={Target}", setter.Name, target);
        setter.Invoke(null, new[] { target, value });
        Log.Information("[XamlLoader] TryApplyAttachedPropertyElement successfully applied attached property {PropertyName} to target={Target}", propertyName, target);
        return true;
    }


    private static MethodInfo? ResolveAttachedSetter(
        Type ownerType,
        Type targetType,
        string propertyName,
        Type valueType)
    {
        Log.Debug("[XamlLoader] ResolveAttachedSetter called with ownerType={OwnerType}, targetType={TargetType}, propertyName={PropertyName}, valueType={ValueType}", ownerType.FullName, targetType.FullName, propertyName, valueType.FullName);
        var result = XamlTypeResolver.ResolveAttachedSetter(ownerType, targetType, propertyName, valueType);
        Log.Debug("[XamlLoader] ResolveAttachedSetter returning setter={Setter}", result?.Name ?? "null");
        return result;
    }


    private static bool IsCompatibleAttachedSetter(MethodInfo method, string setterName, Type targetType, Type valueType)
    {
        Log.Debug("[XamlLoader] IsCompatibleAttachedSetter called with method={Method}, setterName={SetterName}, targetType={TargetType}, valueType={ValueType}", method.Name, setterName, targetType.FullName, valueType.FullName);
        if (method.Name != setterName)
        {
            Log.Debug("[XamlLoader] IsCompatibleAttachedSetter early return: method name mismatch");
            return false;
        }

        var parameters = XamlTypeResolver.GetMethodParameters(method);
        Log.Debug("[XamlLoader] Method has {ParamCount} parameters", parameters.Length);
        if (parameters.Length != 2)
        {
            Log.Debug("[XamlLoader] IsCompatibleAttachedSetter early return: parameter count mismatch");
            return false;
        }

        var isCompatible = parameters[0].ParameterType.IsAssignableFrom(targetType) &&
               parameters[1].ParameterType.IsAssignableFrom(valueType);
        Log.Debug("[XamlLoader] IsCompatibleAttachedSetter returning {IsCompatible}", isCompatible);
        return isCompatible;
    }


    private readonly struct MarkupExtensionExpression
    {
        public MarkupExtensionExpression(string name, string body, List<string> segments)
        {
            Name = name;
            Body = body;
            Segments = segments;
        }

        public string Name { get; }

        public string Body { get; }

        public List<string> Segments { get; }
    }


    private sealed class DeferredXReference
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<DeferredXReference>();

        public DeferredXReference(string name)
        {
            Log.Debug("[XamlLoader] DeferredXReference created with name={Name}", name);
            Name = name;
        }

        public string Name { get; }
    }

}
