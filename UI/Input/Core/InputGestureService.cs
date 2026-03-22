using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class InputGestureService
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(InputGestureService));

    public static void Register(
        Keys key,
        ModifierKeys modifiers,
        RoutedCommand command,
        UIElement target,
        object? parameter = null)
    {
        Log.Debug("[InputGestureService] Register called with key={Key}, modifiers={Modifiers}, command={Command}, target={Target}, parameter={Parameter}", key, modifiers, command, target, parameter);
        Dispatcher.VerifyAccess();
        Log.Debug("[InputGestureService] Dispatcher access verified");

        try
        {
            ArgumentNullException.ThrowIfNull(command);
            Log.Debug("[InputGestureService] command is not null");
        }
        catch (ArgumentNullException ex)
        {
            Log.Error(ex, "[InputGestureService] command is null in Register(Keys)");
            throw;
        }

        try
        {
            ArgumentNullException.ThrowIfNull(target);
            Log.Debug("[InputGestureService] target is not null");
        }
        catch (ArgumentNullException ex)
        {
            Log.Error(ex, "[InputGestureService] target is null in Register(Keys)");
            throw;
        }

        var registration = ImperativeRegistration.ForKey(key, modifiers, command, target, parameter);
        Log.Debug("[InputGestureService] Created ImperativeRegistration for key: kind={Kind}, key={Key}, modifiers={Modifiers}", registration.Kind, key, modifiers);
        _imperativeRegistrations.Add(registration);
        Log.Information("[InputGestureService] Registered imperative gesture for key={Key}, modifiers={Modifiers}, command={Command}", key, modifiers, command);
    }

    public static void Register(
        MouseButton button,
        ModifierKeys modifiers,
        RoutedCommand command,
        UIElement target,
        object? parameter = null)
    {
        Log.Debug("[InputGestureService] Register called with button={Button}, modifiers={Modifiers}, command={Command}, target={Target}, parameter={Parameter}", button, modifiers, command, target, parameter);
        Dispatcher.VerifyAccess();
        Log.Debug("[InputGestureService] Dispatcher access verified");

        try
        {
            ArgumentNullException.ThrowIfNull(command);
            Log.Debug("[InputGestureService] command is not null");
        }
        catch (ArgumentNullException ex)
        {
            Log.Error(ex, "[InputGestureService] command is null in Register(MouseButton)");
            throw;
        }

        try
        {
            ArgumentNullException.ThrowIfNull(target);
            Log.Debug("[InputGestureService] target is not null");
        }
        catch (ArgumentNullException ex)
        {
            Log.Error(ex, "[InputGestureService] target is null in Register(MouseButton)");
            throw;
        }

        var registration = ImperativeRegistration.ForMouse(button, modifiers, command, target, parameter);
        Log.Debug("[InputGestureService] Created ImperativeRegistration for mouse: kind={Kind}, button={Button}, modifiers={Modifiers}", registration.Kind, button, modifiers);
        _imperativeRegistrations.Add(registration);
        Log.Information("[InputGestureService] Registered imperative gesture for button={Button}, modifiers={Modifiers}, command={Command}", button, modifiers, command);
    }

    public static void Clear()
    {
        Log.Debug("[InputGestureService] Clear called");
        Dispatcher.VerifyAccess();
        Log.Debug("[InputGestureService] Dispatcher access verified");

        var count = _imperativeRegistrations.Count;
        _imperativeRegistrations.Clear();
        Log.Information("[InputGestureService] Cleared {Count} imperative registrations", count);
    }

    public static bool Execute(Keys key, ModifierKeys modifiers, UIElement? focusedElement, UIElement visualRoot)
    {
        Log.Debug("[InputGestureService] Execute called with key={Key}, modifiers={Modifiers}, focusedElement={FocusedElement}, visualRoot={VisualRoot}", key, modifiers, focusedElement, visualRoot);

        var executed = ExecuteMatchingBindings(
            static (binding, state) => binding is KeyBinding keyBinding && keyBinding.Matches(state.key, state.modifiers),
            (key, modifiers),
            focusedElement,
            visualRoot);
        Log.Debug("[InputGestureService] ExecuteMatchingBindings result: {Executed}", executed);

        var imperativeResult = ExecuteMatchingImperativeKeyRegistrations(key, modifiers, visualRoot);
        Log.Debug("[InputGestureService] ExecuteMatchingImperativeKeyRegistrations result: {ImperativeResult}", imperativeResult);

        var result = imperativeResult || executed;
        Log.Information("[InputGestureService] Execute(Keys) returning {Result} (imperative={ImperativeResult}, bindings={Executed})", result, imperativeResult, executed);
        return result;
    }

    public static bool Execute(MouseButton button, ModifierKeys modifiers, UIElement? focusedElement, UIElement visualRoot)
    {
        Log.Debug("[InputGestureService] Execute called with button={Button}, modifiers={Modifiers}, focusedElement={FocusedElement}, visualRoot={VisualRoot}", button, modifiers, focusedElement, visualRoot);

        var executed = ExecuteMatchingBindings(
            static (binding, state) => binding is MouseBinding mouseBinding && mouseBinding.Matches(state.button, state.modifiers),
            (button, modifiers),
            focusedElement,
            visualRoot);
        Log.Debug("[InputGestureService] ExecuteMatchingBindings result: {Executed}", executed);

        var imperativeResult = ExecuteMatchingImperativeMouseRegistrations(button, modifiers, visualRoot);
        Log.Debug("[InputGestureService] ExecuteMatchingImperativeMouseRegistrations result: {ImperativeResult}", imperativeResult);

        var result = imperativeResult || executed;
        Log.Information("[InputGestureService] Execute(MouseButton) returning {Result} (imperative={ImperativeResult}, bindings={Executed})", result, imperativeResult, executed);
        return result;
    }

    public static bool TryGetFirstGestureTextForCommand(
        System.Windows.Input.ICommand command,
        UIElement start,
        out string gestureText)
    {
        Log.Debug("[InputGestureService] TryGetFirstGestureTextForCommand called with command={Command}, start={Start}", command, start);

        for (var current = start; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            Log.Debug("[InputGestureService] Traversing element: {Current}, InputBindings.Count={InputBindingsCount}", current, current.InputBindings.Count);

            for (var i = 0; i < current.InputBindings.Count; i++)
            {
                if (current.InputBindings[i] is not KeyBinding keyBinding)
                {
                    Log.Debug("[InputGestureService] InputBindings[{Index}] is not KeyBinding, skipping", i);
                    continue;
                }

                Log.Debug("[InputGestureService] InputBindings[{Index}] is KeyBinding, checking command match", i);

                if (!ReferenceEquals(keyBinding.Command, command))
                {
                    Log.Debug("[InputGestureService] KeyBinding[{Index}] command does not match, skipping", i);
                    continue;
                }

                gestureText = keyBinding.GetDisplayString();
                Log.Information("[InputGestureService] Found gesture text={GestureText} for command={Command}", gestureText, command);
                return true;
            }
        }

        gestureText = string.Empty;
        Log.Debug("[InputGestureService] No gesture text found for command={Command}, returning empty string", command);
        return false;
    }

    private static bool ExecuteMatchingBindings<TState>(
        Func<InputBinding, TState, bool> matcher,
        TState state,
        UIElement? focusedElement,
        UIElement visualRoot)
    {
        Log.Debug("[InputGestureService] ExecuteMatchingBindings called with focusedElement={FocusedElement}, visualRoot={VisualRoot}", focusedElement, visualRoot);

        var start = focusedElement ?? visualRoot;
        Log.Debug("[InputGestureService] Binding search starting from: {Start}", start);

        var executed = false;

        for (var current = start; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            Log.Debug("[InputGestureService] Traversing up from: {Current}, InputBindings.Count={Count}", current, current.InputBindings.Count);

            for (var i = 0; i < current.InputBindings.Count; i++)
            {
                if (current.InputBindings[i] is not InputBinding binding || !matcher(binding, state))
                {
                    continue;
                }

                Log.Debug("[InputGestureService] InputBindings[{Index}] matched, attempting execute", i);

                if (TryExecuteBinding(binding, focusedElement, current))
                {
                    Log.Debug("[InputGestureService] TryExecuteBinding succeeded for InputBindings[{Index}]", i);
                    executed = true;
                }
                else
                {
                    Log.Debug("[InputGestureService] TryExecuteBinding returned false for InputBindings[{Index}]", i);
                }
            }
        }

        Log.Debug("[InputGestureService] ExecuteMatchingBindings returning {Executed}", executed);
        return executed;
    }

    private static bool ExecuteMatchingImperativeKeyRegistrations(Keys key, ModifierKeys modifiers, UIElement visualRoot)
    {
        Log.Debug("[InputGestureService] ExecuteMatchingImperativeKeyRegistrations called with key={Key}, modifiers={Modifiers}, visualRoot={VisualRoot}", key, modifiers, visualRoot);

        var executed = false;
        var registrationCount = _imperativeRegistrations.Count;
        Log.Debug("[InputGestureService] Scanning {Count} imperative registrations for key match", registrationCount);

        for (var i = 0; i < _imperativeRegistrations.Count; i++)
        {
            var registration = _imperativeRegistrations[i];
            Log.Debug("[InputGestureService] Checking registration[{Index}]: kind={Kind}", i, registration.Kind);

            if (!registration.TryGetTarget(out var target))
            {
                Log.Warning("[InputGestureService] Registration[{Index}] target is dead, removing", i);
                _imperativeRegistrations.RemoveAt(i);
                i--;
                continue;
            }

            if (!registration.Matches(key, modifiers))
            {
                Log.Debug("[InputGestureService] Registration[{Index}] does not match key={Key}, modifiers={Modifiers}", i, key, modifiers);
                continue;
            }

            Log.Debug("[InputGestureService] Registration[{Index}] matches key/modifiers, checking visual tree", i);

            if (!IsInVisualTree(target, visualRoot))
            {
                Log.Debug("[InputGestureService] Registration[{Index}] target is not in visual tree of visualRoot", i);
                continue;
            }

            if (TryExecuteImperativeRegistration(registration, target))
            {
                Log.Information("[InputGestureService] Executed imperative registration[{Index}] for key={Key}, modifiers={Modifiers}", i, key, modifiers);
                executed = true;
            }
            else
            {
                Log.Debug("[InputGestureService] TryExecuteImperativeRegistration returned false for registration[{Index}]", i);
            }
        }

        Log.Debug("[InputGestureService] ExecuteMatchingImperativeKeyRegistrations returning {Executed}", executed);
        return executed;
    }

    private static bool ExecuteMatchingImperativeMouseRegistrations(MouseButton button, ModifierKeys modifiers, UIElement visualRoot)
    {
        Log.Debug("[InputGestureService] ExecuteMatchingImperativeMouseRegistrations called with button={Button}, modifiers={Modifiers}, visualRoot={VisualRoot}", button, modifiers, visualRoot);

        var executed = false;
        var registrationCount = _imperativeRegistrations.Count;
        Log.Debug("[InputGestureService] Scanning {Count} imperative registrations for mouse match", registrationCount);

        for (var i = 0; i < _imperativeRegistrations.Count; i++)
        {
            var registration = _imperativeRegistrations[i];
            Log.Debug("[InputGestureService] Checking registration[{Index}]: kind={Kind}", i, registration.Kind);

            if (!registration.TryGetTarget(out var target))
            {
                Log.Warning("[InputGestureService] Registration[{Index}] target is dead, removing", i);
                _imperativeRegistrations.RemoveAt(i);
                i--;
                continue;
            }

            if (!registration.Matches(button, modifiers))
            {
                Log.Debug("[InputGestureService] Registration[{Index}] does not match button={Button}, modifiers={Modifiers}", i, button, modifiers);
                continue;
            }

            Log.Debug("[InputGestureService] Registration[{Index}] matches button/modifiers, checking visual tree", i);

            if (!IsInVisualTree(target, visualRoot))
            {
                Log.Debug("[InputGestureService] Registration[{Index}] target is not in visual tree of visualRoot", i);
                continue;
            }

            if (TryExecuteImperativeRegistration(registration, target))
            {
                Log.Information("[InputGestureService] Executed imperative registration[{Index}] for button={Button}, modifiers={Modifiers}", i, button, modifiers);
                executed = true;
            }
            else
            {
                Log.Debug("[InputGestureService] TryExecuteImperativeRegistration returned false for registration[{Index}]", i);
            }
        }

        Log.Debug("[InputGestureService] ExecuteMatchingImperativeMouseRegistrations returning {Executed}", executed);
        return executed;
    }

    private static bool TryExecuteImperativeRegistration(ImperativeRegistration registration, UIElement target)
    {
        Log.Debug("[InputGestureService] TryExecuteImperativeRegistration called");

        var command = registration.Command;
        Log.Debug("[InputGestureService] Command: {Command}, Parameter: {Parameter}", command, registration.Parameter);

        if (!CommandManager.CanExecute(command, registration.Parameter, target))
        {
            Log.Debug("[InputGestureService] CanExecute returned false, cannot execute");
            return false;
        }

        Log.Debug("[InputGestureService] CanExecute returned true, executing command");
        CommandManager.Execute(command, registration.Parameter, target);
        Log.Information("[InputGestureService] Executed imperative registration command");
        return true;
    }

    private static bool IsInVisualTree(UIElement target, UIElement visualRoot)
    {
        Log.Debug("[InputGestureService] IsInVisualTree called with target={Target}, visualRoot={VisualRoot}", target, visualRoot);

        for (var current = target; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            Log.Debug("[InputGestureService] Traversing: {Current}", current);

            if (ReferenceEquals(current, visualRoot))
            {
                Log.Debug("[InputGestureService] Found visualRoot in ancestor chain, returning true");
                return true;
            }
        }

        Log.Debug("[InputGestureService] visualRoot not found in ancestor chain, returning false");
        return false;
    }

    private static bool TryExecuteBinding(InputBinding binding, UIElement? focusedElement, UIElement owner)
    {
        Log.Debug("[InputGestureService] TryExecuteBinding called");

        var command = binding.Command;
        Log.Debug("[InputGestureService] Binding command: {Command}, CommandTarget: {CommandTarget}, CommandParameter: {CommandParameter}", command, binding.CommandTarget, binding.CommandParameter);

        if (command == null)
        {
            Log.Debug("[InputGestureService] command is null, returning false");
            return false;
        }

        var target = binding.CommandTarget ?? focusedElement ?? owner;
        Log.Debug("[InputGestureService] Resolved target: {Target}", target);

        if (command is RoutedCommand routedCommand)
        {
            Log.Debug("[InputGestureService] command is RoutedCommand, checking CanExecute");

            if (!CommandManager.CanExecute(routedCommand, binding.CommandParameter, target))
            {
                Log.Debug("[InputGestureService] RoutedCommand CanExecute returned false, returning false");
                return false;
            }

            Log.Debug("[InputGestureService] RoutedCommand CanExecute returned true, executing");
            CommandManager.Execute(routedCommand, binding.CommandParameter, target);
            Log.Information("[InputGestureService] Executed RoutedCommand");
            return true;
        }

        if (!command.CanExecute(binding.CommandParameter))
        {
            Log.Debug("[InputGestureService] command.CanExecute returned false, returning false");
            return false;
        }

        Log.Debug("[InputGestureService] command.CanExecute returned true, executing");
        command.Execute(binding.CommandParameter);
        Log.Information("[InputGestureService] Executed command");
        return true;
    }

    private static readonly List<ImperativeRegistration> _imperativeRegistrations = new();

    private readonly struct ImperativeRegistration
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(ImperativeRegistration));

        private ImperativeRegistration(
            ImperativeRegistrationKind kind,
            Keys key,
            MouseButton button,
            ModifierKeys modifiers,
            RoutedCommand command,
            UIElement target,
            object? parameter)
        {
            Kind = kind;
            Key = key;
            Button = button;
            Modifiers = modifiers;
            Command = command;
            Target = new WeakReference<UIElement>(target);
            Parameter = parameter;
        }

        public ImperativeRegistrationKind Kind { get; }

        public Keys Key { get; }

        public MouseButton Button { get; }

        public ModifierKeys Modifiers { get; }

        public RoutedCommand Command { get; }

        public WeakReference<UIElement> Target { get; }

        public object? Parameter { get; }

        public static ImperativeRegistration ForKey(
            Keys key,
            ModifierKeys modifiers,
            RoutedCommand command,
            UIElement target,
            object? parameter)
        {
            Log.Debug("[ImperativeRegistration] ForKey called with key={Key}, modifiers={Modifiers}, command={Command}, parameter={Parameter}", key, modifiers, command, parameter);

            var registration = new ImperativeRegistration(
                ImperativeRegistrationKind.Key,
                key,
                default,
                modifiers,
                command,
                target,
                parameter);

            Log.Debug("[ImperativeRegistration] ForKey created registration: kind={Kind}, key={Key}, modifiers={Modifiers}", registration.Kind, registration.Key, registration.Modifiers);
            return registration;
        }

        public static ImperativeRegistration ForMouse(
            MouseButton button,
            ModifierKeys modifiers,
            RoutedCommand command,
            UIElement target,
            object? parameter)
        {
            Log.Debug("[ImperativeRegistration] ForMouse called with button={Button}, modifiers={Modifiers}, command={Command}, parameter={Parameter}", button, modifiers, command, parameter);

            var registration = new ImperativeRegistration(
                ImperativeRegistrationKind.Mouse,
                default,
                button,
                modifiers,
                command,
                target,
                parameter);

            Log.Debug("[ImperativeRegistration] ForMouse created registration: kind={Kind}, button={Button}, modifiers={Modifiers}", registration.Kind, registration.Button, registration.Modifiers);
            return registration;
        }

        public bool Matches(Keys key, ModifierKeys modifiers)
        {
            var result = Kind == ImperativeRegistrationKind.Key &&
                         Key == key &&
                         Modifiers == modifiers;
            Log.Debug("[ImperativeRegistration] Matches(Keys) returning {Result} (kind={Kind}, key={Key}, modifiers={Modifiers})", result, Kind, key, modifiers);
            return result;
        }

        public bool Matches(MouseButton button, ModifierKeys modifiers)
        {
            var result = Kind == ImperativeRegistrationKind.Mouse &&
                         Button == button &&
                         Modifiers == modifiers;
            Log.Debug("[ImperativeRegistration] Matches(MouseButton) returning {Result} (kind={Kind}, button={Button}, modifiers={Modifiers})", result, Kind, button, modifiers);
            return result;
        }

        public bool TryGetTarget(out UIElement target)
        {
            var result = Target.TryGetTarget(out target!);
            Log.Debug("[ImperativeRegistration] TryGetTarget returning {Result}", result);
            return result;
        }
    }

    private enum ImperativeRegistrationKind
    {
        Key,
        Mouse
    }
}
