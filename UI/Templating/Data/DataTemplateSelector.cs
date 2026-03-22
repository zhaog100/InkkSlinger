using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class DataTemplateSelector
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataTemplateSelector>();

    public virtual DataTemplate? SelectTemplate(object? item, DependencyObject container)
    {
        Log.Debug("[DataTemplateSelector] SelectTemplate entered with item={Item}, container={Container}", item, container);

        DataTemplate? result = null;

        Log.Debug("[DataTemplateSelector] SelectTemplate exiting with result={Result}", result);
        return result;
    }
}