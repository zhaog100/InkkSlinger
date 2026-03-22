using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class CommandBinding
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CommandBinding>();

    public CommandBinding(System.Windows.Input.ICommand command)
    {
        Log.Debug("[CommandBinding] Constructor called with command={CommandType}", command?.GetType().Name ?? "null");
        Command = command ?? throw new ArgumentNullException(nameof(command));
        Log.Debug("[CommandBinding] Command property set, Command={CommandType}", command.GetType().Name);
    }

    public CommandBinding(System.Windows.Input.ICommand command, EventHandler<ExecutedRoutedEventArgs> executed)
        : this(command)
    {
        Log.Debug("[CommandBinding] Constructor with Executed handler called, executed={ExecutedHandlerType}", executed?.GetType().Name ?? "null");
        Executed += executed ?? throw new ArgumentNullException(nameof(executed));
        Log.Debug("[CommandBinding] Executed event handler attached");
    }

    public CommandBinding(
        System.Windows.Input.ICommand command,
        EventHandler<ExecutedRoutedEventArgs> executed,
        EventHandler<CanExecuteRoutedEventArgs> canExecute)
        : this(command, executed)
    {
        Log.Debug("[CommandBinding] Constructor with Executed and CanExecute handlers called, canExecute={CanExecuteHandlerType}", canExecute?.GetType().Name ?? "null");
        CanExecute += canExecute ?? throw new ArgumentNullException(nameof(canExecute));
        Log.Debug("[CommandBinding] CanExecute event handler attached");
    }

    public System.Windows.Input.ICommand Command { get; }

    public event EventHandler<ExecutedRoutedEventArgs>? Executed;

    public event EventHandler<CanExecuteRoutedEventArgs>? CanExecute;

    internal bool HasExecutedHandlers => Executed != null;

    internal void RaiseCanExecute(UIElement sender, CanExecuteRoutedEventArgs args)
    {
        Log.Debug("[CommandBinding] RaiseCanExecute called, sender={SenderType}, args={ArgsType}, hasHandlers={HasCanExecuteHandlers}",
            sender?.GetType().Name ?? "null", args?.GetType().Name ?? "null", CanExecute != null);
        if (CanExecute != null)
        {
            Log.Debug("[CommandBinding] Invoking CanExecute handler");
            CanExecute.Invoke(sender, args);
            Log.Debug("[CommandBinding] CanExecute handler invoked successfully");
        }
        else
        {
            Log.Debug("[CommandBinding] CanExecute handler was null, skipping invocation");
        }
    }

    internal void RaiseExecuted(UIElement sender, ExecutedRoutedEventArgs args)
    {
        Log.Debug("[CommandBinding] RaiseExecuted called, sender={SenderType}, args={ArgsType}, hasHandlers={HasExecutedHandlers}",
            sender?.GetType().Name ?? "null", args?.GetType().Name ?? "null", Executed != null);
        if (Executed != null)
        {
            Log.Debug("[CommandBinding] Invoking Executed handler");
            Executed.Invoke(sender, args);
            Log.Debug("[CommandBinding] Executed handler invoked successfully");
        }
        else
        {
            Log.Debug("[CommandBinding] Executed handler was null, skipping invocation");
        }
    }
}

