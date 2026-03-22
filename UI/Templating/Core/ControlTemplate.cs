using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class ControlTemplate
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ControlTemplate>();

    private readonly List<TemplateBinding> _bindings = new();
    private readonly List<TriggerBase> _triggers = new();

    public ControlTemplate(System.Func<Control, UIElement> factory)
    {
        Log.Debug("[ControlTemplate] Constructor entered with factory={HasFactory}", factory != null);
        Factory = factory;
        Log.Debug("[ControlTemplate] Constructor completed, Factory assigned");
    }

    public Type? TargetType { get; set; }

    public System.Func<Control, UIElement> Factory { get; }

    public IReadOnlyList<TemplateBinding> Bindings => _bindings;

    public IList<TriggerBase> Triggers => _triggers;

    public UIElement Build(Control owner)
    {
        Log.Debug("[ControlTemplate] Build called with owner={OwnerType}", owner?.GetType().Name ?? "null");
        var result = Factory(owner);
        Log.Information("[ControlTemplate] Build completed, returning UIElement");
        return result;
    }

    public ControlTemplate BindTemplate(
        string targetName,
        DependencyProperty targetProperty,
        DependencyProperty sourceProperty)
    {
        Log.Debug("[ControlTemplate] BindTemplate overload1 called with targetName={TargetName}, targetProperty={TargetProperty}, sourceProperty={SourceProperty}",
            targetName, targetProperty?.Name ?? "null", sourceProperty?.Name ?? "null");
        _bindings.Add(new TemplateBinding(targetName, targetProperty, sourceProperty, null, null));
        Log.Information("[ControlTemplate] BindTemplate overload1 completed, binding added. Bindings count={BindingsCount}", _bindings.Count);
        return this;
    }

    public ControlTemplate BindTemplate(
        string targetName,
        DependencyProperty targetProperty,
        DependencyProperty sourceProperty,
        object? fallbackValue,
        object? targetNullValue = null)
    {
        Log.Debug("[ControlTemplate] BindTemplate overload2 called with targetName={TargetName}, targetProperty={TargetProperty}, sourceProperty={SourceProperty}, fallbackValue={FallbackValue}, targetNullValue={TargetNullValue}",
            targetName, targetProperty?.Name ?? "null", sourceProperty?.Name ?? "null", fallbackValue, targetNullValue);
        _bindings.Add(new TemplateBinding(targetName, targetProperty, sourceProperty, fallbackValue, targetNullValue));
        Log.Information("[ControlTemplate] BindTemplate overload2 completed, binding added. Bindings count={BindingsCount}", _bindings.Count);
        return this;
    }
}
