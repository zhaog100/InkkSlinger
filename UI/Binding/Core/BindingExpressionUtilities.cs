using System;
using System.Globalization;
using System.Reflection;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class BindingExpressionUtilities
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(BindingExpressionUtilities));

    public static BindingMode ResolveEffectiveMode(BindingBase binding, DependencyObject target, DependencyProperty targetProperty)
    {
        Log.Debug("[BindingExpressionUtilities] ResolveEffectiveMode called with binding.Mode={BindingMode}, target={Target}, targetProperty={TargetProperty}", binding.Mode, target, targetProperty);

        if (binding.Mode != BindingMode.Default)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveEffectiveMode exiting early - binding.Mode is not Default, returning {BindingMode}", binding.Mode);
            return binding.Mode;
        }

        var metadata = targetProperty.GetMetadata(target);
        var result = metadata.BindsTwoWayByDefault ? BindingMode.TwoWay : BindingMode.OneWay;
        Log.Debug("[BindingExpressionUtilities] ResolveEffectiveMode returning {BindingMode} based on metadata.BindsTwoWayByDefault={BindsTwoWayByDefault}", result, metadata.BindsTwoWayByDefault);
        return result;
    }

    public static UpdateSourceTrigger ResolveEffectiveUpdateSourceTrigger(BindingBase binding, DependencyObject target, DependencyProperty targetProperty)
    {
        Log.Debug("[BindingExpressionUtilities] ResolveEffectiveUpdateSourceTrigger called with binding.UpdateSourceTrigger={UpdateSourceTrigger}, target={Target}, targetProperty={TargetProperty}", binding.UpdateSourceTrigger, target, targetProperty);

        if (binding.UpdateSourceTrigger != UpdateSourceTrigger.Default)
        {
            var result = binding.UpdateSourceTrigger;
            Log.Debug("[BindingExpressionUtilities] ResolveEffectiveUpdateSourceTrigger exiting early - binding.UpdateSourceTrigger != Default, returning {UpdateSourceTrigger}", result);
            return result;
        }

        if (target is TextBox && ReferenceEquals(targetProperty, TextBox.TextProperty))
        {
            Log.Debug("[BindingExpressionUtilities] ResolveEffectiveUpdateSourceTrigger - target is TextBox and targetProperty is TextBox.TextProperty, returning UpdateSourceTrigger.LostFocus");
            return UpdateSourceTrigger.LostFocus;
        }

        Log.Debug("[BindingExpressionUtilities] ResolveEffectiveUpdateSourceTrigger returning default UpdateSourceTrigger.PropertyChanged");
        return UpdateSourceTrigger.PropertyChanged;
    }

    public static bool SupportsSourceToTarget(BindingMode mode)
    {
        Log.Debug("[BindingExpressionUtilities] SupportsSourceToTarget called with mode={BindingMode}", mode);
        var result = mode == BindingMode.OneWay || mode == BindingMode.TwoWay || mode == BindingMode.OneTime;
        Log.Debug("[BindingExpressionUtilities] SupportsSourceToTarget returning {Result} for mode={BindingMode}", result, mode);
        return result;
    }

    public static bool SupportsTargetToSource(BindingMode mode)
    {
        Log.Debug("[BindingExpressionUtilities] SupportsTargetToSource called with mode={BindingMode}", mode);
        var result = mode == BindingMode.TwoWay || mode == BindingMode.OneWayToSource;
        Log.Debug("[BindingExpressionUtilities] SupportsTargetToSource returning {Result} for mode={BindingMode}", result, mode);
        return result;
    }

    public static object? ResolveSource(DependencyObject target, Binding binding)
    {
        Log.Debug("[BindingExpressionUtilities] ResolveSource called with target={Target}, binding.HasSource={HasSource}, binding.ElementName={ElementName}, binding.RelativeSourceMode={RelativeSourceMode}", target, binding.Source != null, binding.ElementName, binding.RelativeSourceMode);

        if (binding.Source != null)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveSource - binding.Source is set, returning binding.Source");
            return binding.Source;
        }

        if (!string.IsNullOrWhiteSpace(binding.ElementName))
        {
            Log.Debug("[BindingExpressionUtilities] ResolveSource - binding.ElementName is set to '{ElementName}', resolving via ResolveElementNameSource", binding.ElementName);
            return ResolveElementNameSource(target, binding.ElementName);
        }

        if (binding.RelativeSourceMode != RelativeSourceMode.None)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveSource - binding.RelativeSourceMode is {RelativeSourceMode}, resolving via ResolveRelativeSource", binding.RelativeSourceMode);
            return ResolveRelativeSource(target, binding);
        }

        if (target is FrameworkElement element)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveSource - target is FrameworkElement, returning element.DataContext");
            return element.DataContext;
        }

        Log.Debug("[BindingExpressionUtilities] ResolveSource - no source resolved, returning null");
        return null;
    }

    public static object? ResolvePathValue(object source, string path)
    {
        Log.Debug("[BindingExpressionUtilities] ResolvePathValue called with source={Source}, path={Path}", source, path);

        var segments = GetPathSegments(path);
        Log.Debug("[BindingExpressionUtilities] ResolvePathValue - path segments count={SegmentCount}", segments.Length);

        if (segments.Length == 0)
        {
            Log.Debug("[BindingExpressionUtilities] ResolvePathValue - no segments, returning source directly");
            return source;
        }

        object? current = source;
        var segmentIndex = 0;
        foreach (var segment in segments)
        {
            segmentIndex++;
            Log.Debug("[BindingExpressionUtilities] ResolvePathValue iterating segment {SegmentIndex}/{TotalSegments}: segment={Segment}, current={Current}", segmentIndex, segments.Length, segment, current);

            if (current == null)
            {
                Log.Debug("[BindingExpressionUtilities] ResolvePathValue - current is null at segment '{Segment}', returning null", segment);
                return null;
            }

            var property = current.GetType().GetProperty(segment, BindingFlags.Instance | BindingFlags.Public);
            if (property == null)
            {
                Log.Debug("[BindingExpressionUtilities] ResolvePathValue - property '{Segment}' not found on type {Type}, returning null", segment, current.GetType().FullName);
                return null;
            }

            current = property.GetValue(current);
        }

        Log.Debug("[BindingExpressionUtilities] ResolvePathValue completed, returning {Result}", current);
        return current;
    }

    public static bool TrySetPathValue(object source, string path, object? value)
    {
        Log.Debug("[BindingExpressionUtilities] TrySetPathValue called with source={Source}, path={Path}, value={Value}", source, path, value);

        var segments = GetPathSegments(path);
        Log.Debug("[BindingExpressionUtilities] TrySetPathValue - path segments count={SegmentCount}", segments.Length);

        if (segments.Length == 0)
        {
            Log.Debug("[BindingExpressionUtilities] TrySetPathValue - no segments, returning false");
            return false;
        }

        object? current = source;
        for (var i = 0; i < segments.Length - 1; i++)
        {
            Log.Debug("[BindingExpressionUtilities] TrySetPathValue navigating segment {SegmentIndex}: segment={Segment}, current={Current}", i, segments[i], current);

            if (current == null)
            {
                Log.Debug("[BindingExpressionUtilities] TrySetPathValue - current is null at segment '{Segment}', returning false", segments[i]);
                return false;
            }

            var navigation = current.GetType().GetProperty(segments[i], BindingFlags.Instance | BindingFlags.Public);
            if (navigation == null)
            {
                Log.Debug("[BindingExpressionUtilities] TrySetPathValue - navigation property '{Segment}' not found on type {Type}, returning false", segments[i], current.GetType().FullName);
                return false;
            }

            current = navigation.GetValue(current);
        }

        if (current == null)
        {
            Log.Debug("[BindingExpressionUtilities] TrySetPathValue - current is null before leaf property, returning false");
            return false;
        }

        var leaf = current.GetType().GetProperty(segments[^1], BindingFlags.Instance | BindingFlags.Public);
        Log.Debug("[BindingExpressionUtilities] TrySetPathValue - leaf property '{Leaf}' found={Found}, CanWrite={CanWrite}", segments[^1], leaf != null, leaf?.CanWrite);

        if (leaf == null || !leaf.CanWrite)
        {
            Log.Debug("[BindingExpressionUtilities] TrySetPathValue - leaf property is null or read-only, returning false");
            return false;
        }

        var assignable = value == null || leaf.PropertyType.IsInstanceOfType(value);
        Log.Debug("[BindingExpressionUtilities] TrySetPathValue - value assignable to leaf property type {LeafType}: {Assignable}", leaf.PropertyType.FullName, assignable);

        if (!assignable)
        {
            Log.Debug("[BindingExpressionUtilities] TrySetPathValue - value not assignable, returning false");
            return false;
        }

        leaf.SetValue(current, value);
        Log.Information("[BindingExpressionUtilities] TrySetPathValue - successfully set path '{Path}' on source {Source}", path, source);
        return true;
    }

    public static bool TryGetPathSourceAndLeafProperty(object source, string path, out object? leafSource, out string? leafProperty)
    {
        Log.Debug("[BindingExpressionUtilities] TryGetPathSourceAndLeafProperty called with source={Source}, path={Path}", source, path);

        leafSource = null;
        leafProperty = null;

        var segments = GetPathSegments(path);
        Log.Debug("[BindingExpressionUtilities] TryGetPathSourceAndLeafProperty - path segments count={SegmentCount}", segments.Length);

        if (segments.Length == 0)
        {
            leafSource = source;
            Log.Debug("[BindingExpressionUtilities] TryGetPathSourceAndLeafProperty - no segments, returning true with leafSource=source");
            return true;
        }

        object? current = source;
        for (var i = 0; i < segments.Length - 1; i++)
        {
            Log.Debug("[BindingExpressionUtilities] TryGetPathSourceAndLeafProperty navigating segment {SegmentIndex}: segment={Segment}, current={Current}", i, segments[i], current);

            if (current == null)
            {
                Log.Debug("[BindingExpressionUtilities] TryGetPathSourceAndLeafProperty - current is null at segment '{Segment}', returning false", segments[i]);
                return false;
            }

            var navigation = current.GetType().GetProperty(segments[i], BindingFlags.Instance | BindingFlags.Public);
            if (navigation == null)
            {
                Log.Debug("[BindingExpressionUtilities] TryGetPathSourceAndLeafProperty - navigation property '{Segment}' not found on type {Type}, returning false", segments[i], current.GetType().FullName);
                return false;
            }

            current = navigation.GetValue(current);
        }

        if (current == null)
        {
            Log.Debug("[BindingExpressionUtilities] TryGetPathSourceAndLeafProperty - current is null before leaf property, returning false");
            return false;
        }

        leafSource = current;
        leafProperty = segments[^1];
        Log.Debug("[BindingExpressionUtilities] TryGetPathSourceAndLeafProperty succeeded - leafSource={LeafSource}, leafProperty={LeafProperty}", leafSource, leafProperty);
        return true;
    }

    public static bool TryGetPropertyValue(object source, string propertyName, out object? value)
    {
        Log.Debug("[BindingExpressionUtilities] TryGetPropertyValue called with source={Source}, propertyName={PropertyName}", source, propertyName);

        var property = source.GetType().GetProperty(propertyName, BindingFlags.Instance | BindingFlags.Public);
        if (property == null)
        {
            Log.Debug("[BindingExpressionUtilities] TryGetPropertyValue - property '{PropertyName}' not found on type {Type}, returning false", propertyName, source.GetType().FullName);
            value = null;
            return false;
        }

        value = property.GetValue(source);
        Log.Debug("[BindingExpressionUtilities] TryGetPropertyValue succeeded, returning true with value={Value}", value);
        return true;
    }

    public static string[] GetPathSegments(string? path)
    {
        Log.Debug("[BindingExpressionUtilities] GetPathSegments called with path={Path}", path);

        if (string.IsNullOrWhiteSpace(path))
        {
            Log.Debug("[BindingExpressionUtilities] GetPathSegments - path is null/empty/whitespace, returning empty array");
            return [];
        }

        var result = path.Split('.', StringSplitOptions.RemoveEmptyEntries);
        Log.Debug("[BindingExpressionUtilities] GetPathSegments - returning {Count} segments: {Segments}", result.Length, result);
        return result;
    }

    public static bool ShouldReactToObservedPropertyChange(string? observedPropertyName, string? changedPropertyName)
    {
        Log.Debug("[BindingExpressionUtilities] ShouldReactToObservedPropertyChange called with observedPropertyName={ObservedPropertyName}, changedPropertyName={ChangedPropertyName}", observedPropertyName, changedPropertyName);

        if (string.IsNullOrWhiteSpace(observedPropertyName) || string.IsNullOrWhiteSpace(changedPropertyName))
        {
            Log.Debug("[BindingExpressionUtilities] ShouldReactToObservedPropertyChange - one or both names are null/empty/whitespace, returning true");
            return true;
        }

        var result = string.Equals(observedPropertyName, changedPropertyName, StringComparison.Ordinal);
        Log.Debug("[BindingExpressionUtilities] ShouldReactToObservedPropertyChange - string.Equals result={Result}, returning {Result}", result);
        return result;
    }

    public static BindingGroup? ResolveBindingGroup(DependencyObject target, string? bindingGroupName)
    {
        Log.Debug("[BindingExpressionUtilities] ResolveBindingGroup called with target={Target}, bindingGroupName={BindingGroupName}", target, bindingGroupName);

        if (target is not UIElement targetElement)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveBindingGroup - target is not UIElement, returning null");
            return null;
        }

        if (string.IsNullOrWhiteSpace(bindingGroupName))
        {
            Log.Debug("[BindingExpressionUtilities] ResolveBindingGroup - bindingGroupName is null/empty/whitespace, using target switch");

            var result = target switch
            {
                FrameworkElement targetFrameworkElement => targetFrameworkElement.GetValue<BindingGroup>(FrameworkElement.BindingGroupProperty),
                _ => FindNearestBindingGroup(targetElement)
            };

            Log.Debug("[BindingExpressionUtilities] ResolveBindingGroup - target switch result={Result}", result);
            return result;
        }

        var namedResult = FindNamedBindingGroup(targetElement, bindingGroupName);
        Log.Debug("[BindingExpressionUtilities] ResolveBindingGroup - FindNamedBindingGroup result={Result} for name={BindingGroupName}", namedResult, bindingGroupName);
        return namedResult;
    }

    public static ValidationError CreateExceptionValidationError(
        BindingBase binding,
        object bindingExpression,
        Exception exception,
        UpdateSourceExceptionFilterCallback? exceptionFilter)
    {
        Log.Debug("[BindingExpressionUtilities] CreateExceptionValidationError called with binding={Binding}, bindingExpression={BindingExpression}, exception={Exception}, hasExceptionFilter={HasExceptionFilter}", binding, bindingExpression, exception.Message, exceptionFilter != null);

        if (exceptionFilter != null)
        {
            Log.Debug("[BindingExpressionUtilities] CreateExceptionValidationError - invoking exceptionFilter");
            var filtered = exceptionFilter(bindingExpression, exception);
            Log.Debug("[BindingExpressionUtilities] CreateExceptionValidationError - exceptionFilter returned {FilteredType}", filtered?.GetType().FullName ?? "null");

            if (filtered is ValidationError validationError)
            {
                Log.Information("[BindingExpressionUtilities] CreateExceptionValidationError - filtered is ValidationError, returning it");
                return validationError;
            }

            if (filtered != null)
            {
                Log.Information("[BindingExpressionUtilities] CreateExceptionValidationError - filtered is non-null non-ValidationError, wrapping in ValidationError");
                return new ValidationError(null, binding, filtered);
            }
        }

        Log.Information("[BindingExpressionUtilities] CreateExceptionValidationError - no filter or filter returned null, wrapping exception in ValidationError");
        return new ValidationError(null, binding, exception);
    }

    private static object? ResolveElementNameSource(DependencyObject target, string name)
    {
        Log.Debug("[BindingExpressionUtilities] ResolveElementNameSource called with target={Target}, name={Name}", target, name);

        if (target is not FrameworkElement targetElement)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveElementNameSource - target is not FrameworkElement, returning null");
            return null;
        }

        var root = GetElementTreeRoot(targetElement);
        Log.Debug("[BindingExpressionUtilities] ResolveElementNameSource - root element retrieved: {Root}", root != null);

        var result = root?.FindName(name);
        Log.Debug("[BindingExpressionUtilities] ResolveElementNameSource - FindName('{Name}') result={Result}", name, result);
        return result;
    }

    private static object? ResolveRelativeSource(DependencyObject target, Binding binding)
    {
        Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource called with target={Target}, RelativeSourceMode={RelativeSourceMode}", target, binding.RelativeSourceMode);

        if (target is not UIElement targetElement)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource - target is not UIElement, returning null");
            return null;
        }

        if (binding.RelativeSourceMode == RelativeSourceMode.Self)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource - RelativeSourceMode is Self, returning target");
            return target;
        }

        if (binding.RelativeSourceMode == RelativeSourceMode.TemplatedParent)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource - RelativeSourceMode is TemplatedParent, traversing visual tree");
            for (var current = targetElement.VisualParent; current != null; current = current.VisualParent)
            {
                if (current is Control control)
                {
                    Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource - Found Control at visual parent, returning control");
                    return control;
                }
            }

            Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource - TemplatedParent - no Control found in visual tree, returning null");
            return null;
        }

        if (binding.RelativeSourceMode == RelativeSourceMode.FindAncestor)
        {
            var ancestorType = binding.RelativeSourceAncestorType ?? typeof(UIElement);
            var remainingMatches = Math.Max(1, binding.RelativeSourceAncestorLevel);
            Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource - RelativeSourceMode is FindAncestor, ancestorType={AncestorType}, level={Level}", ancestorType.FullName, remainingMatches);

            for (var current = targetElement.VisualParent; current != null; current = current.VisualParent)
            {
                if (!ancestorType.IsInstanceOfType(current))
                {
                    Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource FindAncestor - current {CurrentType} does not match ancestorType {AncestorType}, continuing", current.GetType().FullName, ancestorType.FullName);
                    continue;
                }

                remainingMatches--;
                Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource FindAncestor - matched ancestor type, remainingMatches={RemainingMatches}", remainingMatches);

                if (remainingMatches == 0)
                {
                    Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource FindAncestor - found matching ancestor, returning {CurrentType}", current.GetType().FullName);
                    return current;
                }
            }
        }

        if (binding.RelativeSourceMode == RelativeSourceMode.PreviousData)
        {
            Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource - RelativeSourceMode is PreviousData, resolving via ResolvePreviousData");
            return ResolvePreviousData(targetElement);
        }

        Log.Debug("[BindingExpressionUtilities] ResolveRelativeSource - unhandled RelativeSourceMode, returning null");
        return null;
    }

    private static FrameworkElement? GetElementTreeRoot(FrameworkElement element)
    {
        Log.Debug("[BindingExpressionUtilities] GetElementTreeRoot called with element={Element}", element);

        UIElement current = element;
        UIElement? next = GetTreeParent(current);
        var iterations = 0;
        while (next != null)
        {
            iterations++;
            current = next;
            next = GetTreeParent(current);
        }

        Log.Debug("[BindingExpressionUtilities] GetElementTreeRoot - traversed {Iterations} iterations, root={Root}", iterations, current as FrameworkElement);
        return current as FrameworkElement;
    }

    private static BindingGroup? FindNearestBindingGroup(UIElement targetElement)
    {
        Log.Debug("[BindingExpressionUtilities] FindNearestBindingGroup called with targetElement={TargetElement}", targetElement);

        var iterations = 0;
        for (var current = targetElement; current != null; current = GetTreeParent(current))
        {
            iterations++;
            if (current is not FrameworkElement frameworkElement)
            {
                Log.Debug("[BindingExpressionUtilities] FindNearestBindingGroup iteration {Iterations} - current is not FrameworkElement, continuing", iterations);
                continue;
            }

            var group = frameworkElement.GetValue<BindingGroup>(FrameworkElement.BindingGroupProperty);
            Log.Debug("[BindingExpressionUtilities] FindNearestBindingGroup iteration {Iterations} - FrameworkElement={Element}, group={Group}", iterations, frameworkElement.GetType().FullName, group != null);

            if (group != null)
            {
                Log.Debug("[BindingExpressionUtilities] FindNearestBindingGroup - found group with Name='{GroupName}', returning", group.Name);
                return group;
            }
        }

        Log.Debug("[BindingExpressionUtilities] FindNearestBindingGroup - traversed {Iterations} iterations, no group found, returning null", iterations);
        return null;
    }

    private static BindingGroup? FindNamedBindingGroup(UIElement targetElement, string bindingGroupName)
    {
        Log.Debug("[BindingExpressionUtilities] FindNamedBindingGroup called with targetElement={TargetElement}, bindingGroupName={BindingGroupName}", targetElement, bindingGroupName);

        var iterations = 0;
        for (var current = targetElement; current != null; current = GetTreeParent(current))
        {
            iterations++;
            if (current is not FrameworkElement frameworkElement)
            {
                Log.Debug("[BindingExpressionUtilities] FindNamedBindingGroup iteration {Iterations} - current is not FrameworkElement, continuing", iterations);
                continue;
            }

            var group = frameworkElement.GetValue<BindingGroup>(FrameworkElement.BindingGroupProperty);
            Log.Debug("[BindingExpressionUtilities] FindNamedBindingGroup iteration {Iterations} - FrameworkElement={Element}, group.Name='{GroupName}', matching={Matching}", iterations, frameworkElement.GetType().FullName, group?.Name, string.Equals(group?.Name, bindingGroupName, StringComparison.Ordinal));

            if (group != null && string.Equals(group.Name, bindingGroupName, StringComparison.Ordinal))
            {
                Log.Debug("[BindingExpressionUtilities] FindNamedBindingGroup - found matching group '{GroupName}', returning", group.Name);
                return group;
            }
        }

        Log.Debug("[BindingExpressionUtilities] FindNamedBindingGroup - traversed {Iterations} iterations, no matching group found, returning null", iterations);
        return null;
    }

    private static UIElement? GetTreeParent(UIElement element)
    {
        var result = element.VisualParent ?? element.LogicalParent;
        Log.Debug("[BindingExpressionUtilities] GetTreeParent called for element={Element}, returning {Result}", element, result);
        return result;
    }

    private static object? ResolvePreviousData(UIElement targetElement)
    {
        Log.Debug("[BindingExpressionUtilities] ResolvePreviousData called with targetElement={TargetElement}", targetElement);

        var outerIterations = 0;
        for (var candidate = targetElement; candidate != null; candidate = GetTreeParent(candidate))
        {
            outerIterations++;
            var innerIterations = 0;
            for (var current = candidate; current != null; current = GetTreeParent(current))
            {
                innerIterations++;
                Log.Debug("[BindingExpressionUtilities] ResolvePreviousData outer={OuterIter} inner={InnerIter} - current={CurrentType}", outerIterations, innerIterations, current.GetType().FullName);

                if (current is not ItemsControl itemsControl ||
                    !itemsControl.TryGetGeneratedItemInfo(candidate, out _, out var index))
                {
                    Log.Debug("[BindingExpressionUtilities] ResolvePreviousData - current is not ItemsControl or TryGetGeneratedItemInfo returned false, continuing");
                    continue;
                }

                Log.Debug("[BindingExpressionUtilities] ResolvePreviousData - ItemsControl found, index={Index}", index);

                if (index <= 0 ||
                    !itemsControl.TryGetGeneratedItemByIndex(index - 1, out var previous))
                {
                    Log.Debug("[BindingExpressionUtilities] ResolvePreviousData - index <= 0 or TryGetGeneratedItemByIndex returned null, returning null");
                    return null;
                }

                Log.Information("[BindingExpressionUtilities] ResolvePreviousData - found previous data item, returning");
                return previous;
            }
        }

        Log.Debug("[BindingExpressionUtilities] ResolvePreviousData - traversed {OuterIterations} outer iterations, no previous data found, returning null", outerIterations);
        return null;
    }
}
