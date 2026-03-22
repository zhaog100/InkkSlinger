using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly struct LayoutRect
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<LayoutRect>();

    public LayoutRect(float x, float y, float width, float height)
    {
        Log.Debug("[LayoutRect] Constructor entry with x={X}, y={Y}, width={Width}, height={Height}", x, y, width, height);
        X = x;
        Y = y;
        Width = width;
        Height = height;
        Log.Debug("[LayoutRect] Constructor exit with X={X}, Y={Y}, Width={Width}, Height={Height}", X, Y, Width, Height);
    }

    public float X { get; }

    public float Y { get; }

    public float Width { get; }

    public float Height { get; }
}
