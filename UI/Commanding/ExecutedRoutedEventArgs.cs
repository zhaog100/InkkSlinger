using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class ExecutedRoutedEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ExecutedRoutedEventArgs>();

    public ExecutedRoutedEventArgs(System.Windows.Input.ICommand command, object? parameter, UIElement? target)
    {
        Log.Debug("[ExecutedRoutedEventArgs] Constructor entry with command={Command}, parameter={Parameter}, target={Target}", command, parameter, target);

        if (command == null)
        {
            Log.Error("[ExecutedRoutedEventArgs] Command is null, throwing ArgumentNullException");
            throw new ArgumentNullException(nameof(command));
        }

        Command = command;
        Log.Debug("[ExecutedRoutedEventArgs] Command assigned: {CommandType}", command.GetType().FullName);

        Parameter = parameter;
        Log.Debug("[ExecutedRoutedEventArgs] Parameter assigned: {ParameterValue}", parameter);

        Target = target;
        Log.Debug("[ExecutedRoutedEventArgs] Target assigned: {TargetType}", target?.GetType().FullName ?? "null");

        Log.Information("[ExecutedRoutedEventArgs] ExecutedRoutedEventArgs constructed successfully");
    }

    public System.Windows.Input.ICommand Command { get; }

    public object? Parameter { get; }

    public UIElement? Target { get; }

    public bool Handled
    {
        get => _handled;
        set
        {
            Log.Debug("[ExecutedRoutedEventArgs] Handled changed from {OldValue} to {NewValue}", _handled, value);
            _handled = value;
        }
    }

    private bool _handled;

    public Exception? Exception
    {
        get => _exception;
        set
        {
            if (value != null)
            {
                Log.Warning("[ExecutedRoutedEventArgs] Exception set: {ExceptionType} - {ExceptionMessage}", value.GetType().FullName, value.Message);
            }
            else
            {
                Log.Debug("[ExecutedRoutedEventArgs] Exception cleared");
            }
            _exception = value;
        }
    }

    private Exception? _exception;
}
