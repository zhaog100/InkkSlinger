using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Globalization;
using System.Runtime.CompilerServices;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class AnimationPropertyPathResolver
{
    private static readonly object CacheSync = new();
    private static readonly Dictionary<string, IReadOnlyList<PathSegment>> ParsedSegmentsCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<string, Type> ElementTypeCache = new(StringComparer.Ordinal);
    private static readonly Dictionary<(Type OwnerType, string PropertyName), DependencyProperty?> DependencyPropertyCache = new();
    private static readonly Dictionary<(Type CurrentType, string? OwnerTypeName, string PropertyName), PropertyInfo?> PropertyCache = new();
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(AnimationPropertyPathResolver));

    public static AnimationValueSink? Resolve(object root, string propertyPath)
    {
        Log.Debug("[AnimationPropertyPathResolver] Resolve called with root={RootType}, propertyPath={PropertyPath}", root?.GetType().Name, propertyPath);

        if (root == null || string.IsNullOrWhiteSpace(propertyPath))
        {
            Log.Debug("[AnimationPropertyPathResolver] Resolve early return: root or propertyPath is null/empty");
            return null;
        }

        var segments = ParseSegments(propertyPath);
        if (segments.Count == 0)
        {
            Log.Debug("[AnimationPropertyPathResolver] Resolve early return: no segments parsed from propertyPath={PropertyPath}", propertyPath);
            return null;
        }

        object? current = root;
        for (var i = 0; i < segments.Count; i++)
        {
            if (current == null)
            {
                Log.Debug("[AnimationPropertyPathResolver] Resolve early return: current is null at segment index {Index}", i);
                return null;
            }

            var isLast = i == segments.Count - 1;
            var segment = segments[i];
            Log.Debug("[AnimationPropertyPathResolver] Processing segment {Index}/{Total}: isLast={IsLast}, ownerType={OwnerType}, propertyName={PropertyName}, indicesCount={IndicesCount}",
                i, segments.Count, isLast, segment.OwnerTypeName, segment.PropertyName, segment.Indices.Count);

            if (isLast)
            {
                var result = ResolveTerminalSink(current, segment);
                Log.Debug("[AnimationPropertyPathResolver] Resolve returning terminal sink: {Result}", result != null);
                return result;
            }

            current = ResolveIntermediateValue(current, segment);
        }

        Log.Debug("[AnimationPropertyPathResolver] Resolve returning null after loop");
        return null;
    }

    private static AnimationValueSink? ResolveTerminalSink(object current, PathSegment segment)
    {
        Log.Debug("[AnimationPropertyPathResolver] ResolveTerminalSink called with current={CurrentType}, ownerType={OwnerTypeName}, propertyName={PropertyName}",
            current.GetType().Name, segment.OwnerTypeName, segment.PropertyName);

        if (current is DependencyObject dependencyObject)
        {
            var ownerType = segment.OwnerTypeName == null ? dependencyObject.GetType() : ResolveElementType(segment.OwnerTypeName);
            Log.Debug("[AnimationPropertyPathResolver] Resolved ownerType={OwnerType} for DependencyObject path", ownerType.Name);

            var dp = ResolveDependencyPropertyOnType(ownerType, segment.PropertyName);
            if (dp != null)
            {
                Log.Debug("[AnimationPropertyPathResolver] Found DependencyProperty={PropertyName} on type={OwnerType}", dp.Name, ownerType.Name);
                return new DependencyPropertyAnimationSink(dependencyObject, dp);
            }
            else
            {
                Log.Debug("[AnimationPropertyPathResolver] DependencyProperty not found: {PropertyName} on type={OwnerType}", segment.PropertyName, ownerType.Name);
            }
        }
        else
        {
            Log.Debug("[AnimationPropertyPathResolver] Current is not DependencyObject, falling through to CLR property resolution");
        }

        var property = ResolveProperty(current.GetType(), segment.OwnerTypeName, segment.PropertyName);
        if (property == null)
        {
            Log.Debug("[AnimationPropertyPathResolver] CLR property not found: {PropertyName}", segment.PropertyName);
            return null;
        }

        if (!property.CanWrite || !property.CanRead)
        {
            Log.Debug("[AnimationPropertyPathResolver] CLR property is not readable/writable: {PropertyName}, CanWrite={CanWrite}, CanRead={CanRead}",
                property.Name, property.CanWrite, property.CanRead);
            return null;
        }

        Log.Debug("[AnimationPropertyPathResolver] Using ClrPropertyAnimationSink for property={PropertyName} on type={DeclaringType}",
            property.Name, property.DeclaringType?.Name);
        return new ClrPropertyAnimationSink(current, property);
    }

    private static object? ResolveIntermediateValue(object current, PathSegment segment)
    {
        Log.Debug("[AnimationPropertyPathResolver] ResolveIntermediateValue called with current={CurrentType}, ownerType={OwnerTypeName}, propertyName={PropertyName}",
            current.GetType().Name, segment.OwnerTypeName, segment.PropertyName);

        var property = ResolveProperty(current.GetType(), segment.OwnerTypeName, segment.PropertyName);
        if (property == null || !property.CanRead)
        {
            Log.Debug("[AnimationPropertyPathResolver] ResolveIntermediateValue early return: property is null or not readable, property={PropertyName}, CanRead={CanRead}",
                property?.Name, property?.CanRead);
            return null;
        }

        var value = property.GetValue(current);
        Log.Debug("[AnimationPropertyPathResolver] Got intermediate value: {ValueType}", value?.GetType().Name ?? "null");

        if (segment.Indices.Count > 0)
        {
            Log.Debug("[AnimationPropertyPathResolver] Applying {IndicesCount} indices to intermediate value", segment.Indices.Count);
            return ApplyIndices(value, segment.Indices);
        }

        return value;
    }

    private static PropertyInfo? ResolveProperty(Type currentType, string? ownerTypeName, string propertyName)
    {
        Log.Debug("[AnimationPropertyPathResolver] ResolveProperty called with currentType={CurrentType}, ownerTypeName={OwnerTypeName}, propertyName={PropertyName}",
            currentType.Name, ownerTypeName, propertyName);

        var cacheKey = (currentType, ownerTypeName, propertyName);
        lock (CacheSync)
        {
            if (PropertyCache.TryGetValue(cacheKey, out var cached))
            {
                Log.Debug("[AnimationPropertyPathResolver] ResolveProperty cache hit: {CacheHit}", cached != null);
                return cached;
            }
        }

        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.FlattenHierarchy;
        PropertyInfo? resolved = null;

        if (!string.IsNullOrWhiteSpace(ownerTypeName))
        {
            Log.Debug("[AnimationPropertyPathResolver] Owner type specified: {OwnerTypeName}, resolving", ownerTypeName);
            var ownerType = ResolveElementType(ownerTypeName);
            if (ownerType.IsAssignableFrom(currentType))
            {
                Log.Debug("[AnimationPropertyPathResolver] CurrentType is assignable from OwnerType, searching properties");
                resolved = currentType.GetProperty(propertyName, flags) ?? ownerType.GetProperty(propertyName, flags);
            }
            else
            {
                Log.Debug("[AnimationPropertyPathResolver] CurrentType is NOT assignable from OwnerType, skipping");
            }
        }

        if (resolved == null)
        {
            Log.Debug("[AnimationPropertyPathResolver] No explicit owner or not found, searching on currentType directly");
            resolved = currentType.GetProperty(propertyName, flags);
        }

        lock (CacheSync)
        {
            PropertyCache[cacheKey] = resolved;
        }

        Log.Debug("[AnimationPropertyPathResolver] ResolveProperty result: {PropertyName}, resolved={Resolved}", propertyName, resolved != null);
        return resolved;
    }

    private static Type ResolveElementType(string typeName)
    {
        Log.Debug("[AnimationPropertyPathResolver] ResolveElementType called with typeName={TypeName}", typeName);

        lock (CacheSync)
        {
            if (ElementTypeCache.TryGetValue(typeName, out var cached))
            {
                Log.Debug("[AnimationPropertyPathResolver] ResolveElementType cache hit: {TypeName} -> {CachedType}", typeName, cached.Name);
                return cached;
            }
        }

        Log.Debug("[AnimationPropertyPathResolver] Searching for type in UIElement assembly: {TypeName}", typeName);
        var type = typeof(UIElement).Assembly
            .GetTypes()
            .FirstOrDefault(t => t.IsPublic && string.Equals(t.Name, typeName, StringComparison.Ordinal));
        if (type != null)
        {
            Log.Debug("[AnimationPropertyPathResolver] Type resolved: {TypeName} -> {FoundType}", typeName, type.Name);
            lock (CacheSync)
            {
                ElementTypeCache[typeName] = type;
            }

            return type;
        }

        Log.Error("[AnimationPropertyPathResolver] Type could not be resolved for target property path: {TypeName}", typeName);
        throw new InvalidOperationException($"Type '{typeName}' could not be resolved for target property path.");
    }

    private static DependencyProperty? ResolveDependencyPropertyOnType(Type ownerType, string propertyName)
    {
        Log.Debug("[AnimationPropertyPathResolver] ResolveDependencyPropertyOnType called with ownerType={OwnerType}, propertyName={PropertyName}",
            ownerType.Name, propertyName);

        var cacheKey = (ownerType, propertyName);
        lock (CacheSync)
        {
            if (DependencyPropertyCache.TryGetValue(cacheKey, out var cached))
            {
                Log.Debug("[AnimationPropertyPathResolver] ResolveDependencyPropertyOnType cache hit: {PropertyName} on {OwnerType}, found={Found}",
                    propertyName, ownerType.Name, cached != null);
                return cached;
            }
        }

        var fieldName = propertyName + "Property";
        Log.Debug("[AnimationPropertyPathResolver] Looking for static field: {FieldName}", fieldName);

        DependencyProperty? resolved = null;
        for (var current = ownerType; current != null; current = current.BaseType)
        {
            Log.Debug("[AnimationPropertyPathResolver] Searching in type: {CurrentType}", current.Name);
            var field = current.GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
            if (field?.FieldType == typeof(DependencyProperty))
            {
                resolved = (DependencyProperty?)field.GetValue(null);
                Log.Debug("[AnimationPropertyPathResolver] Found DependencyProperty field in type={FoundInType}, resolved={Resolved}", current.Name, resolved != null);
                break;
            }
        }

        lock (CacheSync)
        {
            DependencyPropertyCache[cacheKey] = resolved;
        }

        Log.Debug("[AnimationPropertyPathResolver] ResolveDependencyPropertyOnType result for {PropertyName} on {OwnerType}: {Found}", propertyName, ownerType.Name, resolved != null);
        return resolved;
    }

    private static IReadOnlyList<PathSegment> ParseSegments(string propertyPath)
    {
        Log.Debug("[AnimationPropertyPathResolver] ParseSegments called with propertyPath={PropertyPath}", propertyPath);

        lock (CacheSync)
        {
            if (ParsedSegmentsCache.TryGetValue(propertyPath, out var cached))
            {
                Log.Debug("[AnimationPropertyPathResolver] ParseSegments cache hit: {PropertyPath} -> {SegmentCount} segments", propertyPath, cached.Count);
                return cached;
            }
        }

        Log.Debug("[AnimationPropertyPathResolver] Parsing property path: {PropertyPath}", propertyPath);
        var segments = new List<string>();
        var start = 0;
        var parenDepth = 0;
        var bracketDepth = 0;

        for (var i = 0; i < propertyPath.Length; i++)
        {
            var ch = propertyPath[i];
            if (ch == '(')
            {
                parenDepth++;
            }
            else if (ch == ')')
            {
                parenDepth = Math.Max(0, parenDepth - 1);
            }
            else if (ch == '[')
            {
                bracketDepth++;
            }
            else if (ch == ']')
            {
                bracketDepth = Math.Max(0, bracketDepth - 1);
            }
            else if (ch == '.' && parenDepth == 0 && bracketDepth == 0)
            {
                var token = propertyPath[start..i].Trim();
                if (token.Length > 0)
                {
                    segments.Add(token);
                    Log.Debug("[AnimationPropertyPathResolver] Added token: {Token}, total segments so far: {Count}", token, segments.Count);
                }

                start = i + 1;
            }
        }

        var last = propertyPath[start..].Trim();
        if (last.Length > 0)
        {
            segments.Add(last);
            Log.Debug("[AnimationPropertyPathResolver] Added final token: {Token}, total segments: {Count}", last, segments.Count);
        }
        else
        {
            Log.Debug("[AnimationPropertyPathResolver] No final token to add");
        }

        var parsed = segments.Select(ParseSegment).ToArray();
        Log.Debug("[AnimationPropertyPathResolver] Parsed {SegmentCount} segments from propertyPath", parsed.Length);

        lock (CacheSync)
        {
            ParsedSegmentsCache[propertyPath] = parsed;
        }

        return parsed;
    }

    private static PathSegment ParseSegment(string token)
    {
        Log.Debug("[AnimationPropertyPathResolver] ParseSegment called with token={Token}", token);

        var indices = new List<PathIndexToken>();
        var baseToken = token.Trim();

        while (true)
        {
            var closeBracket = baseToken.EndsWith("]", StringComparison.Ordinal);
            var openBracket = closeBracket ? baseToken.LastIndexOf('[') : -1;
            if (!closeBracket || openBracket < 0)
            {
                Log.Debug("[AnimationPropertyPathResolver] ParseSegment breaking on bracket check: closeBracket={CloseBracket}, openBracket={OpenBracket}", closeBracket, openBracket);
                break;
            }

            var indexText = baseToken[(openBracket + 1)..^1].Trim();
            if (indexText.Length == 0)
            {
                Log.Debug("[AnimationPropertyPathResolver] ParseSegment breaking on empty index text");
                break;
            }

            if (int.TryParse(indexText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var numeric))
            {
                Log.Debug("[AnimationPropertyPathResolver] ParseSegment adding numeric index: {NumericIndex}", numeric);
                indices.Insert(0, new PathIndexToken(numeric));
            }
            else
            {
                var cleanedIndex = indexText;
                if ((indexText.StartsWith("'", StringComparison.Ordinal) && indexText.EndsWith("'", StringComparison.Ordinal)) ||
                    (indexText.StartsWith("\"", StringComparison.Ordinal) && indexText.EndsWith("\"", StringComparison.Ordinal)))
                {
                    cleanedIndex = indexText[1..^1];
                    Log.Debug("[AnimationPropertyPathResolver] ParseSegment stripped quotes from string index: {CleanedIndex}", cleanedIndex);
                }

                Log.Debug("[AnimationPropertyPathResolver] ParseSegment adding string index: {StringIndex}", cleanedIndex);
                indices.Insert(0, new PathIndexToken(cleanedIndex));
            }

            baseToken = baseToken[..openBracket].Trim();
            Log.Debug("[AnimationPropertyPathResolver] ParseSegment baseToken after bracket removal: {BaseToken}", baseToken);
        }

        if (baseToken.StartsWith("(", StringComparison.Ordinal) &&
            baseToken.EndsWith(")", StringComparison.Ordinal))
        {
            var inner = baseToken[1..^1].Trim();
            var dot = inner.IndexOf('.');
            if (dot > 0)
            {
                var ownerType = inner[..dot].Trim();
                var propertyName = inner[(dot + 1)..].Trim();
                Log.Debug("[AnimationPropertyPathResolver] ParseSegment returning PathSegment with owner type: {OwnerType}, property: {PropertyName}, indices: {IndicesCount}",
                    ownerType, propertyName, indices.Count);
                return new PathSegment(ownerType, propertyName, indices);
            }
            else
            {
                Log.Debug("[AnimationPropertyPathResolver] ParseSegment found parens but no dot, using whole as property name");
            }
        }

        Log.Debug("[AnimationPropertyPathResolver] ParseSegment returning PathSegment with no owner type, property: {BaseToken}, indices: {IndicesCount}", baseToken, indices.Count);
        return new PathSegment(null, baseToken, indices);
    }

    private static object? ApplyIndices(object? value, IReadOnlyList<PathIndexToken> indices)
    {
        Log.Debug("[AnimationPropertyPathResolver] ApplyIndices called with valueType={ValueType}, indicesCount={IndicesCount}",
            value?.GetType().Name ?? "null", indices.Count);

        var current = value;
        foreach (var index in indices)
        {
            var indexDesc = index.StringValue ?? (index.TryGetInt32(out var n) ? n.ToString() : "unknown");
            Log.Debug("[AnimationPropertyPathResolver] ApplyIndices processing index: {IndexType}, current={CurrentType}",
                indexDesc, current?.GetType().Name ?? "null");

            current = ApplySingleIndex(current, index);
            if (current == null)
            {
                Log.Debug("[AnimationPropertyPathResolver] ApplyIndices early return: null result from ApplySingleIndex");
                return null;
            }
        }

        Log.Debug("[AnimationPropertyPathResolver] ApplyIndices returning: {ResultType}", current?.GetType().Name ?? "null");
        return current;
    }

    private static object? ApplySingleIndex(object? value, PathIndexToken index)
    {
        Log.Debug("[AnimationPropertyPathResolver] ApplySingleIndex called with valueType={ValueType}", value?.GetType().Name ?? "null");

        if (value == null)
        {
            Log.Debug("[AnimationPropertyPathResolver] ApplySingleIndex early return: value is null");
            return null;
        }

        if (index.TryGetInt32(out var numericIndex))
        {
            Log.Debug("[AnimationPropertyPathResolver] ApplySingleIndex numeric index: {NumericIndex}", numericIndex);

            if (value is IList list)
            {
                Log.Debug("[AnimationPropertyPathResolver] Value is IList with Count={Count}", list.Count);
                if (numericIndex >= 0 && numericIndex < list.Count)
                {
                    var result = list[numericIndex];
                    Log.Debug("[AnimationPropertyPathResolver] IList index access succeeded: {ResultType}", result?.GetType().Name ?? "null");
                    return result;
                }

                Log.Debug("[AnimationPropertyPathResolver] IList index out of range: {Index} >= {Count}", numericIndex, list.Count);
                return null;
            }

            Log.Debug("[AnimationPropertyPathResolver] Value is not IList, searching for int indexer");
            var intIndexer = value.GetType()
                .GetDefaultMembers()
                .OfType<PropertyInfo>()
                .FirstOrDefault(p =>
                {
                    var parameters = p.GetIndexParameters();
                    return parameters.Length == 1 && parameters[0].ParameterType == typeof(int) && p.CanRead;
                });
            if (intIndexer != null)
            {
                var result = intIndexer.GetValue(value, new object[] { numericIndex });
                Log.Debug("[AnimationPropertyPathResolver] Int indexer found and invoked: {ResultType}", result?.GetType().Name ?? "null");
                return result;
            }

            Log.Debug("[AnimationPropertyPathResolver] No int indexer found on type={Type}", value.GetType().Name);
            return null;
        }

        var key = index.StringValue;
        if (key == null)
        {
            Log.Debug("[AnimationPropertyPathResolver] ApplySingleIndex early return: string key is null");
            return null;
        }

        Log.Debug("[AnimationPropertyPathResolver] ApplySingleIndex string key: {Key}", key);

        if (value is IDictionary dictionary)
        {
            var contains = dictionary.Contains(key);
            Log.Debug("[AnimationPropertyPathResolver] IDictionary contains key={Contains}", contains);
            return contains ? dictionary[key] : null;
        }

        Log.Debug("[AnimationPropertyPathResolver] Value is not IDictionary, searching for string indexer");
        var stringIndexer = value.GetType()
            .GetDefaultMembers()
            .OfType<PropertyInfo>()
            .FirstOrDefault(p =>
            {
                var parameters = p.GetIndexParameters();
                return parameters.Length == 1 && parameters[0].ParameterType == typeof(string) && p.CanRead;
            });
        if (stringIndexer != null)
        {
            var result = stringIndexer.GetValue(value, new object[] { key });
            Log.Debug("[AnimationPropertyPathResolver] String indexer found and invoked: {ResultType}", result?.GetType().Name ?? "null");
            return result;
        }

        Log.Debug("[AnimationPropertyPathResolver] No string indexer found on type={Type}", value.GetType().Name);
        return null;
    }

    private readonly struct PathSegment
    {
        public PathSegment(string? ownerTypeName, string propertyName, IReadOnlyList<PathIndexToken> indices)
        {
            OwnerTypeName = ownerTypeName;
            PropertyName = propertyName;
            Indices = indices;
        }

        public string? OwnerTypeName { get; }

        public string PropertyName { get; }

        public IReadOnlyList<PathIndexToken> Indices { get; }
    }

    private readonly struct PathIndexToken
    {
        private readonly int? _numericValue;

        public PathIndexToken(int numericValue)
        {
            _numericValue = numericValue;
            StringValue = null;
        }

        public PathIndexToken(string stringValue)
        {
            _numericValue = null;
            StringValue = stringValue;
        }

        public string? StringValue { get; }

        public bool TryGetInt32(out int value)
        {
            if (_numericValue.HasValue)
            {
                value = _numericValue.Value;
                return true;
            }

            value = 0;
            return false;
        }
    }
}

