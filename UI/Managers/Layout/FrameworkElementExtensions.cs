using InkkSlinger.Logging;

namespace InkkSlinger;

public static class FrameworkElementExtensions
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(FrameworkElementExtensions));

    public static FrameworkElement? FindName(this FrameworkElement element, string name)
    {
        Log.Debug("[FrameworkElementExtensions] FindName called on element={ElementName} for name={Name}", element.Name, name);

        if (NameScopeService.FindName(element, name) is FrameworkElement inScope)
        {
            Log.Debug("[FrameworkElementExtensions] FindName found element in name scope={InScopeName}", inScope.Name);
            return inScope;
        }

        Log.Debug("[FrameworkElementExtensions] FindName element={ElementName} not found in name scope, checking direct name match", element.Name);

        if (string.Equals(element.Name, name, System.StringComparison.Ordinal))
        {
            Log.Debug("[FrameworkElementExtensions] FindName direct name match for element={ElementName} name={Name}", element.Name, name);
            return element;
        }

        Log.Debug("[FrameworkElementExtensions] FindName iterating logical children of element={ElementName}", element.Name);

        foreach (var child in element.GetLogicalChildren())
        {
            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[FrameworkElementExtensions] FindName skipping non-FrameworkElement child type={ChildType}", child.GetType().Name);
                continue;
            }

            Log.Debug("[FrameworkElementExtensions] FindName searching child={ChildName} of type={ChildType}", frameworkChild.Name, frameworkChild.GetType().Name);

            var found = frameworkChild.FindName(name);
            if (found != null)
            {
                Log.Debug("[FrameworkElementExtensions] FindName found={FoundName} in child={ChildName}", found.Name, frameworkChild.Name);
                return found;
            }
        }

        Log.Debug("[FrameworkElementExtensions] FindName returning null for name={Name} on element={ElementName}", name, element.Name);
        return null;
    }
}
