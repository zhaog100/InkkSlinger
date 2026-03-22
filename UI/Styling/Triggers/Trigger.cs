using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class Trigger : TriggerBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Trigger>();

    public Trigger(DependencyProperty property, object? value)
    {
        Log.Debug("[Trigger] Constructor entered with property={Property}, value={Value}", property, value);
        Property = property;
        Value = value;
        Log.Debug("[Trigger] Constructor exiting");
    }

    public DependencyProperty Property { get; }

    public object? Value { get; }

    public override bool IsMatch(DependencyObject target)
    {
        Log.Debug("[Trigger] IsMatch entered with target={Target}", target);
        var targetValue = target.GetValue(Property);
        var isMatch = Equals(targetValue, Value);
        Log.Debug("[Trigger] IsMatch result={IsMatch}, targetValue={TargetValue}, Value={Value}", isMatch, targetValue, Value);
        return isMatch;
    }

    public override void CollectConditionProperties(ISet<DependencyProperty> conditionProperties)
    {
        Log.Debug("[Trigger] CollectConditionProperties entered with conditionProperties count={ConditionPropertiesCount}", conditionProperties.Count);
        conditionProperties.Add(Property);
        Log.Debug("[Trigger] CollectConditionProperties exiting, Property added={Property}", Property);
    }
}
