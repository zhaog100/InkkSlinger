using InkkSlinger.Logging;

namespace InkkSlinger;

public enum AdornerTrackingMode
{
    LayoutSlot,
    RenderBounds
}

internal static partial class AdornerTrackingModeExtensions
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(AdornerTrackingMode));
}
