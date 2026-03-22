using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class MouseBinding : InputBinding
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MouseBinding>();

    public MouseButton Button { get; set; }

    public ModifierKeys Modifiers { get; set; }

    public MouseGesture Gesture
    {
        get
        {
            Log.Debug("[MouseBinding] Gesture getter returning new MouseGesture(Button={Button}, Modifiers={Modifiers})", Button, Modifiers);
            return new MouseGesture(Button, Modifiers);
        }
        set
        {
            Log.Debug("[MouseBinding] Gesture setter - Button={OldButton}, Modifiers={OldModifiers} -> Button={NewButton}, Modifiers={NewModifiers}", Button, Modifiers, value.Button, value.Modifiers);
            Button = value.Button;
            Modifiers = value.Modifiers;
        }
    }

    public bool Matches(MouseButton button, ModifierKeys modifiers)
    {
        Log.Debug("[MouseBinding] Matches called with button={Button}, modifiers={Modifiers}, current Button={CurrentButton}, current Modifiers={CurrentModifiers}", button, modifiers, Button, Modifiers);
        var matches = Button == button && Modifiers == modifiers;
        Log.Debug("[MouseBinding] Matches returning {Result} (Button match: {ButtonMatch}, Modifiers match: {ModifiersMatch})", matches, Button == button, Modifiers == modifiers);
        return matches;
    }
}