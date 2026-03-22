using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class DataTemplate
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataTemplate>();

    public DataTemplate()
        : this((dataItem, _) => dataItem is UIElement element ? element : null)
    {
        Log.Debug("[DataTemplate] Default constructor: using implicit UIElement factory");
    }

    public DataTemplate(Func<object?, UIElement?> factory)
        : this((dataItem, _) => factory(dataItem))
    {
        Log.Debug("[DataTemplate] Factory(Func<object?,UIElement?>) constructor wrapping UIElement-only factory");
    }

    public DataTemplate(Func<object?, FrameworkElement?, UIElement?> factory)
    {
        Log.Debug("[DataTemplate] Factory(Func<object?,FrameworkElement?,UIElement?>) constructor: factory={Factory}", factory);
        Factory = factory;
    }

    public Func<object?, FrameworkElement?, UIElement?> Factory { get; }

    public Type? DataType { get; set; }

    public UIElement? Build(object? dataItem, FrameworkElement? resourceScope = null)
    {
        Log.Debug("[DataTemplate] Build entered: dataItem={DataItem}, resourceScope={ResourceScope}", dataItem, resourceScope);
        var built = Factory(dataItem, resourceScope);
        if (built is FrameworkElement element)
        {
            Log.Debug("[DataTemplate] Build: built element is FrameworkElement, assigning DataContext={DataContext}", dataItem);
            element.DataContext = dataItem;
        }
        else
        {
            Log.Debug("[DataTemplate] Build: built element is not a FrameworkElement, skipping DataContext assignment");
        }

        Log.Information("[DataTemplate] Build completed: built={Built}", built);
        return built;
    }
}
