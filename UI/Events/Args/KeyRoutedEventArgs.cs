using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class KeyRoutedEventArgs : RoutedEventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<KeyRoutedEventArgs>();

    public KeyRoutedEventArgs(RoutedEvent routedEvent, Keys key, ModifierKeys modifiers)
        : base(routedEvent)
    {
        Log.Debug("[KeyRoutedEventArgs] Constructor entry: routedEvent={RoutedEventName}, key={Key}, modifiers={Modifiers}", routedEvent?.Name, key, modifiers);
        Key = key;
        Modifiers = modifiers;
        Log.Debug("[KeyRoutedEventArgs] Constructor exit: key={Key}, modifiers={Modifiers}", Key, Modifiers);
    }

    public Keys Key { get; }

    public ModifierKeys Modifiers { get; }
}
