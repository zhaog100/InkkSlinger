using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class SolidColorBrush : Brush
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SolidColorBrush>();

    private Color _color;

    public SolidColorBrush()
        : this(Color.Transparent)
    {
        Log.Debug("[SolidColorBrush] Default constructor delegating to this(Color.Transparent)");
    }

    public SolidColorBrush(Color color)
    {
        Log.Debug("[SolidColorBrush] Constructor called with color={Color}", color);
        _color = color;
        Log.Debug("[SolidColorBrush] Constructor set _color={Color}", _color);
    }

    public Color Color
    {
        get
        {
            Log.Debug("[SolidColorBrush] Color getter called");
            ReadPreamble();
            var value = _color;
            Log.Debug("[SolidColorBrush] Color getter returning color={Color}", value);
            return value;
        }
        set
        {
            Log.Debug("[SolidColorBrush] Color setter called with value={Value}", value);
            WritePreamble();
            if (_color == value)
            {
                Log.Debug("[SolidColorBrush] Color setter early return: _color == value (no change), color={Color}", _color);
                return;
            }

            Log.Debug("[SolidColorBrush] Color setter updating _color from={OldColor} to={NewColor}", _color, value);
            _color = value;
            WritePostscript();
            Log.Debug("[SolidColorBrush] Color setter completed, color is now={Color}", _color);
        }
    }

    protected override Freezable CreateInstanceCore()
    {
        Log.Debug("[SolidColorBrush] CreateInstanceCore called");
        var instance = new SolidColorBrush();
        Log.Debug("[SolidColorBrush] CreateInstanceCore returning new SolidColorBrush instance");
        return instance;
    }

    protected override void CloneCore(Freezable source)
    {
        Log.Debug("[SolidColorBrush] CloneCore called with source={SourceType}", source?.GetType().Name ?? "null");
        var typedSource = (SolidColorBrush)source;
        Log.Debug("[SolidColorBrush] CloneCore casting source._color={SourceColor}", typedSource._color);
        _color = typedSource._color;
        Log.Debug("[SolidColorBrush] CloneCore completed, _color={Color}", _color);
    }

    public override Color ToColor()
    {
        Log.Debug("[SolidColorBrush] ToColor called");
        var result = Color;
        Log.Debug("[SolidColorBrush] ToColor returning color={Color}", result);
        return result;
    }
}
