using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TriggerAction>();

    public abstract void Invoke(DependencyObject target);

    internal virtual void Invoke(TriggerActionContext context)
    {
        Log.Debug("[TriggerAction] Invoke entered with context.TriggerAction={TriggerActionType}, context.Target={Target}", GetType().Name, context.Target);
        try
        {
            Invoke(context.Target);
            Log.Debug("[TriggerAction] Invoke completed for target={Target}", context.Target);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[TriggerAction] Exception during Invoke for target={Target}", context.Target);
            throw;
        }
    }
}
