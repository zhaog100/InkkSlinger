using InkkSlinger.Logging;

namespace InkkSlinger;

public enum SelectionMode
{
    Single,
    Multiple,
    Extended
}

file static class SelectionModeLogging
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(SelectionMode));

    static SelectionModeLogging()
    {
        Log.Debug("[SelectionMode] SelectionMode enum registered for logging");
    }
}