internal readonly struct AnimationLaneKey : IEquatable<AnimationLaneKey>
{
    public AnimationLaneKey(object target, object descriptor)
    {
        Target = target;
        Descriptor = descriptor;
    }

    public object Target { get; }

    public object Descriptor { get; }

    public bool Equals(AnimationLaneKey other)
    {
        return ReferenceEquals(Target, other.Target) &&
               DescriptorEquals(Descriptor, other.Descriptor);
    }

    public override bool Equals(object? obj)
    {
        return obj is AnimationLaneKey other && Equals(other);
    }

    public override int GetHashCode()
    {
        return HashCode.Combine(
            RuntimeHelpers.GetHashCode(Target),
            ComputeDescriptorHashCode(Descriptor));
    }

    private static bool DescriptorEquals(object left, object right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left is PropertyInfo leftProperty && right is PropertyInfo rightProperty)
        {
            return string.Equals(leftProperty.Name, rightProperty.Name, StringComparison.Ordinal) &&
                   leftProperty.MetadataToken == rightProperty.MetadataToken &&
                   Equals(leftProperty.Module, rightProperty.Module);
        }

        return false;
    }

    private static int ComputeDescriptorHashCode(object descriptor)
    {
        if (descriptor is PropertyInfo property)
        {
            return HashCode.Combine(property.Name, property.MetadataToken, property.Module);
        }

        return RuntimeHelpers.GetHashCode(descriptor);
    }
}

