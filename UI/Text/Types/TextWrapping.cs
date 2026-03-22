using InkkSlinger.Logging;

namespace InkkSlinger;

public enum TextWrapping
{
    NoWrap,
    Wrap,
    WrapWithOverflow
}

internal static class TextWrappingLogging
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(TextWrapping));

    static TextWrappingLogging()
    {
        Log.Debug("[TextWrapping] TextWrappingLogging static constructor initialized");
    }
}
