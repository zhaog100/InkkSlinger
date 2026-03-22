using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class MultiDataTrigger : TriggerBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MultiDataTrigger>();

    private static readonly object SyncRoot = new();
    private static readonly Dictionary<DependencyObject, TriggerState> States = new();
    private readonly List<Condition> _conditions = new();

    public IList<Condition> Conditions => _conditions;

    public override bool IsMatch(DependencyObject target)
    {
        Log.Debug("[MultiDataTrigger] IsMatch called with target={Target}", target);
        ValidateConditions();

        if (_conditions.Count == 0)
        {
            Log.Debug("[MultiDataTrigger] IsMatch early return: no conditions configured");
            return false;
        }

        for (var i = 0; i < _conditions.Count; i++)
        {
            var condition = _conditions[i];
            Log.Debug("[MultiDataTrigger] IsMatch checking condition index={Index}, condition={Condition}", i, condition);
            var observedProperty = condition.GetOrCreateObservedValueProperty();
            var currentValue = target.GetValue(observedProperty);
            Log.Debug("[MultiDataTrigger] IsMatch condition index={Index}: currentValue={CurrentValue}, expectedValue={ExpectedValue}", i, currentValue, condition.Value);
            if (!Equals(currentValue, condition.Value))
            {
                Log.Debug("[MultiDataTrigger] IsMatch returning false at condition index={Index}: value mismatch", i);
                return false;
            }
        }

        Log.Information("[MultiDataTrigger] IsMatch returning true: all {Count} conditions matched", _conditions.Count);
        return true;
    }

    public override void Attach(DependencyObject target, Action invalidate)
    {
        Log.Debug("[MultiDataTrigger] Attach called with target={Target}", target);
        ValidateConditions();

        lock (SyncRoot)
        {
            Log.Debug("[MultiDataTrigger] Attach acquired lock for target={Target}", target);
            if (States.TryGetValue(target, out var existing))
            {
                Log.Information("[MultiDataTrigger] Attach detaching existing state for target={Target}", target);
                DetachInternal(target, existing);
                States.Remove(target);
                Log.Debug("[MultiDataTrigger] Attach removed existing state from States dictionary for target={Target}", target);
            }

            var state = new TriggerState();
            Log.Debug("[MultiDataTrigger] Attach created new TriggerState for target={Target}, conditions count={ConditionCount}", target, _conditions.Count);
            for (var i = 0; i < _conditions.Count; i++)
            {
                var condition = _conditions[i];
                Log.Debug("[MultiDataTrigger] Attach processing condition index={Index}", i);

                var observedProperty = condition.GetOrCreateObservedValueProperty();
                Log.Debug("[MultiDataTrigger] Attach condition index={Index}: observedProperty={ObservedProperty}", i, observedProperty?.Name);
                var binding = Condition.CloneBinding(condition.Binding!);
                binding.Mode = BindingMode.OneWay;
                binding.UpdateSourceTrigger = UpdateSourceTrigger.Explicit;
                Log.Debug("[MultiDataTrigger] Attach condition index={Index}: binding cloned with mode=OneWay, updateTrigger=Explicit", i);

                EventHandler<DependencyPropertyChangedEventArgs>? handler = (_, args) =>
                {
                    Log.Debug("[MultiDataTrigger] Attach property changed handler invoked for property={Property}", args.Property?.Name);
                    if (ReferenceEquals(args.Property, observedProperty))
                    {
                        Log.Debug("[MultiDataTrigger] Attach invoking invalidate callback for target={Target}, property={Property}", target, observedProperty?.Name);
                        invalidate();
                    }
                };

                target.DependencyPropertyChanged += handler;
                Log.Debug("[MultiDataTrigger] Attach subscribed to DependencyPropertyChanged for target={Target}, property={Property}", target, observedProperty?.Name);
                BindingOperations.SetBinding(target, observedProperty, binding);
                state.Entries.Add(new TriggerConditionEntry(observedProperty, handler));
                Log.Debug("[MultiDataTrigger] Attach condition index={Index} attached and added to state entries", i);
            }

            States[target] = state;
            Log.Information("[MultiDataTrigger] Attach completed: target={Target} now has {EntryCount} trigger entries", target, state.Entries.Count);
        }
    }

    private void ValidateConditions()
    {
        Log.Debug("[MultiDataTrigger] ValidateConditions called with _conditions.Count={Count}", _conditions.Count);
        if (_conditions.Count == 0)
        {
            Log.Error("[MultiDataTrigger] ValidateConditions throwing InvalidOperationException: no conditions configured");
            throw new InvalidOperationException("MultiDataTrigger requires at least one Condition.");
        }

        for (var i = 0; i < _conditions.Count; i++)
        {
            Log.Debug("[MultiDataTrigger] ValidateConditions validating condition at index={Index}", i);
            _conditions[i].ValidateForMultiDataTrigger(i);
        }
        Log.Debug("[MultiDataTrigger] ValidateConditions passed for all {Count} conditions", _conditions.Count);
    }

    public override void Detach(DependencyObject target)
    {
        Log.Debug("[MultiDataTrigger] Detach called with target={Target}", target);
        lock (SyncRoot)
        {
            Log.Debug("[MultiDataTrigger] Detach acquired lock for target={Target}", target);
            if (!States.TryGetValue(target, out var state))
            {
                Log.Warning("[MultiDataTrigger] Detach: target={Target} not found in States, clearing bindings directly", target);
                for (var i = 0; i < _conditions.Count; i++)
                {
                    var observedProperty = _conditions[i].GetOrCreateObservedValueProperty();
                    Log.Debug("[MultiDataTrigger] Detach clearing binding for target={Target}, property={Property}", target, observedProperty?.Name);
                    BindingOperations.ClearBinding(target, observedProperty);
                    target.ClearValue(observedProperty);
                }

                Log.Debug("[MultiDataTrigger] Detach early return: target={Target} not in States dictionary", target);
                return;
            }

            Log.Information("[MultiDataTrigger] Detach: found state for target={Target} with {EntryCount} entries, removing", target, state.Entries.Count);
            DetachInternal(target, state);
            States.Remove(target);
            Log.Information("[MultiDataTrigger] Detach completed: target={Target} removed from States", target);
        }
    }

    private static void DetachInternal(DependencyObject target, TriggerState state)
    {
        Log.Debug("[MultiDataTrigger] DetachInternal called with target={Target}, entryCount={EntryCount}", target, state.Entries.Count);
        for (var i = 0; i < state.Entries.Count; i++)
        {
            var entry = state.Entries[i];
            Log.Debug("[MultiDataTrigger] DetachInternal processing entry index={Index}, property={Property}", i, entry.ObservedProperty?.Name);
            if (entry.Handler != null)
            {
                Log.Debug("[MultiDataTrigger] DetachInternal unsubscribing from DependencyPropertyChanged for property={Property}", entry.ObservedProperty?.Name);
                target.DependencyPropertyChanged -= entry.Handler;
            }
            else
            {
                Log.Debug("[MultiDataTrigger] DetachInternal entry index={Index}: Handler is null, skipping unsubscribe", i);
            }

            Log.Debug("[MultiDataTrigger] DetachInternal clearing binding for property={Property}", entry.ObservedProperty?.Name);
            BindingOperations.ClearBinding(target, entry.ObservedProperty);
            target.ClearValue(entry.ObservedProperty);
        }
        Log.Debug("[MultiDataTrigger] DetachInternal completed for target={Target}", target);
    }

    private sealed class TriggerState
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<TriggerState>();

        public List<TriggerConditionEntry> Entries { get; } = new();
    }

    private readonly struct TriggerConditionEntry
    {
        public TriggerConditionEntry(
            DependencyProperty observedProperty,
            EventHandler<DependencyPropertyChangedEventArgs>? handler)
        {
            ObservedProperty = observedProperty;
            Handler = handler;
        }

        public DependencyProperty ObservedProperty { get; }

        public EventHandler<DependencyPropertyChangedEventArgs>? Handler { get; }
    }
}
