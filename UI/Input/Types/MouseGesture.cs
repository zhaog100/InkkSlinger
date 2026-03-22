using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly record struct MouseGesture(MouseButton Button, ModifierKeys Modifiers)
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(MouseGesture));

    public bool Matches(MouseButton button, ModifierKeys modifiers)
    {
        Log.Debug("[MouseGesture] Matches called with button={Button}, modifiers={Modifiers}", button, modifiers);
        var result = Button == button && Modifiers == modifiers;
        Log.Debug("[MouseGesture] Matches returning {Result} (this.Button={ThisButton}, this.Modifiers={ThisModifiers})", result, Button, Modifiers);
        return result;
    }

    public override string ToString()
    {
        Log.Debug("[MouseGesture] ToString called");
        var result = Format(Button, Modifiers);
        Log.Debug("[MouseGesture] ToString returning {Result}", result);
        return result;
    }

    public static string Format(MouseButton button, ModifierKeys modifiers)
    {
        Log.Debug("[MouseGesture] Format called with button={Button}, modifiers={Modifiers}", button, modifiers);
        var buttonText = FormatButton(button);
        if (modifiers == ModifierKeys.None)
        {
            Log.Debug("[MouseGesture] Format early-return (no modifiers), buttonText={ButtonText}", buttonText);
            return buttonText;
        }

        var segments = new System.Collections.Generic.List<string>(4);
        if ((modifiers & ModifierKeys.Control) != 0)
        {
            Log.Debug("[MouseGesture] Format adding Ctrl modifier");
            segments.Add("Ctrl");
        }

        if ((modifiers & ModifierKeys.Alt) != 0)
        {
            Log.Debug("[MouseGesture] Format adding Alt modifier");
            segments.Add("Alt");
        }

        if ((modifiers & ModifierKeys.Shift) != 0)
        {
            Log.Debug("[MouseGesture] Format adding Shift modifier");
            segments.Add("Shift");
        }

        segments.Add(buttonText);
        var result = string.Join("+", segments);
        Log.Debug("[MouseGesture] Format returning {Result}, segmentCount={SegmentCount}", result, segments.Count);
        return result;
    }

    private static string FormatButton(MouseButton button)
    {
        Log.Debug("[MouseGesture] FormatButton called with button={Button}", button);
        var result = button switch
        {
            MouseButton.Left => "LeftClick",
            MouseButton.Right => "RightClick",
            MouseButton.Middle => "MiddleClick",
            MouseButton.XButton1 => "XButton1Click",
            MouseButton.XButton2 => "XButton2Click",
            _ => button.ToString()
        };
        Log.Debug("[MouseGesture] FormatButton returning {Result}", result);
        return result;
    }
}
