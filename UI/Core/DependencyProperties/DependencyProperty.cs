using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class DependencyProperty
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DependencyProperty>();
    private static readonly List<DependencyProperty> RegisteredProperties = new();
    private readonly Dictionary<Type, FrameworkPropertyMetadata> _metadataByType;

    private DependencyProperty(
        string name,
        Type propertyType,
        Type ownerType,
        FrameworkPropertyMetadata metadata,
        ValidateValueCallback? validateValueCallback,
        bool isAttached)
    {
        Log.Debug("[DependencyProperty] Constructor entry: name={Name}, propertyType={PropertyType}, ownerType={OwnerType}, isAttached={IsAttached}",
            name, propertyType.Name, ownerType.Name, isAttached);

        Name = name;
        PropertyType = propertyType;
        OwnerType = ownerType;
        ValidateValueCallback = validateValueCallback;
        IsAttached = isAttached;

        _metadataByType = new Dictionary<Type, FrameworkPropertyMetadata>
        {
            [ownerType] = metadata
        };

        Log.Debug("[DependencyProperty] Constructor exit: created DependencyProperty {OwnerType}.{Name}", ownerType.Name, name);
    }

    public string Name { get; }

    public Type PropertyType { get; }

    public Type OwnerType { get; }

    public ValidateValueCallback? ValidateValueCallback { get; }

    public bool IsAttached { get; }

    public static DependencyProperty Register(
        string name,
        Type propertyType,
        Type ownerType,
        FrameworkPropertyMetadata? metadata = null,
        ValidateValueCallback? validateValueCallback = null)
    {
        Log.Debug("[DependencyProperty] Register entry: name={Name}, propertyType={PropertyType}, ownerType={OwnerType}",
            name, propertyType.Name, ownerType.Name);

        var result = RegisterCore(name, propertyType, ownerType, metadata, validateValueCallback, isAttached: false);

        Log.Information("[DependencyProperty] Register exit: registered {OwnerType}.{{Name}} as {{IsAttached={IsAttached}}} property",
            ownerType.Name, name, result.IsAttached);

        return result;
    }

    public static DependencyProperty RegisterAttached(
        string name,
        Type propertyType,
        Type ownerType,
        FrameworkPropertyMetadata? metadata = null,
        ValidateValueCallback? validateValueCallback = null)
    {
        Log.Debug("[DependencyProperty] RegisterAttached entry: name={Name}, propertyType={PropertyType}, ownerType={OwnerType}",
            name, propertyType.Name, ownerType.Name);

        var result = RegisterCore(name, propertyType, ownerType, metadata, validateValueCallback, isAttached: true);

        Log.Information("[DependencyProperty] RegisterAttached exit: registered {OwnerType}.{{Name}} as attached property",
            ownerType.Name, name);

        return result;
    }

    public static IEnumerable<DependencyProperty> GetRegisteredProperties()
    {
        Log.Debug("[DependencyProperty] GetRegisteredProperties entry");

        var count = RegisteredProperties.Count;
        Log.Information("[DependencyProperty] GetRegisteredProperties exit: returning {Count} registered properties", count);

        return RegisteredProperties;
    }

    public bool IsApplicableTo(Type type)
    {
        Log.Debug("[DependencyProperty] IsApplicableTo entry: type={Type}", type.Name);

        var result = IsAttached || OwnerType.IsAssignableFrom(type);

        Log.Debug("[DependencyProperty] IsApplicableTo exit: type={Type} is {Result} ({{IsAttached}}={IsAttached}, {{IsAssignableFrom}}={IsAssignableFrom})",
            type.Name, result ? "applicable" : "not applicable", IsAttached, !IsAttached && OwnerType.IsAssignableFrom(type));

        return result;
    }

    public bool IsApplicableTo(DependencyObject dependencyObject)
    {
        if (dependencyObject == null)
        {
            Log.Warning("[DependencyProperty] IsApplicableTo(DependencyObject) received null dependencyObject");
            throw new ArgumentNullException(nameof(dependencyObject));
        }

        Log.Debug("[DependencyProperty] IsApplicableTo(DependencyObject) entry: dependencyObject type={Type}", dependencyObject.GetType().Name);

        var result = IsApplicableTo(dependencyObject.GetType());

        Log.Debug("[DependencyProperty] IsApplicableTo(DependencyObject) exit: returning {Result}", result);

        return result;
    }

    public FrameworkPropertyMetadata GetMetadata(Type forType)
    {
        Log.Debug("[DependencyProperty] GetMetadata entry: forType={ForType}", forType.Name);

        if (!IsApplicableTo(forType))
        {
            Log.Warning("[DependencyProperty] GetMetadata: type {ForType} is not compatible with {OwnerType}",
                forType.Name, OwnerType.Name);
            throw new InvalidOperationException($"Type {forType.Name} is not compatible with {OwnerType.Name}.");
        }

        for (var current = forType; current != null; current = current.BaseType)
        {
            Log.Debug("[DependencyProperty] GetMetadata searching: current={Current}", current.Name);

            if (_metadataByType.TryGetValue(current, out var metadata))
            {
                Log.Debug("[DependencyProperty] GetMetadata found metadata for type={Type}", current.Name);
                return metadata;
            }
        }

        var defaultMetadata = _metadataByType[OwnerType];
        Log.Debug("[DependencyProperty] GetMetadata exit: returning default metadata for ownerType={OwnerType}", OwnerType.Name);

        return defaultMetadata;
    }

    public FrameworkPropertyMetadata GetMetadata(DependencyObject dependencyObject)
    {
        if (dependencyObject == null)
        {
            Log.Warning("[DependencyProperty] GetMetadata(DependencyObject) received null dependencyObject");
            throw new ArgumentNullException(nameof(dependencyObject));
        }

        Log.Debug("[DependencyProperty] GetMetadata(DependencyObject) entry: dependencyObject type={Type}", dependencyObject.GetType().Name);

        var result = GetMetadata(dependencyObject.GetType());

        Log.Debug("[DependencyProperty] GetMetadata(DependencyObject) exit: returning metadata for {OwnerType}.{{Name}}",
            OwnerType.Name, Name);

        return result;
    }

    public void OverrideMetadata(Type forType, FrameworkPropertyMetadata metadata)
    {
        Log.Debug("[DependencyProperty] OverrideMetadata entry: forType={ForType}", forType.Name);

        if (!IsApplicableTo(forType))
        {
            Log.Warning("[DependencyProperty] OverrideMetadata: type {ForType} is not compatible with {OwnerType}",
                forType.Name, OwnerType.Name);
            throw new InvalidOperationException($"Type {forType.Name} is not compatible with {OwnerType.Name}.");
        }

        var previousMetadata = _metadataByType.TryGetValue(forType, out var existing) ? existing : null;
        _metadataByType[forType] = metadata;

        Log.Information("[DependencyProperty] OverrideMetadata: overridden metadata for type={ForType} on {OwnerType}.{{Name}} (previous={{HadPrevious}}={HadPrevious})",
            forType.Name, OwnerType.Name, Name, previousMetadata != null);

        Log.Debug("[DependencyProperty] OverrideMetadata exit");
    }

    public override string ToString()
    {
        var result = $"{OwnerType.Name}.{Name}";

        Log.Debug("[DependencyProperty] ToString exit: returning {Result} for {{Name}}={Name}", result, Name);

        return result;
    }

    private static DependencyProperty RegisterCore(
        string name,
        Type propertyType,
        Type ownerType,
        FrameworkPropertyMetadata? metadata,
        ValidateValueCallback? validateValueCallback,
        bool isAttached)
    {
        Log.Debug("[DependencyProperty] RegisterCore entry: name={Name}, propertyType={PropertyType}, ownerType={OwnerType}, isAttached={IsAttached}",
            name, propertyType.Name, ownerType.Name, isAttached);

        if (string.IsNullOrWhiteSpace(name))
        {
            Log.Warning("[DependencyProperty] RegisterCore: property name is null or whitespace");
            throw new ArgumentException("Property name cannot be null or empty.", nameof(name));
        }

        metadata ??= new FrameworkPropertyMetadata();

        Log.Debug("[DependencyProperty] RegisterCore: creating new DependencyProperty instance");

        var dependencyProperty = new DependencyProperty(
            name,
            propertyType,
            ownerType,
            metadata,
            validateValueCallback,
            isAttached);

        var countBefore = RegisteredProperties.Count;
        RegisteredProperties.Add(dependencyProperty);
        var countAfter = RegisteredProperties.Count;

        Log.Information("[DependencyProperty] RegisterCore: added {OwnerType}.{Name} to RegisteredProperties (count: {CountBefore} -> {CountAfter})",
            ownerType.Name, name, countBefore, countAfter);

        Log.Debug("[DependencyProperty] RegisterCore exit: returning DependencyProperty for {OwnerType}.{Name}",
            ownerType.Name, name);

        return dependencyProperty;
    }
}
