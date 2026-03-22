using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class RoutedCommand : System.Windows.Input.ICommand
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RoutedCommand>();

    public RoutedCommand(string? name = null, Type? ownerType = null)
    {
        Log.Debug("[RoutedCommand] Constructor entry with name={Name}, ownerType={OwnerType}", name, ownerType?.FullName);
        Name = name;
        OwnerType = ownerType;
        Log.Debug("[RoutedCommand] Constructor exit");
    }

    public string? Name { get; }

    public Type? OwnerType { get; }

    public event EventHandler? CanExecuteChanged
    {
        add
        {
            Log.Debug("[RoutedCommand] CanExecuteChanged handler added");
            CommandManager.RequerySuggested += value;
            Log.Debug("[RoutedCommand] CanExecuteChanged handler added to CommandManager.RequerySuggested");
        }
        remove
        {
            Log.Debug("[RoutedCommand] CanExecuteChanged handler removed");
            CommandManager.RequerySuggested -= value;
            Log.Debug("[RoutedCommand] CanExecuteChanged handler removed from CommandManager.RequerySuggested");
        }
    }

    public bool CanExecute(object? parameter)
    {
        Log.Debug("[RoutedCommand] CanExecute entry with parameter={Parameter}", parameter);
        var result = CanExecute(parameter, null);
        Log.Debug("[RoutedCommand] CanExecute exit returning {Result}", result);
        return result;
    }

    public void Execute(object? parameter)
    {
        Log.Debug("[RoutedCommand] Execute entry with parameter={Parameter}", parameter);
        Execute(parameter, null);
        Log.Debug("[RoutedCommand] Execute exit");
    }

    public bool CanExecute(object? parameter, UIElement? target)
    {
        Log.Debug("[RoutedCommand] CanExecute entry with parameter={Parameter}, target={Target}", parameter, target);
        var result = CommandManager.CanExecute(this, parameter, target);
        Log.Debug("[RoutedCommand] CanExecute exit returning {Result}", result);
        return result;
    }

    public void Execute(object? parameter, UIElement? target)
    {
        Log.Debug("[RoutedCommand] Execute entry with parameter={Parameter}, target={Target}", parameter, target);
        CommandManager.Execute(this, parameter, target);
        Log.Debug("[RoutedCommand] Execute exit");
    }
}
