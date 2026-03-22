using System.Windows.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public interface ICommandSource
{
    // Logger field for ICommandSource (interfaces cannot have fields; instrumentation placeholder)
    // private static readonly Serilog.ILogger Log = Logger.GetFor<ICommandSource>();

    System.Windows.Input.ICommand? Command { get; }

    object? CommandParameter { get; }

    UIElement? CommandTarget { get; }
}
