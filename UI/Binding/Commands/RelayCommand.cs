using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class RelayCommand : System.Windows.Input.ICommand
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RelayCommand>();

    private readonly System.Action<object?> _execute;
    private readonly System.Func<object?, bool>? _canExecute;

    public RelayCommand(System.Action<object?> execute, System.Func<object?, bool>? canExecute = null)
    {
        Log.Debug("[RelayCommand] Constructor entry with execute={ExecuteIsNull}, canExecute={CanExecuteIsNull}",
            execute == null, canExecute == null);
        _execute = execute;
        _canExecute = canExecute;
        Log.Debug("[RelayCommand] Constructor exit");
    }

    public event System.EventHandler? CanExecuteChanged;

    public bool CanExecute(object? parameter)
    {
        Log.Debug("[RelayCommand] CanExecute entry with parameter={Parameter}", parameter);
        var result = _canExecute?.Invoke(parameter) ?? true;
        Log.Debug("[RelayCommand] CanExecute exit returning={Result}", result);
        return result;
    }

    public void Execute(object? parameter)
    {
        Log.Debug("[RelayCommand] Execute entry with parameter={Parameter}", parameter);
        if (!CanExecute(parameter))
        {
            Log.Debug("[RelayCommand] Execute early return - CanExecute returned false");
            return;
        }

        Log.Information("[RelayCommand] Execute invoking target action");
        _execute(parameter);
        Log.Debug("[RelayCommand] Execute exit");
    }

    public void RaiseCanExecuteChanged()
    {
        Log.Debug("[RelayCommand] RaiseCanExecuteChanged entry");
        CanExecuteChanged?.Invoke(this, System.EventArgs.Empty);
        Log.Debug("[RelayCommand] RaiseCanExecuteChanged exit");
    }
}
