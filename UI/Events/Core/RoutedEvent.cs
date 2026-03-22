using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class RoutedEvent
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RoutedEvent>();

    public RoutedEvent(string name, RoutingStrategy routingStrategy)
    {
        Log.Debug("[RoutedEvent] Constructor entry with name={Name}, routingStrategy={RoutingStrategy}", name, routingStrategy);

        Name = name;
        RoutingStrategy = routingStrategy;

        Log.Information("[RoutedEvent] RoutedEvent created with name={Name}, routingStrategy={RoutingStrategy}", name, routingStrategy);
    }

    public string Name { get; }

    public RoutingStrategy RoutingStrategy { get; }
}
