using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class CommandSourceExecution
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(CommandSourceExecution));

    public static bool TryExecute(ICommandSource source, UIElement fallbackTarget)
    {
        Log.Debug("[CommandSourceExecution] TryExecute entry: source={Source}, fallbackTarget={FallbackTarget}",
            source, fallbackTarget);

        if (source == null)
        {
            Log.Warning("[CommandSourceExecution] TryExecute early-return: source is null");
            throw new ArgumentNullException(nameof(source));
        }

        if (fallbackTarget == null)
        {
            Log.Warning("[CommandSourceExecution] TryExecute early-return: fallbackTarget is null");
            throw new ArgumentNullException(nameof(fallbackTarget));
        }

        var result = TryExecute(source.Command, source.CommandParameter, source.CommandTarget, fallbackTarget);
        Log.Debug("[CommandSourceExecution] TryExecute exit: returning={Result}", result);
        return result;
    }

    public static bool CanExecute(ICommandSource source, UIElement fallbackTarget)
    {
        Log.Debug("[CommandSourceExecution] CanExecute entry: source={Source}, fallbackTarget={FallbackTarget}",
            source, fallbackTarget);

        if (source == null)
        {
            Log.Warning("[CommandSourceExecution] CanExecute early-return: source is null");
            throw new ArgumentNullException(nameof(source));
        }

        if (fallbackTarget == null)
        {
            Log.Warning("[CommandSourceExecution] CanExecute early-return: fallbackTarget is null");
            throw new ArgumentNullException(nameof(fallbackTarget));
        }

        var result = CanExecute(source.Command, source.CommandParameter, source.CommandTarget, fallbackTarget);
        Log.Debug("[CommandSourceExecution] CanExecute exit: returning={Result}", result);
        return result;
    }

    public static bool TryExecute(
        System.Windows.Input.ICommand? command,
        object? parameter,
        UIElement? commandTarget,
        UIElement fallbackTarget)
    {
        Log.Debug("[CommandSourceExecution] TryExecute entry: command={Command}, parameter={Parameter}, commandTarget={CommandTarget}, fallbackTarget={FallbackTarget}",
            command, parameter, commandTarget, fallbackTarget);

        if (command == null)
        {
            Log.Debug("[CommandSourceExecution] TryExecute early-return: command is null, returning=false");
            return false;
        }

        if (command is RoutedCommand routedCommand)
        {
            Log.Debug("[CommandSourceExecution] TryExecute branch: command is RoutedCommand, resolving target");

            var target = CommandTargetResolver.Resolve(commandTarget, fallbackTarget);
            Log.Debug("[CommandSourceExecution] TryExecute resolved target={Target} for RoutedCommand", target);

            if (!CommandManager.CanExecute(routedCommand, parameter, target))
            {
                Log.Information("[CommandSourceExecution] TryExecute early-return: RoutedCommand {RoutedCommand} cannot execute, returning=false",
                    routedCommand);
                return false;
            }

            CommandManager.Execute(routedCommand, parameter, target);
            Log.Information("[CommandSourceExecution] TryExecute executed RoutedCommand {RoutedCommand}, returning=true",
                routedCommand);
            return true;
        }

        Log.Debug("[CommandSourceExecution] TryExecute branch: command is not a RoutedCommand, checking CanExecute");

        if (!command.CanExecute(parameter))
        {
            Log.Information("[CommandSourceExecution] TryExecute early-return: command.CanExecute returned false, returning=false");
            return false;
        }

        command!.Execute(parameter);
        Log.Information("[CommandSourceExecution] TryExecute executed command, returning=true");
        return true;
    }

    public static bool CanExecute(
        System.Windows.Input.ICommand? command,
        object? parameter,
        UIElement? commandTarget,
        UIElement fallbackTarget)
    {
        Log.Debug("[CommandSourceExecution] CanExecute entry: command={Command}, parameter={Parameter}, commandTarget={CommandTarget}, fallbackTarget={FallbackTarget}",
            command, parameter, commandTarget, fallbackTarget);

        if (command == null)
        {
            Log.Debug("[CommandSourceExecution] CanExecute early-return: command is null, returning=false");
            return false;
        }

        if (command is RoutedCommand routedCommand)
        {
            Log.Debug("[CommandSourceExecution] CanExecute branch: command is RoutedCommand, resolving target");

            var target = CommandTargetResolver.Resolve(commandTarget, fallbackTarget);
            Log.Debug("[CommandSourceExecution] CanExecute resolved target={Target} for RoutedCommand", target);

            var result = CommandManager.CanExecute(routedCommand, parameter, target);
            Log.Debug("[CommandSourceExecution] CanExecute exit: RoutedCommand CanExecute={Result}, returning={Result}",
                result, result);
            return result;
        }

        Log.Debug("[CommandSourceExecution] CanExecute branch: command is not a RoutedCommand, calling command.CanExecute");

        var canExecuteResult = command.CanExecute(parameter);
        Log.Debug("[CommandSourceExecution] CanExecute exit: command.CanExecute={Result}, returning={Result}",
            canExecuteResult, canExecuteResult);
        return canExecuteResult;
    }
}
