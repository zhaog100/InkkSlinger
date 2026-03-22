using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class MouseRoutedEventArgs : RoutedEventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MouseRoutedEventArgs>();

    public MouseRoutedEventArgs(RoutedEvent routedEvent, Vector2 position, MouseButton button, ModifierKeys modifiers = ModifierKeys.None)
        : base(routedEvent)
    {
        Log.Debug("[MouseRoutedEventArgs] Constructor entry: routedEvent={RoutedEvent}, position={Position}, button={Button}, modifiers={Modifiers}",
            routedEvent, position, button, modifiers);

        Position = position;
        Log.Debug("[MouseRoutedEventArgs] Position assigned: {Position}", position);

        Button = button;
        Log.Debug("[MouseRoutedEventArgs] Button assigned: {Button}", button);

        Modifiers = modifiers;
        Log.Debug("[MouseRoutedEventArgs] Modifiers assigned: {Modifiers}", modifiers);
    }

    public Vector2 Position { get; }

    public MouseButton Button { get; }

    public ModifierKeys Modifiers { get; }
}
