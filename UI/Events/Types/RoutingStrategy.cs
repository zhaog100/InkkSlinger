using InkkSlinger.Logging;

namespace InkkSlinger;

public enum RoutingStrategy
{
    Direct,
    Bubble,
    Tunnel
}

internal static partial class RoutingStrategyLogging
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RoutingStrategy>();

    static RoutingStrategyLogging()
    {
        Log.Debug("[RoutingStrategy] RoutingStrategy enum type initialized with values: Direct, Bubble, Tunnel");
    }
}