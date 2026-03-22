using System;
using System.Collections.Generic;
using System.Runtime.CompilerServices;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Style
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Style>();

    private static readonly ConditionalWeakTable<DependencyObject, StyleInstanceState> States = new();

    private readonly List<SetterBase> _setters = new();
    private readonly List<TriggerBase> _triggers = new();

    public Style(Type targetType)
    {
        Log.Debug("[Style] Constructor called with targetType={TargetType}", targetType.Name);
        TargetType = targetType;
    }

    public Type TargetType { get; }

    public Style? BasedOn { get; set; }

    public IList<SetterBase> Setters => _setters;

    public IList<TriggerBase> Triggers => _triggers;

    public void Apply(DependencyObject target)
    {
        Log.Debug("[Style] Apply called on target={TargetType}", target.GetType().Name);

        if (!TargetType.IsInstanceOfType(target))
        {
            var message = $"Style target type {TargetType.Name} does not match {target.GetType().Name}.";
            Log.Error("[Style] Apply failed: {Message}", message);
            throw new InvalidOperationException(message);
        }

        var state = States.GetValue(target, _ => new StyleInstanceState());
        Log.Debug("[Style] Apply got existing state for target, IsApplyingStyle={IsApplyingStyle}", state.IsApplyingStyle);

        if (state.IsApplyingStyle)
        {
            Log.Debug("[Style] Apply setting StyleReapplyPending=true (re-entrant guard)");
            state.StyleReapplyPending = true;
            return;
        }

        state.IsApplyingStyle = true;
        try
        {
            do
            {
                Log.Debug("[Style] Apply loop iteration, StyleReapplyPending={StyleReapplyPending}", state.StyleReapplyPending);
                state.StyleReapplyPending = false;
                state.ReapplyRequested = () => ApplyTriggers(target, state);

                ClearAppliedValues(target, state);
                DetachTriggers(target, state);
                AttachResourceScopeHandler(target, state);

                ApplySettersRecursive(target, state);
                var activeTriggers = new List<TriggerBase>();
                CollectTriggersRecursive(activeTriggers);
                CollectConditionProperties(activeTriggers, state.ConditionProperties);
                AttachTriggers(target, state, activeTriggers);
                Log.Debug("[Style] Apply attached {TriggerCount} triggers", activeTriggers.Count);

                if (!state.IsSubscribed)
                {
                    Log.Debug("[Style] Apply subscribing to DependencyPropertyChanged");
                    state.Handler = (_, args) =>
                    {
                        if (!state.ConditionProperties.Contains(args.Property))
                        {
                            return;
                        }

                        ApplyTriggers(target, state);
                    };

                    target.DependencyPropertyChanged += state.Handler;
                    state.IsSubscribed = true;
                }

                ApplyTriggers(target, state);
            }
            while (state.StyleReapplyPending);
            Log.Debug("[Style] Apply completed successfully");
        }
        finally
        {
            Log.Debug("[Style] Apply finally block, IsApplyingStyle=false");
            state.IsApplyingStyle = false;
        }
    }

    public void Detach(DependencyObject target)
    {
        Log.Debug("[Style] Detach called on target={TargetType}", target.GetType().Name);

        if (!States.TryGetValue(target, out var state))
        {
            Log.Debug("[Style] Detach early return: no state found for target");
            return;
        }

        Log.Debug("[Style] Detach found state, IsSubscribed={IsSubscribed}, Handler={HasHandler}",
            state.IsSubscribed, state.Handler != null);

        if (state.IsSubscribed && state.Handler != null)
        {
            Log.Debug("[Style] Detach unsubscribing from DependencyPropertyChanged");
            target.DependencyPropertyChanged -= state.Handler;
        }

        if (state.ResourceScopeHandler != null && target is FrameworkElement frameworkElement)
        {
            Log.Debug("[Style] Detach unsubscribing from ResourceScopeInvalidated");
            frameworkElement.ResourceScopeInvalidated -= state.ResourceScopeHandler;
        }

        DetachTriggers(target, state);
        ClearAppliedValues(target, state);
        States.Remove(target);
        Log.Information("[Style] Detach completed, removed state for target");
    }

    private void ApplySettersRecursive(DependencyObject target, StyleInstanceState state)
    {
        Log.Debug("[Style] ApplySettersRecursive called");

        BasedOn?.ApplySettersRecursive(target, state);
        Log.Debug("[Style] ApplySettersRecursive basedOn setters applied");

        foreach (var setterBase in _setters)
        {
            Log.Debug("[Style] ApplySettersRecursive processing setterBase of type={SetterType}", setterBase.GetType().Name);

            if (setterBase is Setter setter)
            {
                if (!string.IsNullOrWhiteSpace(setter.TargetName))
                {
                    Log.Debug("[Style] ApplySettersRecursive skipping setter with TargetName={TargetName}", setter.TargetName);
                    continue;
                }

                if (!ResourceReferenceResolver.TryResolve(target, setter.Property, setter.Value, out var resolvedValue))
                {
                    Log.Debug("[Style] ApplySettersRecursive skipping unresolved setter property={Property}", setter.Property.Name);
                    continue;
                }

                target.SetStyleValue(setter.Property, StyleValueCloneUtility.CloneForAssignment(resolvedValue));
                state.AppliedStyleProperties.Add(setter.Property);
                Log.Debug("[Style] ApplySettersRecursive set style value for property={Property}", setter.Property.Name);
                continue;
            }

            if (setterBase is EventSetter eventSetter && target is UIElement uiElement)
            {
                var routedEvent = EventTrigger.ResolveRoutedEvent(uiElement.GetType(), eventSetter.Event);
                if (routedEvent == null)
                {
                    var message = $"RoutedEvent '{eventSetter.Event}' could not be resolved on '{uiElement.GetType().Name}'.";
                    Log.Error("[Style] ApplySettersRecursive: {Message}", message);
                    throw new InvalidOperationException(message);
                }

                Log.Debug("[Style] ApplySettersRecursive wrapping EventSetter for event={EventName}", eventSetter.Event);
                var wrappedHandler = WrapEventSetterHandler(
                    eventSetter.Handler,
                    eventSetter.Event,
                    TargetType,
                    uiElement.GetType());
                uiElement.AddHandler(routedEvent, wrappedHandler, eventSetter.HandledEventsToo);
                state.AppliedEventHandlers.Add((uiElement, routedEvent, wrappedHandler));
                Log.Debug("[Style] ApplySettersRecursive attached event handler for {EventName}", eventSetter.Event);
            }
        }
    }

    private void ApplyTriggers(DependencyObject target, StyleInstanceState state)
    {
        Log.Debug("[Style] ApplyTriggers called");

        if (state.IsApplyingTriggers)
        {
            Log.Debug("[Style] ApplyTriggers re-entrant guard, setting ReapplyPending=true");
            state.ReapplyPending = true;
            return;
        }

        state.IsApplyingTriggers = true;
        try
        {
            do
            {
                Log.Debug("[Style] ApplyTriggers loop iteration, ReapplyPending={ReapplyPending}", state.ReapplyPending);
                state.ReapplyPending = false;

                var desiredValues = new Dictionary<DependencyProperty, object?>();
                var currentTriggerMatches = new Dictionary<TriggerBase, bool>();
                CollectTriggeredValues(target, state.AttachedTriggers, desiredValues, currentTriggerMatches);
                Log.Debug("[Style] ApplyTriggers collected {DesiredCount} desired values from {TriggerCount} triggers",
                    desiredValues.Count, currentTriggerMatches.Count);

                foreach (var pair in state.ActiveTriggerValues)
                {
                    if (!desiredValues.ContainsKey(pair.Key))
                    {
                        Log.Debug("[Style] ApplyTriggers clearing trigger value for property={Property}", pair.Key.Name);
                        target.ClearStyleTriggerValue(pair.Key);
                    }
                }

                foreach (var desired in desiredValues)
                {
                    if (state.ActiveTriggerValues.TryGetValue(desired.Key, out var activeValue) &&
                        Equals(activeValue, desired.Value))
                    {
                        Log.Debug("[Style] ApplyTriggers skipping unchanged trigger value for property={Property}", desired.Key.Name);
                        continue;
                    }

                    Log.Debug("[Style] ApplyTriggers setting trigger value for property={Property}", desired.Key.Name);
                    target.SetStyleTriggerValue(desired.Key, StyleValueCloneUtility.CloneForAssignment(desired.Value));
                }

                state.ActiveTriggerValues.Clear();
                foreach (var desired in desiredValues)
                {
                    state.ActiveTriggerValues[desired.Key] = desired.Value;
                }

                ApplyTriggerActions(target, state, currentTriggerMatches);
            }
            while (state.ReapplyPending);
            Log.Debug("[Style] ApplyTriggers completed successfully");
        }
        finally
        {
            Log.Debug("[Style] ApplyTriggers finally block, IsApplyingTriggers=false");
            state.IsApplyingTriggers = false;
        }
    }

    private static void CollectTriggeredValues(
        DependencyObject target,
        IEnumerable<TriggerBase> triggers,
        IDictionary<DependencyProperty, object?> accumulator,
        IDictionary<TriggerBase, bool> triggerMatches)
    {
        Log.Debug("[Style] CollectTriggeredValues called with {TriggerCount} triggers", System.Linq.Enumerable.Count(triggers));

        foreach (var trigger in triggers)
        {
            var isMatch = trigger.IsMatch(target);
            triggerMatches[trigger] = isMatch;
            Log.Debug("[Style] CollectTriggeredValues trigger {TriggerType} isMatch={IsMatch}", trigger.GetType().Name, isMatch);

            if (!isMatch)
            {
                continue;
            }

            foreach (var setter in trigger.Setters)
            {
                if (!string.IsNullOrWhiteSpace(setter.TargetName))
                {
                    Log.Debug("[Style] CollectTriggeredValues skipping setter with TargetName={TargetName}", setter.TargetName);
                    continue;
                }

                if (!ResourceReferenceResolver.TryResolve(target, setter.Property, setter.Value, out var resolvedValue))
                {
                    Log.Debug("[Style] CollectTriggeredValues skipping unresolved setter property={Property}", setter.Property.Name);
                    continue;
                }

                accumulator[setter.Property] = resolvedValue;
                Log.Debug("[Style] CollectTriggeredValues accumulated value for property={Property}", setter.Property.Name);
            }
        }
    }

    private static void AttachResourceScopeHandler(DependencyObject target, StyleInstanceState state)
    {
        Log.Debug("[Style] AttachResourceScopeHandler called");

        if (target is not FrameworkElement frameworkElement)
        {
            Log.Debug("[Style] AttachResourceScopeHandler early return: target is not FrameworkElement");
            return;
        }

        if (state.ResourceScopeHandler != null)
        {
            Log.Debug("[Style] AttachResourceScopeHandler removing existing handler");
            frameworkElement.ResourceScopeInvalidated -= state.ResourceScopeHandler;
        }

        state.ResourceScopeHandler = (_, _) =>
        {
            Log.Debug("[Style] ResourceScopeHandler invoked, IsApplyingStyle={IsApplyingStyle}", state.IsApplyingStyle);
            if (state.IsApplyingStyle)
            {
                Log.Debug("[Style] ResourceScopeHandler setting StyleReapplyPending=true");
                state.StyleReapplyPending = true;
                return;
            }

            if (target.GetValue(FrameworkElement.StyleProperty) is Style style)
            {
                Log.Debug("[Style] ResourceScopeHandler re-applying style");
                style.Apply(target);
            }
        };

        frameworkElement.ResourceScopeInvalidated += state.ResourceScopeHandler;
        Log.Information("[Style] AttachResourceScopeHandler attached handler for FrameworkElement");
    }

    private static void ApplyTriggerActions(
        DependencyObject target,
        StyleInstanceState state,
        IDictionary<TriggerBase, bool> currentTriggerMatches)
    {
        Log.Debug("[Style] ApplyTriggerActions called with {MatchCount} trigger matches", currentTriggerMatches.Count);

        foreach (var pair in currentTriggerMatches)
        {
            var trigger = pair.Key;
            var isMatch = pair.Value;
            var wasMatch = state.ActiveTriggerMatches.TryGetValue(trigger, out var previousMatch) && previousMatch;

            Log.Debug("[Style] ApplyTriggerActions trigger {TriggerType} wasMatch={WasMatch}, isMatch={IsMatch}",
                trigger.GetType().Name, wasMatch, isMatch);

            if (!wasMatch && isMatch)
            {
                Log.Information("[Style] ApplyTriggerActions triggering enter actions for {TriggerType}", trigger.GetType().Name);
                InvokeActions(trigger.EnterActions, target);
            }
            else if (wasMatch && !isMatch)
            {
                Log.Information("[Style] ApplyTriggerActions triggering exit actions for {TriggerType}", trigger.GetType().Name);
                InvokeActions(trigger.ExitActions, target);
            }
        }

        state.ActiveTriggerMatches.Clear();
        foreach (var pair in currentTriggerMatches)
        {
            state.ActiveTriggerMatches[pair.Key] = pair.Value;
        }
    }

    private static void InvokeActions(IEnumerable<TriggerAction> actions, DependencyObject target)
    {
        Log.Debug("[Style] InvokeActions called with {ActionCount} actions", System.Linq.Enumerable.Count(actions));

        var scope = target as FrameworkElement;
        var context = new TriggerActionContext(
            target,
            scope,
            name =>
            {
                if (scope == null || string.IsNullOrWhiteSpace(name))
                {
                    Log.Debug("[Style] InvokeActions name lookup early return: scope={Scope}, name={Name}", scope != null, name);
                    return null;
                }

                var result = NameScopeService.FindName(scope, name) ?? scope.FindName(name);
                Log.Debug("[Style] InvokeActions name lookup result={Result} for name={Name}", result != null, name);
                return result;
            });

        foreach (var action in actions)
        {
            Log.Debug("[Style] InvokeActions invoking action of type={ActionType}", action.GetType().Name);
            action.Invoke(context);
        }
    }

    private void CollectTriggersRecursive(ICollection<TriggerBase> accumulator)
    {
        Log.Debug("[Style] CollectTriggersRecursive called");

        BasedOn?.CollectTriggersRecursive(accumulator);
        Log.Debug("[Style] CollectTriggersRecursive basedOn triggers collected, accumulator count={Count}", accumulator.Count);

        foreach (var trigger in _triggers)
        {
            accumulator.Add(trigger);
        }

        Log.Debug("[Style] CollectTriggersRecursive completed, total accumulator count={Count}", accumulator.Count);
    }

    private static void CollectConditionProperties(IEnumerable<TriggerBase> triggers, ISet<DependencyProperty> conditionProperties)
    {
        Log.Debug("[Style] CollectConditionProperties called");

        conditionProperties.Clear();
        foreach (var trigger in triggers)
        {
            trigger.CollectConditionProperties(conditionProperties);
        }

        Log.Debug("[Style] CollectConditionProperties completed, conditionProperties count={Count}", conditionProperties.Count);
    }

    private static void AttachTriggers(DependencyObject target, StyleInstanceState state, IReadOnlyList<TriggerBase> triggers)
    {
        Log.Debug("[Style] AttachTriggers called with {TriggerCount} triggers", triggers.Count);

        foreach (var trigger in triggers)
        {
            trigger.Attach(target, () => state.ReapplyRequested?.Invoke());
            state.AttachedTriggers.Add(trigger);
            Log.Debug("[Style] AttachTriggers attached trigger of type={TriggerType}", trigger.GetType().Name);
        }

        Log.Information("[Style] AttachTriggers completed, attached {Count} triggers", state.AttachedTriggers.Count);
    }

    private static void DetachTriggers(DependencyObject target, StyleInstanceState state)
    {
        Log.Debug("[Style] DetachTriggers called, AttachedTriggers count={Count}", state.AttachedTriggers.Count);

        foreach (var trigger in state.AttachedTriggers)
        {
            trigger.Detach(target);
            Log.Debug("[Style] DetachTriggers detached trigger of type={TriggerType}", trigger.GetType().Name);
        }

        state.AttachedTriggers.Clear();
        Log.Debug("[Style] DetachTriggers completed, cleared all triggers");
    }

    private static void ClearAppliedValues(DependencyObject target, StyleInstanceState state)
    {
        Log.Debug("[Style] ClearAppliedValues called");

        foreach (var property in state.ActiveTriggerValues.Keys)
        {
            target.ClearStyleTriggerValue(property);
            Log.Debug("[Style] ClearAppliedValues cleared trigger value for property={Property}", property.Name);
        }

        foreach (var property in state.AppliedStyleProperties)
        {
            target.ClearStyleValue(property);
            Log.Debug("[Style] ClearAppliedValues cleared style value for property={Property}", property.Name);
        }

        foreach (var appliedHandler in state.AppliedEventHandlers)
        {
            appliedHandler.Element.RemoveHandler(appliedHandler.RoutedEvent, appliedHandler.Handler);
            Log.Debug("[Style] ClearAppliedValues removed handler for event={EventName}", appliedHandler.RoutedEvent.Name);
        }

        state.ActiveTriggerValues.Clear();
        state.ActiveTriggerMatches.Clear();
        state.AppliedStyleProperties.Clear();
        state.AppliedEventHandlers.Clear();
        state.ConditionProperties.Clear();
        Log.Debug("[Style] ClearAppliedValues completed, cleared all state collections");
    }

    private static EventHandler<RoutedEventArgs> WrapEventSetterHandler(
        Delegate handler,
        string eventName,
        Type styleTargetType,
        Type runtimeTargetType)
    {
        Log.Debug("[Style] WrapEventSetterHandler called for event={EventName}, styleTarget={StyleTarget}, runtimeTarget={RuntimeTarget}",
            eventName, styleTargetType.Name, runtimeTargetType.Name);

        if (handler is EventHandler<RoutedEventArgs> routedHandler)
        {
            Log.Debug("[Style] WrapEventSetterHandler returning routedHandler directly");
            return routedHandler;
        }

        var parameters = handler.Method.GetParameters();
        Log.Debug("[Style] WrapEventSetterHandler handler has {ParamCount} parameters", parameters.Length);

        if (parameters.Length == 0)
        {
            Log.Debug("[Style] WrapEventSetterHandler creating 0-parameter wrapper");
            return (_, _) => handler.DynamicInvoke();
        }

        if (parameters.Length == 1)
        {
            var parameterType = parameters[0].ParameterType;
            Log.Debug("[Style] WrapEventSetterHandler creating 1-parameter wrapper, paramType={ParamType}", parameterType.Name);
            return (sender, args) =>
            {
                try
                {
                    var value = ResolveEventSetterArgument(parameterType, sender, args, preferSender: false);
                    handler.DynamicInvoke(value);
                }
                catch (InvalidOperationException ex)
                {
                    Log.Error(ex, "[Style] WrapEventSetterHandler 1-param wrapper failed");
                    throw CreateEventSetterHandlerContextException(ex, handler, eventName, styleTargetType, runtimeTargetType);
                }
            };
        }

        if (parameters.Length == 2)
        {
            var firstType = parameters[0].ParameterType;
            var secondType = parameters[1].ParameterType;
            Log.Debug("[Style] WrapEventSetterHandler creating 2-parameter wrapper, firstType={FirstType}, secondType={SecondType}",
                firstType.Name, secondType.Name);
            return (sender, args) =>
            {
                try
                {
                    var first = ResolveEventSetterArgument(firstType, sender, args, preferSender: true);
                    var second = ResolveEventSetterArgument(secondType, sender, args, preferSender: false);
                    handler.DynamicInvoke(first, second);
                }
                catch (InvalidOperationException ex)
                {
                    Log.Error(ex, "[Style] WrapEventSetterHandler 2-param wrapper failed");
                    throw CreateEventSetterHandlerContextException(ex, handler, eventName, styleTargetType, runtimeTargetType);
                }
            };
        }

        var message = $"EventSetter handler '{handler.Method.Name}' is not supported. Expected 0, 1, or 2 parameters.";
        Log.Error("[Style] WrapEventSetterHandler: {Message}", message);
        throw new InvalidOperationException(message);
    }

    private static object? ResolveEventSetterArgument(Type parameterType, object? sender, RoutedEventArgs args, bool preferSender)
    {
        Log.Debug("[Style] ResolveEventSetterArgument called with paramType={ParamType}, preferSender={PreferSender}", parameterType.Name, preferSender);

        if (preferSender)
        {
            if (sender == null)
            {
                if (!parameterType.IsValueType)
                {
                    Log.Debug("[Style] ResolveEventSetterArgument returning null for nullable sender");
                    return null;
                }
            }
            else if (parameterType.IsAssignableFrom(sender.GetType()))
            {
                Log.Debug("[Style] ResolveEventSetterArgument returning sender");
                return sender;
            }

            if (parameterType.IsAssignableFrom(args.GetType()))
            {
                Log.Debug("[Style] ResolveEventSetterArgument returning args");
                return args;
            }
        }
        else
        {
            if (parameterType.IsAssignableFrom(args.GetType()))
            {
                Log.Debug("[Style] ResolveEventSetterArgument returning args");
                return args;
            }

            if (sender == null)
            {
                if (!parameterType.IsValueType)
                {
                    Log.Debug("[Style] ResolveEventSetterArgument returning null for nullable sender");
                    return null;
                }
            }
            else if (parameterType.IsAssignableFrom(sender.GetType()))
            {
                Log.Debug("[Style] ResolveEventSetterArgument returning sender");
                return sender;
            }
        }

        var message = $"EventSetter handler parameter type '{parameterType.Name}' is not compatible with sender/args.";
        Log.Error("[Style] ResolveEventSetterArgument: {Message}", message);
        throw new InvalidOperationException(message);
    }

    private static InvalidOperationException CreateEventSetterHandlerContextException(
        InvalidOperationException inner,
        Delegate handler,
        string eventName,
        Type styleTargetType,
        Type runtimeTargetType)
    {
        Log.Error(inner, "[Style] CreateEventSetterHandlerContextException for handler={HandlerType}.{HandlerMethod}",
            handler.Method.DeclaringType?.Name, handler.Method.Name);
        return new InvalidOperationException(
            $"EventSetter handler invocation failed for Style.TargetType '{styleTargetType.Name}', runtime target '{runtimeTargetType.Name}', event '{eventName}', handler '{handler.Method.DeclaringType?.Name}.{handler.Method.Name}'.",
            inner);
    }

    private sealed class StyleInstanceState
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(StyleInstanceState));

        public bool IsSubscribed;
        public bool IsApplyingTriggers;
        public bool IsApplyingStyle;
        public bool ReapplyPending;
        public bool StyleReapplyPending;

        public EventHandler<DependencyPropertyChangedEventArgs>? Handler;
        public EventHandler? ResourceScopeHandler;
        public Action? ReapplyRequested;

        public HashSet<DependencyProperty> AppliedStyleProperties { get; } = new();

        public HashSet<DependencyProperty> ConditionProperties { get; } = new();

        public Dictionary<DependencyProperty, object?> ActiveTriggerValues { get; } = new();

        public Dictionary<TriggerBase, bool> ActiveTriggerMatches { get; } = new();

        public List<TriggerBase> AttachedTriggers { get; } = new();

        public List<(UIElement Element, RoutedEvent RoutedEvent, EventHandler<RoutedEventArgs> Handler)> AppliedEventHandlers { get; } = new();
    }
}
