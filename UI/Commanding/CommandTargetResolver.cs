using InkkSlinger.Logging;

namespace InkkSlinger;

public static class CommandTargetResolver
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(CommandTargetResolver));

    public static UIElement Resolve(UIElement? commandTarget, UIElement fallbackTarget)
    {
        Log.Debug("[CommandTargetResolver] Resolve called with commandTarget={CommandTarget}, fallbackTarget={FallbackTarget}", commandTarget, fallbackTarget);

        if (commandTarget != null)
        {
            Log.Debug("[CommandTargetResolver] Resolve early exit - commandTarget is not null, returning commandTarget directly");
            return commandTarget;
        }

        Log.Debug("[CommandTargetResolver] Resolve proceeding to check FocusManager.GetFocusedElement()");

        var focusedElement = FocusManager.GetFocusedElement();

        if (focusedElement != null)
        {
            Log.Information("[CommandTargetResolver] Resolve returning focusedElement={FocusedElement}", focusedElement);
            return focusedElement;
        }

        Log.Information("[CommandTargetResolver] Resolve returning fallbackTarget={FallbackTarget}", fallbackTarget);
        return fallbackTarget;
    }
}
