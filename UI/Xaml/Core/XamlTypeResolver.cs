using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq.Expressions;
using System.Reflection;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class XamlTypeResolver
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(XamlTypeResolver));

    private static readonly ConcurrentDictionary<(Type Type, string PropertyName), PropertyInfo?> WritableProperties = new();
    private static readonly ConcurrentDictionary<(Type Type, string PropertyName), DependencyProperty?> DependencyProperties = new();
    private static readonly ConcurrentDictionary<(Type OwnerType, Type TargetType, string PropertyName), MethodInfo?> AttachedSettersByTarget = new();
    private static readonly ConcurrentDictionary<(Type OwnerType, Type TargetType, string PropertyName, Type ValueType), MethodInfo?> AttachedSetters = new();
    private static readonly ConcurrentDictionary<Type, IReadOnlyDictionary<string, MethodInfo[]>> StaticMethodsByName = new();
    private static readonly ConcurrentDictionary<string, MethodInfo[]> GlobalAttachedSetterCandidates = new(StringComparer.Ordinal);
    private static readonly ConcurrentDictionary<(Type Type, string EventName), EventInfo?> Events = new();
    private static readonly ConcurrentDictionary<(Type Type, string MethodName), MethodInfo?> Methods = new();
    private static readonly ConcurrentDictionary<(Type Type, string MemberName), MemberInfo?> StaticMembers = new();
    private static readonly ConcurrentDictionary<(Type Type, string MemberName), FieldInfo?> Fields = new();
    private static readonly ConcurrentDictionary<(Type Type, string MemberName), PropertyInfo?> Properties = new();
    private static readonly ConcurrentDictionary<(Type Type, string Name), Action<object, object>?> NameAssigners = new();
    private static readonly ConcurrentDictionary<MethodInfo, ParameterInfo[]> MethodParameters = new();

    public static PropertyInfo? GetWritableProperty(Type type, string propertyName)
    {
        Log.Debug("[XamlTypeResolver] GetWritableProperty called with type={Type}, propertyName={PropertyName}", type, propertyName);
        return WritableProperties.GetOrAdd((type, propertyName), key =>
        {
            Log.Debug("[XamlTypeResolver] WritableProperty cache miss for type={Type}, propertyName={PropertyName}, searching hierarchy", key.Type, key.PropertyName);
            var result = FindPropertyInHierarchy(
                key.Type,
                key.PropertyName,
                BindingFlags.Instance | BindingFlags.Public);
            if (result != null)
            {
                Log.Debug("[XamlTypeResolver] WritableProperty found: {PropertyName} on type={Type}", result.Name, key.Type);
            }
            else
            {
                Log.Debug("[XamlTypeResolver] WritableProperty not found for propertyName={PropertyName} on type={Type}", key.PropertyName, key.Type);
            }
            return result;
        });
    }

    public static DependencyProperty? ResolveDependencyProperty(Type targetType, string propertyName)
    {
        Log.Debug("[XamlTypeResolver] ResolveDependencyProperty called with targetType={TargetType}, propertyName={PropertyName}", targetType, propertyName);
        return DependencyProperties.GetOrAdd((targetType, propertyName), key =>
        {
            var fieldName = key.PropertyName + "Property";
            Log.Debug("[XamlTypeResolver] DependencyProperty cache miss, searching for field={FieldName} on type={Type}", fieldName, key.Type);
            var current = key.Type;
            while (current != null)
            {
                var field = current.GetField(fieldName, BindingFlags.Public | BindingFlags.Static);
                if (field?.FieldType == typeof(DependencyProperty))
                {
                    var result = (DependencyProperty?)field.GetValue(null);
                    Log.Debug("[XamlTypeResolver] DependencyProperty resolved: {PropertyName}={Result} on type={Type}", key.PropertyName, result, current);
                    return result;
                }

                current = current.BaseType;
            }

            Log.Debug("[XamlTypeResolver] DependencyProperty not found for propertyName={PropertyName} on type={Type}", key.PropertyName, key.Type);
            return null;
        });
    }

    public static MethodInfo? ResolveAttachedSetter(Type ownerType, Type targetType, string propertyName, Type valueType)
    {
        Log.Debug("[XamlTypeResolver] ResolveAttachedSetter called with ownerType={OwnerType}, targetType={TargetType}, propertyName={PropertyName}, valueType={ValueType}", ownerType, targetType, propertyName, valueType);
        return AttachedSetters.GetOrAdd((ownerType, targetType, propertyName, valueType), key =>
        {
            var setterName = $"Set{key.PropertyName}";
            Log.Debug("[XamlTypeResolver] AttachedSetter cache miss, looking for setter={SetterName} on owner={OwnerType}", setterName, key.OwnerType);
            var ownerSetter = FindCompatibleAttachedSetter(key.OwnerType, setterName, key.TargetType, key.ValueType);
            if (ownerSetter != null)
            {
                Log.Debug("[XamlTypeResolver] AttachedSetter found on owner type: {OwnerType}, setter={SetterName}", key.OwnerType, setterName);
                return ownerSetter;
            }

            Log.Debug("[XamlTypeResolver] AttachedSetter not found on owner type, searching global candidates for setter={SetterName}", setterName);
            foreach (var method in GetGlobalAttachedSetterCandidates(setterName))
            {
                if (IsCompatibleAttachedSetter(method, setterName, key.TargetType, key.ValueType))
                {
                    Log.Debug("[XamlTypeResolver] AttachedSetter found in global candidates: {MethodName} on type={Type}", method.Name, method.DeclaringType);
                    return method;
                }
            }

            Log.Debug("[XamlTypeResolver] No compatible AttachedSetter found for setter={SetterName}", setterName);
            return null;
        });
    }

    public static MethodInfo? ResolveAttachedSetterForTarget(Type ownerType, Type targetType, string propertyName)
    {
        Log.Debug("[XamlTypeResolver] ResolveAttachedSetterForTarget called with ownerType={OwnerType}, targetType={TargetType}, propertyName={PropertyName}", ownerType, targetType, propertyName);
        return AttachedSettersByTarget.GetOrAdd((ownerType, targetType, propertyName), key =>
        {
            var setterName = $"Set{key.PropertyName}";
            Log.Debug("[XamlTypeResolver] AttachedSetterForTarget cache miss, looking for setter={SetterName} on owner={OwnerType}", setterName, key.OwnerType);
            var ownerSetter = FindCompatibleAttachedSetterForTarget(key.OwnerType, setterName, key.TargetType);
            if (ownerSetter != null)
            {
                Log.Debug("[XamlTypeResolver] AttachedSetterForTarget found on owner type: {OwnerType}, setter={SetterName}", key.OwnerType, setterName);
                return ownerSetter;
            }

            Log.Debug("[XamlTypeResolver] AttachedSetterForTarget not found on owner type, searching global candidates for setter={SetterName}", setterName);
            foreach (var method in GetGlobalAttachedSetterCandidates(setterName))
            {
                if (IsCompatibleAttachedSetterForTarget(method, setterName, key.TargetType))
                {
                    Log.Debug("[XamlTypeResolver] AttachedSetterForTarget found in global candidates: {MethodName} on type={Type}", method.Name, method.DeclaringType);
                    return method;
                }
            }

            Log.Debug("[XamlTypeResolver] No compatible AttachedSetterForTarget found for setter={SetterName}", setterName);
            return null;
        });
    }

    public static EventInfo? GetEvent(Type targetType, string eventName)
    {
        Log.Debug("[XamlTypeResolver] GetEvent called with targetType={TargetType}, eventName={EventName}", targetType, eventName);
        return Events.GetOrAdd(
            (targetType, eventName),
            key =>
            {
                Log.Debug("[XamlTypeResolver] Event cache miss for type={Type}, eventName={EventName}", key.Type, key.EventName);
                var result = key.Type.GetEvent(key.EventName, BindingFlags.Instance | BindingFlags.Public);
                if (result != null)
                {
                    Log.Debug("[XamlTypeResolver] Event found: {EventName} on type={Type}", result.Name, key.Type);
                }
                else
                {
                    Log.Debug("[XamlTypeResolver] Event not found: {EventName} on type={Type}", key.EventName, key.Type);
                }
                return result;
            });
    }

    public static MethodInfo? GetInstanceMethod(Type type, string methodName)
    {
        Log.Debug("[XamlTypeResolver] GetInstanceMethod called with type={Type}, methodName={MethodName}", type, methodName);
        return Methods.GetOrAdd(
            (type, methodName),
            key =>
            {
                Log.Debug("[XamlTypeResolver] InstanceMethod cache miss for type={Type}, methodName={MethodName}", key.Type, key.MethodName);
                var result = key.Type.GetMethod(key.MethodName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (result != null)
                {
                    Log.Debug("[XamlTypeResolver] InstanceMethod found: {MethodName} on type={Type}", result.Name, key.Type);
                }
                else
                {
                    Log.Debug("[XamlTypeResolver] InstanceMethod not found: {MethodName} on type={Type}", key.MethodName, key.Type);
                }
                return result;
            });
    }

    public static FieldInfo? GetInstanceField(Type type, string memberName)
    {
        Log.Debug("[XamlTypeResolver] GetInstanceField called with type={Type}, memberName={MemberName}", type, memberName);
        return Fields.GetOrAdd(
            (type, memberName),
            key =>
            {
                Log.Debug("[XamlTypeResolver] InstanceField cache miss for type={Type}, memberName={MemberName}", key.Type, key.MemberName);
                var result = key.Type.GetField(key.MemberName, BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (result != null)
                {
                    Log.Debug("[XamlTypeResolver] InstanceField found: {FieldName} on type={Type}", result.Name, key.Type);
                }
                else
                {
                    Log.Debug("[XamlTypeResolver] InstanceField not found: {MemberName} on type={Type}", key.MemberName, key.Type);
                }
                return result;
            });
    }

    public static PropertyInfo? GetInstanceProperty(Type type, string memberName)
    {
        Log.Debug("[XamlTypeResolver] GetInstanceProperty called with type={Type}, memberName={MemberName}", type, memberName);
        return Properties.GetOrAdd(
            (type, memberName),
            key =>
            {
                Log.Debug("[XamlTypeResolver] InstanceProperty cache miss for type={Type}, memberName={MemberName}", key.Type, key.MemberName);
                var result = FindPropertyInHierarchy(
                    key.Type,
                    key.MemberName,
                    BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic);
                if (result != null)
                {
                    Log.Debug("[XamlTypeResolver] InstanceProperty found: {PropertyName} on type={Type}", result.Name, key.Type);
                }
                else
                {
                    Log.Debug("[XamlTypeResolver] InstanceProperty not found: {MemberName} on type={Type}", key.MemberName, key.Type);
                }
                return result;
            });
    }

    public static bool TryResolveStaticMember(Type ownerType, string memberName, out object resolved)
    {
        Log.Debug("[XamlTypeResolver] TryResolveStaticMember called with ownerType={OwnerType}, memberName={MemberName}", ownerType, memberName);
        var member = StaticMembers.GetOrAdd((ownerType, memberName), key =>
        {
            Log.Debug("[XamlTypeResolver] StaticMember cache miss for type={Type}, memberName={MemberName}", key.Type, key.MemberName);
            return (MemberInfo?)key.Type.GetField(
                       key.MemberName,
                       BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy)
                   ?? key.Type.GetProperty(
                       key.MemberName,
                       BindingFlags.Public | BindingFlags.Static | BindingFlags.FlattenHierarchy);
        });

        switch (member)
        {
            case FieldInfo field:
                resolved = field.GetValue(null)!;
                Log.Information("[XamlTypeResolver] StaticMember resolved as Field: {MemberName} on type={Type}", memberName, ownerType);
                return true;
            case PropertyInfo property when property.CanRead && property.GetIndexParameters().Length == 0:
                resolved = property.GetValue(null)!;
                Log.Information("[XamlTypeResolver] StaticMember resolved as Property: {MemberName} on type={Type}", memberName, ownerType);
                return true;
            default:
                resolved = null!;
                Log.Debug("[XamlTypeResolver] StaticMember could not be resolved: {MemberName} on type={Type}", memberName, ownerType);
                return false;
        }
    }

    public static Action<object, object>? GetCodeBehindNameAssigner(Type codeBehindType, string name)
    {
        Log.Debug("[XamlTypeResolver] GetCodeBehindNameAssigner called with codeBehindType={CodeBehindType}, name={Name}", codeBehindType, name);
        return NameAssigners.GetOrAdd((codeBehindType, name), static key =>
        {
            Log.Debug("[XamlTypeResolver] NameAssigner cache miss for type={Type}, name={Name}", key.Type, key.Name);
            var field = GetInstanceField(key.Type, key.Name);
            if (field != null)
            {
                Log.Debug("[XamlTypeResolver] NameAssigner found field: {FieldName} on type={Type}", field.Name, key.Type);
                var targetParameter = Expression.Parameter(typeof(object), "target");
                var valueParameter = Expression.Parameter(typeof(object), "value");
                var assign = Expression.Assign(
                    Expression.Field(Expression.Convert(targetParameter, key.Type), field),
                    Expression.Convert(valueParameter, field.FieldType));
                var result = Expression.Lambda<Action<object, object>>(assign, targetParameter, valueParameter).Compile();
                Log.Debug("[XamlTypeResolver] NameAssigner compiled for field: {FieldName}", field.Name);
                return result;
            }

            var property = GetInstanceProperty(key.Type, key.Name);
            if (property is { CanWrite: true } settableProperty)
            {
                Log.Debug("[XamlTypeResolver] NameAssigner found writable property: {PropertyName} on type={Type}", settableProperty.Name, key.Type);
                var targetParameter = Expression.Parameter(typeof(object), "target");
                var valueParameter = Expression.Parameter(typeof(object), "value");
                var assign = Expression.Assign(
                    Expression.Property(Expression.Convert(targetParameter, key.Type), settableProperty),
                    Expression.Convert(valueParameter, settableProperty.PropertyType));
                var result = Expression.Lambda<Action<object, object>>(assign, targetParameter, valueParameter).Compile();
                Log.Debug("[XamlTypeResolver] NameAssigner compiled for property: {PropertyName}", settableProperty.Name);
                return result;
            }

            Log.Debug("[XamlTypeResolver] NameAssigner not found for name={Name} on type={Type}", key.Name, key.Type);
            return null;
        });
    }

    public static ParameterInfo[] GetMethodParameters(MethodInfo method)
    {
        Log.Debug("[XamlTypeResolver] GetMethodParameters called with method={MethodName}", method.Name);
        return MethodParameters.GetOrAdd(method, static candidate =>
        {
            Log.Debug("[XamlTypeResolver] MethodParameters cache miss for method={MethodName}, parameterCount={ParameterCount}", candidate.Name, candidate.GetParameters().Length);
            return candidate.GetParameters();
        });
    }

    private static PropertyInfo? FindPropertyInHierarchy(Type type, string propertyName, BindingFlags bindingFlags)
    {
        Log.Debug("[XamlTypeResolver] FindPropertyInHierarchy called with type={Type}, propertyName={PropertyName}, bindingFlags={BindingFlags}", type, propertyName, bindingFlags);
        var current = type;
        var hierarchyDepth = 0;
        while (current != null)
        {
            Log.Debug("[XamlTypeResolver] Searching properties on type={CurrentType}, depth={Depth}", current.Name, hierarchyDepth);
            var properties = current.GetProperties(bindingFlags | BindingFlags.DeclaredOnly);
            for (var i = 0; i < properties.Length; i++)
            {
                var candidate = properties[i];
                if (string.Equals(candidate.Name, propertyName, StringComparison.Ordinal))
                {
                    Log.Debug("[XamlTypeResolver] Property found: {PropertyName} on type={Type}", propertyName, current);
                    return candidate;
                }
            }

            current = current.BaseType;
            hierarchyDepth++;
        }

        Log.Debug("[XamlTypeResolver] Property not found in hierarchy: propertyName={PropertyName}, startingType={Type}", propertyName, type);
        return null;
    }

    private static MethodInfo? FindCompatibleAttachedSetter(Type ownerType, string setterName, Type targetType, Type valueType)
    {
        Log.Debug("[XamlTypeResolver] FindCompatibleAttachedSetter called with ownerType={OwnerType}, setterName={SetterName}, targetType={TargetType}, valueType={ValueType}", ownerType, setterName, targetType, valueType);
        if (!GetStaticMethodsByName(ownerType).TryGetValue(setterName, out var methods))
        {
            Log.Debug("[XamlTypeResolver] FindCompatibleAttachedSetter early return: no static methods found with name={SetterName} on type={OwnerType}", setterName, ownerType);
            return null;
        }

        Log.Debug("[XamlTypeResolver] Found {Count} static methods with name={SetterName} on type={OwnerType}", methods.Length, setterName, ownerType);
        foreach (var method in methods)
        {
            if (IsCompatibleAttachedSetter(method, setterName, targetType, valueType))
            {
                Log.Debug("[XamlTypeResolver] Compatible attached setter found: {MethodName} on type={Type}", method.Name, ownerType);
                return method;
            }
        }

        Log.Debug("[XamlTypeResolver] No compatible attached setter found for setterName={SetterName}", setterName);
        return null;
    }

    private static MethodInfo? FindCompatibleAttachedSetterForTarget(Type ownerType, string setterName, Type targetType)
    {
        Log.Debug("[XamlTypeResolver] FindCompatibleAttachedSetterForTarget called with ownerType={OwnerType}, setterName={SetterName}, targetType={TargetType}", ownerType, setterName, targetType);
        if (!GetStaticMethodsByName(ownerType).TryGetValue(setterName, out var methods))
        {
            Log.Debug("[XamlTypeResolver] FindCompatibleAttachedSetterForTarget early return: no static methods found with name={SetterName} on type={OwnerType}", setterName, ownerType);
            return null;
        }

        Log.Debug("[XamlTypeResolver] Found {Count} static methods with name={SetterName} on type={OwnerType}", methods.Length, setterName, ownerType);
        foreach (var method in methods)
        {
            if (IsCompatibleAttachedSetterForTarget(method, setterName, targetType))
            {
                Log.Debug("[XamlTypeResolver] Compatible attached setter for target found: {MethodName} on type={Type}", method.Name, ownerType);
                return method;
            }
        }

        Log.Debug("[XamlTypeResolver] No compatible attached setter for target found for setterName={SetterName}", setterName);
        return null;
    }

    private static IReadOnlyDictionary<string, MethodInfo[]> GetStaticMethodsByName(Type type)
    {
        Log.Debug("[XamlTypeResolver] GetStaticMethodsByName called with type={Type}", type);
        return StaticMethodsByName.GetOrAdd(type, static ownerType =>
        {
            Log.Debug("[XamlTypeResolver] StaticMethodsByName cache miss for type={Type}, enumerating static methods", ownerType);
            var buckets = new Dictionary<string, List<MethodInfo>>(StringComparer.Ordinal);
            foreach (var method in ownerType.GetMethods(BindingFlags.Public | BindingFlags.Static))
            {
                if (!buckets.TryGetValue(method.Name, out var methods))
                {
                    methods = new List<MethodInfo>();
                    buckets[method.Name] = methods;
                }

                methods.Add(method);
            }

            var result = new Dictionary<string, MethodInfo[]>(buckets.Count, StringComparer.Ordinal);
            foreach (var pair in buckets)
            {
                result[pair.Key] = pair.Value.ToArray();
            }

            Log.Debug("[XamlTypeResolver] StaticMethodsByName cached for type={Type}, methodNameCount={Count}", ownerType, result.Count);
            return result;
        });
    }

    private static MethodInfo[] GetGlobalAttachedSetterCandidates(string setterName)
    {
        Log.Debug("[XamlTypeResolver] GetGlobalAttachedSetterCandidates called with setterName={SetterName}", setterName);
        return GlobalAttachedSetterCandidates.GetOrAdd(setterName, static name =>
        {
            Log.Debug("[XamlTypeResolver] GlobalAttachedSetterCandidates cache miss for setterName={SetterName}", name);
            var methods = new List<MethodInfo>();
            var seenTypes = new HashSet<Type>();
            var candidateCount = 0;
            foreach (var candidateType in XamlLoader.TypeByName.Values)
            {
                if (!seenTypes.Add(candidateType))
                {
                    continue;
                }

                if (!GetStaticMethodsByName(candidateType).TryGetValue(name, out var candidateMethods))
                {
                    continue;
                }

                methods.AddRange(candidateMethods);
                candidateCount++;
            }

            Log.Debug("[XamlTypeResolver] GlobalAttachedSetterCandidates found {MethodCount} methods across {TypeCount} types for setterName={SetterName}", methods.Count, candidateCount, name);
            return methods.ToArray();
        });
    }

    private static bool IsCompatibleAttachedSetterForTarget(MethodInfo method, string setterName, Type targetType)
    {
        if (method.Name != setterName)
        {
            Log.Debug("[XamlTypeResolver] IsCompatibleAttachedSetterForTarget early return: name mismatch method.Name={MethodName}, setterName={SetterName}", method.Name, setterName);
            return false;
        }

        var parameters = GetMethodParameters(method);
        var isCompatible = parameters.Length == 2 &&
               parameters[0].ParameterType.IsAssignableFrom(targetType);
        Log.Debug("[XamlTypeResolver] IsCompatibleAttachedSetterForTarget check: method={MethodName}, paramCount={ParamCount}, targetAssignable={IsAssignable}, result={Result}",
            method.Name, parameters.Length, parameters[0].ParameterType.IsAssignableFrom(targetType), isCompatible);
        return isCompatible;
    }

    private static bool IsCompatibleAttachedSetter(MethodInfo method, string setterName, Type targetType, Type valueType)
    {
        if (method.Name != setterName)
        {
            Log.Debug("[XamlTypeResolver] IsCompatibleAttachedSetter early return: name mismatch method.Name={MethodName}, setterName={SetterName}", method.Name, setterName);
            return false;
        }

        var parameters = GetMethodParameters(method);
        if (parameters.Length != 2)
        {
            Log.Debug("[XamlTypeResolver] IsCompatibleAttachedSetter early return: parameter count mismatch expected=2, actual={ParamCount}", parameters.Length);
            return false;
        }

        var isTargetCompatible = parameters[0].ParameterType.IsAssignableFrom(targetType);
        var isValueCompatible = parameters[1].ParameterType.IsAssignableFrom(valueType);
        var isCompatible = isTargetCompatible && isValueCompatible;
        Log.Debug("[XamlTypeResolver] IsCompatibleAttachedSetter check: method={MethodName}, targetType={TargetType}, valueType={ValueType}, targetCompatible={TargetCompatible}, valueCompatible={ValueCompatible}, result={Result}",
            method.Name, targetType, valueType, isTargetCompatible, isValueCompatible, isCompatible);
        return isCompatible;
    }
}
