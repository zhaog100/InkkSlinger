using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class CommandManager
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(CommandManager));

    public static event EventHandler? RequerySuggested;

    public static void InvalidateRequerySuggested()
    {
        Log.Debug("[CommandManager] InvalidateRequerySuggested called");
        Dispatcher.VerifyAccess();
        RequerySuggested?.Invoke(null, EventArgs.Empty);
        Log.Debug("[CommandManager] InvalidateRequerySuggested completed, handlers invoked");
    }

    public static bool CanExecute(RoutedCommand command, object? parameter, UIElement? target)
    {
        Log.Debug("[CommandManager] CanExecute called with command={Command}, parameter={Parameter}, target={Target}", command, parameter, target);

        if (target == null)
        {
            Log.Debug("[CommandManager] CanExecute early return: target is null");
            return false;
        }

        if (!TryFindBinding(command, target, out var bindingOwner, out var binding))
        {
            Log.Debug("[CommandManager] CanExecute early return: binding not found for command={Command}", command);
            return false;
        }

        var args = new CanExecuteRoutedEventArgs(command, parameter, target)
        {
            CanExecute = binding.HasExecutedHandlers
        };

        Log.Debug("[CommandManager] CanExecute raising CanExecute on bindingOwner={BindingOwner}, HasExecutedHandlers={HasExecutedHandlers}", bindingOwner, binding.HasExecutedHandlers);
        binding.RaiseCanExecute(bindingOwner, args);
        Log.Debug("[CommandManager] CanExecute returning {CanExecute}", args.CanExecute);
        return args.CanExecute;
    }

    public static void Execute(RoutedCommand command, object? parameter, UIElement? target)
    {
        Log.Information("[CommandManager] Execute called with command={Command}, parameter={Parameter}, target={Target}", command, parameter, target);

        if (target == null)
        {
            Log.Information("[CommandManager] Execute early return: target is null");
            return;
        }

        if (!TryFindBinding(command, target, out var bindingOwner, out var binding))
        {
            Log.Information("[CommandManager] Execute early return: binding not found for command={Command}", command);
            return;
        }

        var canExecuteArgs = new CanExecuteRoutedEventArgs(command, parameter, target)
        {
            CanExecute = binding.HasExecutedHandlers
        };
        binding.RaiseCanExecute(bindingOwner, canExecuteArgs);

        if (!canExecuteArgs.CanExecute)
        {
            Log.Information("[CommandManager] Execute early return: CanExecute returned false");
            return;
        }

        if (!binding.HasExecutedHandlers)
        {
            Log.Information("[CommandManager] Execute early return: binding has no executed handlers");
            return;
        }

        var executedArgs = new ExecutedRoutedEventArgs(command, parameter, target);
        Log.Information("[CommandManager] Execute raising Executed on bindingOwner={BindingOwner}", bindingOwner);
        binding.RaiseExecuted(bindingOwner, executedArgs);
        Log.Information("[CommandManager] Execute completed");
    }

    private static bool TryFindBinding(
        RoutedCommand command,
        UIElement start,
        out UIElement bindingOwner,
        out CommandBinding binding)
    {
        Log.Debug("[CommandManager] TryFindBinding called with command={Command}, start={Start}", command, start);

        for (var current = start; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            Log.Debug("[CommandManager] TryFindBinding traversing to parent={Current}, CommandBindings count={Count}", current, current.CommandBindings.Count);

            foreach (var candidate in current.CommandBindings)
            {
                if (ReferenceEquals(candidate.Command, command))
                {
                    bindingOwner = current;
                    binding = candidate;
                    Log.Debug("[CommandManager] TryFindBinding found binding at current={Current}", current);
                    return true;
                }
            }
        }

        bindingOwner = null!;
        binding = null!;
        Log.Debug("[CommandManager] TryFindBinding returning false: no binding found");
        return false;
    }
}
