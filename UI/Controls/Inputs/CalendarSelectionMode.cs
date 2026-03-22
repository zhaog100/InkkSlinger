using InkkSlinger.Logging;

namespace InkkSlinger;

public enum CalendarSelectionMode
{
    None,
    SingleDate,
    SingleRange,
    MultipleRange
}

internal static partial class CalendarSelectionModeExtensions
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CalendarSelectionMode>();

    static CalendarSelectionModeExtensions()
    {
        Log.Debug("[CalendarSelectionMode] Logger registered for {CalendarSelectionMode}", typeof(CalendarSelectionMode).FullName);
    }
}