internal abstract class AnimationValueSink
{
    public abstract AnimationLaneKey Key { get; }

    public abstract Type ValueType { get; }

    public abstract object? GetValue();

    public abstract void SetValue(object? value);

    public abstract void ClearValue(object? restoreValue);
}

internal sealed class DependencyPropertyAnimationSink : AnimationValueSink
{
    public DependencyPropertyAnimationSink(DependencyObject target, DependencyProperty property)
    {
        Target = target;
        Property = property;
    }

    public DependencyObject Target { get; }

    public DependencyProperty Property { get; }

    public override AnimationLaneKey Key => new(Target, Property);

    public override Type ValueType => Property.PropertyType;

    public override object? GetValue() => Target.GetValue(Property);

    public override void SetValue(object? value) => Target.SetAnimationValue(Property, value);

    public override void ClearValue(object? restoreValue) => Target.ClearAnimationValue(Property);
}

internal sealed class ClrPropertyAnimationSink : AnimationValueSink
{
    public ClrPropertyAnimationSink(object target, PropertyInfo property)
    {
        Target = target;
        Property = property;
    }

    public object Target { get; }

    public PropertyInfo Property { get; }

    public override AnimationLaneKey Key => new(Target, Property);

    public override Type ValueType => Property.PropertyType;

    public override object? GetValue() => Property.GetValue(Target);

    public override void SetValue(object? value)
    {
        try
        {
            Property.SetValue(Target, value);
        }
        catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException inner)
        {
            throw new InvalidOperationException(
                $"Failed to set animated property '{Target.GetType().Name}.{Property.Name}'. The target object rejected mutation.",
                inner);
        }
        catch (InvalidOperationException ex)
        {
            throw new InvalidOperationException(
                $"Failed to set animated property '{Target.GetType().Name}.{Property.Name}'. The target object rejected mutation.",
                ex);
        }
    }

    public override void ClearValue(object? restoreValue) => Property.SetValue(Target, restoreValue);
}
