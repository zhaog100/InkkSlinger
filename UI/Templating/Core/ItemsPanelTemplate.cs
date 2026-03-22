using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class ItemsPanelTemplate
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ItemsPanelTemplate>();

    public ItemsPanelTemplate(Func<Panel> factory)
        : this(_ => factory())
    {
        Log.Debug("[ItemsPanelTemplate] Factory constructor (no-arg overload) entered");
        Log.Information("[ItemsPanelTemplate] ItemsPanelTemplate created with simple factory");
    }

    public ItemsPanelTemplate(Func<ItemsControl, Panel> factory)
    {
        Log.Debug("[ItemsPanelTemplate] Factory constructor with ItemsControl overload entered");
        if (factory == null)
        {
            Log.Error("[ItemsPanelTemplate] Factory is null, throwing ArgumentNullException");
            throw new ArgumentNullException(nameof(factory));
        }
        Factory = factory;
        Log.Information("[ItemsPanelTemplate] ItemsPanelTemplate created with ItemsControl factory");
    }

    public Func<ItemsControl, Panel> Factory { get; }

    public Panel Build(ItemsControl owner)
    {
        Log.Debug("[ItemsPanelTemplate] Build called with owner={Owner}", owner);
        if (owner == null)
        {
            Log.Warning("[ItemsPanelTemplate] Owner is null, throwing ArgumentNullException");
            throw new ArgumentNullException(nameof(owner));
        }
        var result = Factory(owner);
        Log.Information("[ItemsPanelTemplate] Build completed, returning panel={PanelType}", result?.GetType().Name ?? "null");
        return result;
    }
}
