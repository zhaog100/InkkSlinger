using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly struct Thickness
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Thickness>();

    public Thickness(float uniform)
        : this(uniform, uniform, uniform, uniform)
    {
        Log.Debug("[Thickness] Uniform constructor called with uniform={Uniform}", uniform);
    }

    public Thickness(float left, float top, float right, float bottom)
    {
        Log.Debug("[Thickness] Constructor called with left={Left}, top={Top}, right={Right}, bottom={Bottom}", left, top, right, bottom);
        Left = left;
        Top = top;
        Right = right;
        Bottom = bottom;
        Log.Debug("[Thickness] Thickness initialized: Left={Left}, Top={Top}, Right={Right}, Bottom={Bottom}", Left, Top, Right, Bottom);
    }

    public float Left { get; }

    public float Top { get; }

    public float Right { get; }

    public float Bottom { get; }

    public float Horizontal => Left + Right;

    public float Vertical => Top + Bottom;

    public static Thickness Empty => new(0f);
}
