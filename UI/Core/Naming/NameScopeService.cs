using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class NameScopeService
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(NameScopeService));

    public static object? FindName(FrameworkElement? start, string name)
    {
        Log.Debug("[NameScopeService] FindName entry: start={Start}, name={Name}", start, name);

        if (start == null || string.IsNullOrWhiteSpace(name))
        {
            Log.Debug("[NameScopeService] FindName early return: start or name is null/empty. start={Start}, name={Name}", start, name);
            return null;
        }

        for (FrameworkElement? current = start; current != null; current = current.VisualParent as FrameworkElement ?? current.LogicalParent as FrameworkElement)
        {
            Log.Debug("[NameScopeService] FindName traversing: current={Current}", current);

            var found = current.GetLocalNameScope()?.FindName(name);
            if (found != null)
            {
                Log.Debug("[NameScopeService] FindName found: name={Name}, found={Found}", name, found);
                return found;
            }
        }

        Log.Debug("[NameScopeService] FindName completed without match: name={Name}", name);
        return null;
    }
}
