using InkkSlinger.Logging;

namespace InkkSlinger;

public enum GridResizeBehavior
{
    BasedOnAlignment,
    CurrentAndNext,
    PreviousAndCurrent,
    PreviousAndNext
}

internal static partial class GridResizeBehaviorLogging
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(GridResizeBehavior));
}
