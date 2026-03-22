using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class SetValueAction : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SetValueAction>();

    public SetValueAction(DependencyProperty property, object? value)
    {
        Log.Debug("[SetValueAction] Constructor invoked with property={PropertyName}, value={Value}", property?.Name, value);
        Property = property ?? throw new ArgumentNullException(nameof(property));
        Value = value;
        Log.Debug("[SetValueAction] Constructor completed, Property={PropertyName}, Value={Value}", Property.Name, Value);
    }

    public DependencyProperty Property { get; }

    public object? Value { get; }

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[SetValueAction] Invoke called with target={TargetType}", target?.GetType().Name ?? "null");

        if (target == null)
        {
            Log.Warning("[SetValueAction] Invoke early return: target is null");
            return;
        }

        if (!ResourceReferenceResolver.TryResolve(target, Property, Value, out var resolvedValue))
        {
            Log.Debug("[SetValueAction] Invoke early return: TryResolve returned false for property={PropertyName}, value={Value}", Property.Name, Value);
            return;
        }

        Log.Debug("[SetValueAction] Resolved value resolvedValue={ResolvedValue} for property={PropertyName}, setting on target", resolvedValue, Property.Name);
        target.SetValue(Property, resolvedValue);
        Log.Information("[SetValueAction] Successfully set property={PropertyName} on target={TargetType}", Property.Name, target.GetType().Name);
    }
}