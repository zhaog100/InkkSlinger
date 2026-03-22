using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class CanExecuteRoutedEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CanExecuteRoutedEventArgs>();

    private bool _canExecute;
    private bool _handled;
    private Exception? _exception;

    public CanExecuteRoutedEventArgs(System.Windows.Input.ICommand command, object? parameter, UIElement? target)
    {
        Log.Debug("[CanExecuteRoutedEventArgs] Constructor entry: command={CommandType}, parameter={Parameter}, target={Target}",
            command?.GetType().FullName ?? "null", parameter, target);

        if (command == null)
        {
            Log.Error("[CanExecuteRoutedEventArgs] Constructor failed: command is null");
            throw new ArgumentNullException(nameof(command));
        }

        Command = command;
        Parameter = parameter;
        Target = target;
        _canExecute = false;
        _handled = false;
        _exception = null;

        Log.Information("[CanExecuteRoutedEventArgs] Constructed: Command={CommandType}, Parameter={Parameter}, Target={Target}",
            command.GetType().FullName, parameter, target);
    }

    public System.Windows.Input.ICommand Command { get; }

    public object? Parameter { get; }

    public UIElement? Target { get; }

    public bool CanExecute
    {
        get => _canExecute;
        set
        {
            if (_canExecute != value)
            {
                Log.Debug("[CanExecuteRoutedEventArgs] CanExecute changing from {OldValue} to {NewValue}", _canExecute, value);
                _canExecute = value;
                Log.Debug("[CanExecuteRoutedEventArgs] CanExecute changed to {NewValue}", _canExecute);
            }
        }
    }

    public bool Handled
    {
        get => _handled;
        set
        {
            if (_handled != value)
            {
                Log.Debug("[CanExecuteRoutedEventArgs] Handled changing from {OldValue} to {NewValue}", _handled, value);
                _handled = value;
                Log.Debug("[CanExecuteRoutedEventArgs] Handled changed to {NewValue}", _handled);
            }
        }
    }

    public Exception? Exception
    {
        get => _exception;
        set
        {
            if (_exception != value)
            {
                Log.Debug("[CanExecuteRoutedEventArgs] Exception changing from {OldException} to {NewException}",
                    _exception?.GetType().FullName ?? "null", value?.GetType().FullName ?? "null");
                _exception = value;
                if (_exception != null)
                {
                    Log.Warning("[CanExecuteRoutedEventArgs] Exception set to {ExceptionType}: {ExceptionMessage}",
                        _exception.GetType().FullName, _exception.Message);
                }
                else
                {
                    Log.Debug("[CanExecuteRoutedEventArgs] Exception cleared");
                }
            }
        }
    }
}
