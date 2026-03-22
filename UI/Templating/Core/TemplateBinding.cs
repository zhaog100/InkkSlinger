using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class TemplateBinding
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TemplateBinding>();

    public TemplateBinding(string targetName, DependencyProperty targetProperty, DependencyProperty sourceProperty)
        : this(targetName, targetProperty, sourceProperty, null, null)
    {
        Log.Debug("[TemplateBinding] Chained constructor called with targetName={TargetName}, targetProperty={TargetProperty}, sourceProperty={SourceProperty}", targetName, targetProperty, sourceProperty);
    }

    public TemplateBinding(
        string targetName,
        DependencyProperty targetProperty,
        DependencyProperty sourceProperty,
        object? fallbackValue,
        object? targetNullValue)
    {
        Log.Debug("[TemplateBinding] Constructor entry with targetName={TargetName}, targetProperty={TargetProperty}, sourceProperty={SourceProperty}, fallbackValue={FallbackValue}, targetNullValue={TargetNullValue}",
            targetName, targetProperty, sourceProperty, fallbackValue, targetNullValue);

        TargetName = targetName;
        TargetProperty = targetProperty;
        SourceProperty = sourceProperty;
        FallbackValue = fallbackValue;
        TargetNullValue = targetNullValue;

        Log.Information("[TemplateBinding] TemplateBinding created: TargetName={TargetName}, TargetProperty={TargetProperty}, SourceProperty={SourceProperty}",
            TargetName, TargetProperty, SourceProperty);
    }

    public string TargetName { get; }

    public DependencyProperty TargetProperty { get; }

    public DependencyProperty SourceProperty { get; }

    public object? FallbackValue { get; }

    public object? TargetNullValue { get; }
}