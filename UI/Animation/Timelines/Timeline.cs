using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Timeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Timeline>();

    public TimeSpan BeginTime { get; set; } = TimeSpan.Zero;

    public Duration Duration { get; set; } = Duration.Automatic;

    public RepeatBehavior RepeatBehavior { get; set; } = new(1d);

    public bool AutoReverse { get; set; }

    public float SpeedRatio { get; set; } = 1f;

    public FillBehavior FillBehavior { get; set; } = FillBehavior.HoldEnd;

    internal virtual TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[Timeline] ResolveNaturalDuration entry: Duration={Duration}, HasTimeSpan={HasTimeSpan}", Duration, Duration.HasTimeSpan);

        if (Duration.HasTimeSpan)
        {
            Log.Debug("[Timeline] ResolveNaturalDuration: Duration has time span, returning {TimeSpan}", Duration.TimeSpan!.Value);
            return Duration.TimeSpan!.Value;
        }

        Log.Debug("[Timeline] ResolveNaturalDuration: Duration has no time span, returning TimeSpan.Zero");
        return TimeSpan.Zero;
    }
}
