using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class RoutedUICommand : RoutedCommand
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RoutedUICommand>();

    private string? _text;

    public RoutedUICommand(string? text = null, string? name = null, Type? ownerType = null)
        : base(name, ownerType)
    {
        Log.Debug("[RoutedUICommand] Constructor entry with text={Text}, name={Name}, ownerType={OwnerType}", text, name, ownerType?.FullName);
        _text = text;
        Log.Debug("[RoutedUICommand] Constructor exit, Text={Text}", _text);
    }

    public string? Text
    {
        get
        {
            Log.Debug("[RoutedUICommand] Text getter returning={Text}", _text);
            return _text;
        }
        set
        {
            if (_text == value)
            {
                Log.Debug("[RoutedUICommand] Text setter early return - value unchanged, Text={Text}", value);
                return;
            }
            Log.Debug("[RoutedUICommand] Text setter changing from={OldText} to={NewText}", _text, value);
            _text = value;
            Log.Debug("[RoutedUICommand] Text setter complete, Text={Text}", _text);
        }
    }
}
