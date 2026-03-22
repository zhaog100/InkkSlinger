using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class Brush : Freezable
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Brush>();

    public static implicit operator Brush(Color color)
    {
        Log.Debug("[Brush] Implicit conversion from Color called with color={Color}", color);
        var result = new SolidColorBrush(color);
        Log.Debug("[Brush] Implicit conversion created SolidColorBrush with color={Color}", color);
        return result;
    }

    public new Brush Clone()
    {
        Log.Debug("[Brush] Clone called");
        var result = (Brush)base.Clone();
        Log.Debug("[Brush] Clone returned Brush instance");
        return result;
    }

    public new Brush CloneCurrentValue()
    {
        Log.Debug("[Brush] CloneCurrentValue called");
        var result = (Brush)base.CloneCurrentValue();
        Log.Debug("[Brush] CloneCurrentValue returned Brush instance");
        return result;
    }

    public abstract Color ToColor();
}
