using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class MultiTrigger : TriggerBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MultiTrigger>();

    private readonly List<Condition> _conditions = new();

    public IList<Condition> Conditions => _conditions;

    public override bool IsMatch(DependencyObject target)
    {
        Log.Debug("[MultiTrigger] IsMatch entered with target={Target}", target);

        ValidateConditions();
        Log.Debug("[MultiTrigger] IsMatch conditions validated, conditionCount={ConditionCount}", _conditions.Count);

        for (var i = 0; i < _conditions.Count; i++)
        {
            var condition = _conditions[i];
            var currentValue = target.GetValue(condition.Property!);
            Log.Debug("[MultiTrigger] IsMatch checking condition index={Index}, property={Property}, expectedValue={ExpectedValue}",
                i, condition.Property, condition.Value);

            if (!Equals(currentValue, condition.Value))
            {
                Log.Debug("[MultiTrigger] IsMatch returning false at index={Index}, currentValue={CurrentValue}", i, currentValue);
                return false;
            }
        }

        Log.Debug("[MultiTrigger] IsMatch returning true, all {ConditionCount} conditions matched", _conditions.Count);
        return true;
    }

    public override void CollectConditionProperties(ISet<DependencyProperty> conditionProperties)
    {
        Log.Debug("[MultiTrigger] CollectConditionProperties entered, target set count={ExistingCount}", conditionProperties.Count);

        ValidateConditions();
        Log.Debug("[MultiTrigger] CollectConditionProperties conditions validated, conditionCount={ConditionCount}", _conditions.Count);

        for (var i = 0; i < _conditions.Count; i++)
        {
            var property = _conditions[i].Property!;
            conditionProperties.Add(property);
            Log.Debug("[MultiTrigger] CollectConditionProperties added property index={Index}, property={Property}", i, property);
        }

        Log.Debug("[MultiTrigger] CollectConditionProperties completed, total properties collected={TotalCount}", conditionProperties.Count);
    }

    private void ValidateConditions()
    {
        Log.Debug("[MultiTrigger] ValidateConditions entered, conditionCount={ConditionCount}", _conditions.Count);

        if (_conditions.Count == 0)
        {
            Log.Warning("[MultiTrigger] ValidateConditions throwing InvalidOperationException: MultiTrigger requires at least one Condition.");
            throw new InvalidOperationException("MultiTrigger requires at least one Condition.");
        }

        for (var i = 0; i < _conditions.Count; i++)
        {
            Log.Debug("[MultiTrigger] ValidateConditions validating condition index={Index}", i);
            _conditions[i].ValidateForMultiTrigger(i);
        }

        Log.Debug("[MultiTrigger] ValidateConditions completed successfully");
    }
}
