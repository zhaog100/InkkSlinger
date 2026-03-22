using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class TriggerBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TriggerBase>();

    private readonly List<Setter> _setters = new();
    private readonly List<TriggerAction> _enterActions = new();
    private readonly List<TriggerAction> _exitActions = new();

    public IList<Setter> Setters => _setters;

    public IList<TriggerAction> EnterActions => _enterActions;

    public IList<TriggerAction> ExitActions => _exitActions;

    public abstract bool IsMatch(DependencyObject target);

    public virtual void Attach(DependencyObject target, System.Action invalidate)
    {
        Log.Debug("[TriggerBase] Attach entered with target={Target}, invalidate={Invalidate}", target, invalidate);
        Log.Debug("[TriggerBase] Attach exiting, setters count={SettersCount}, enterActions count={EnterActionsCount}, exitActions count={ExitActionsCount}",
            _setters.Count, _enterActions.Count, _exitActions.Count);
    }

    public virtual void Detach(DependencyObject target)
    {
        Log.Debug("[TriggerBase] Detach entered with target={Target}", target);
        Log.Debug("[TriggerBase] Detach exiting");
    }

    public virtual void CollectConditionProperties(ISet<DependencyProperty> conditionProperties)
    {
        Log.Debug("[TriggerBase] CollectConditionProperties entered with conditionProperties count={ConditionPropertiesCount}", conditionProperties.Count);
        Log.Debug("[TriggerBase] CollectConditionProperties exiting");
    }
}
