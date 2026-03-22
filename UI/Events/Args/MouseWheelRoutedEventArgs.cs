using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class MouseWheelRoutedEventArgs : RoutedEventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MouseWheelRoutedEventArgs>();

    public MouseWheelRoutedEventArgs(RoutedEvent routedEvent, Vector2 position, int delta)
        : base(routedEvent)
    {
        Log.Debug("[MouseWheelRoutedEventArgs] Constructor entry with routedEvent={RoutedEventName}, position={Position}, delta={Delta}",
            routedEvent?.Name, position, delta);
        Position = position;
        Delta = delta;
        Log.Debug("[MouseWheelRoutedEventArgs] Constructor exit with Position={Position}, Delta={Delta}", Position, Delta);
    }

    public Vector2 Position { get; }

    public int Delta { get; }
}
