using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class InputBinding
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<InputBinding>();

    public System.Windows.Input.ICommand? Command { get; set; }

    public object? CommandParameter { get; set; }

    public UIElement? CommandTarget { get; set; }
}
