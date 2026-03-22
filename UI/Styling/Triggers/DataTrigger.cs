using System;
using System.Collections.Generic;
using System.Threading;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class DataTrigger : TriggerBase
{
    private static readonly object SyncRoot = new();
    private static int _propertyId;
    private static readonly Dictionary<DependencyObject, TriggerState> States = new();
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataTrigger>();

    private readonly DependencyProperty _observedValueProperty;

    public DataTrigger(Binding binding, object? value)
    {
        Log.Debug("[DataTrigger] Constructor entry with binding={BindingHasValue}, value={Value}", binding != null, value);
        Binding = binding ?? throw new ArgumentNullException(nameof(binding));
        Value = value;
        _observedValueProperty = DependencyProperty.RegisterAttached(
            "DataTriggerObservedValue_" + Interlocked.Increment(ref _propertyId),
            typeof(object),
            typeof(DataTrigger),
            new FrameworkPropertyMetadata(null));
        Log.Information("[DataTrigger] DataTrigger created with observedPropertyId={PropertyId}", _propertyId);
    }

    public Binding Binding { get; }

    public object? Value { get; }

    public override bool IsMatch(DependencyObject target)
    {
        Log.Debug("[DataTrigger] IsMatch entry with target={Target}", target);
        var observedValue = target.GetValue(_observedValueProperty);
        var isMatch = Equals(observedValue, Value);
        Log.Debug("[DataTrigger] IsMatch exit with isMatch={IsMatch}, observedValue={ObservedValue}, expectedValue={ExpectedValue}", isMatch, observedValue, Value);
        return isMatch;
    }

    public override void Attach(DependencyObject target, Action invalidate)
    {
        Log.Debug("[DataTrigger] Attach entry with target={Target}", target);
        lock (SyncRoot)
        {
            Log.Debug("[DataTrigger] Attach locked SyncRoot for target={Target}", target);
            if (States.TryGetValue(target, out var existing))
            {
                Log.Debug("[DataTrigger] Attach found existing state for target={Target}", target);
                if (existing.Handler != null)
                {
                    Log.Debug("[DataTrigger] Attach removing existing handler for target={Target}", target);
                    target.DependencyPropertyChanged -= existing.Handler;
                }

                Log.Debug("[DataTrigger] Attach clearing existing binding and value for target={Target}", target);
                BindingOperations.ClearBinding(target, _observedValueProperty);
                target.ClearValue(_observedValueProperty);
            }

            Log.Debug("[DataTrigger] Attach cloning binding with original mode={OriginalMode}", Binding.Mode);
            var binding = Condition.CloneBinding(Binding);
            binding.Mode = BindingMode.OneWay;
            binding.UpdateSourceTrigger = UpdateSourceTrigger.Explicit;
            Log.Debug("[DataTrigger] Attach binding configured as OneWay/Explicit for target={Target}", target);

            EventHandler<DependencyPropertyChangedEventArgs>? handler = (_, args) =>
            {
                Log.Debug("[DataTrigger] Attach handler invoked with property={Property}", args.Property);
                if (ReferenceEquals(args.Property, _observedValueProperty))
                {
                    Log.Debug("[DataTrigger] Attach handler matching property, calling invalidate");
                    invalidate();
                }
            };

            Log.Debug("[DataTrigger] Attach subscribing handler to target={Target}", target);
            target.DependencyPropertyChanged += handler;
            Log.Debug("[DataTrigger] Attach setting binding on target={Target}", target);
            BindingOperations.SetBinding(target, _observedValueProperty, binding);

            Log.Debug("[DataTrigger] Attach storing TriggerState for target={Target}", target);
            States[target] = new TriggerState(handler);
            Log.Information("[DataTrigger] Attach completed for target={Target}, totalStates={StateCount}", target, States.Count);
        }
    }

    public override void Detach(DependencyObject target)
    {
        Log.Debug("[DataTrigger] Detach entry with target={Target}", target);
        lock (SyncRoot)
        {
            Log.Debug("[DataTrigger] Detach locked SyncRoot for target={Target}", target);
            if (!States.TryGetValue(target, out var state))
            {
                Log.Warning("[DataTrigger] Detach no state found for target={Target}, clearing binding and value", target);
                BindingOperations.ClearBinding(target, _observedValueProperty);
                target.ClearValue(_observedValueProperty);
                Log.Debug("[DataTrigger] Detach early exit - no state found for target={Target}", target);
                return;
            }

            if (state.Handler != null)
            {
                Log.Debug("[DataTrigger] Detach removing handler from target={Target}", target);
                target.DependencyPropertyChanged -= state.Handler;
            }

            Log.Debug("[DataTrigger] Detach clearing binding and value for target={Target}", target);
            BindingOperations.ClearBinding(target, _observedValueProperty);
            target.ClearValue(_observedValueProperty);
            Log.Debug("[DataTrigger] Detach removing target from States dictionary, count before={Count}", States.Count);
            States.Remove(target);
            Log.Information("[DataTrigger] Detach completed for target={Target}, remainingStates={RemainingStates}", target, States.Count);
        }
    }

    private sealed class TriggerState
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor<TriggerState>();

        public TriggerState(EventHandler<DependencyPropertyChangedEventArgs>? handler)
        {
            Log.Debug("[DataTrigger] TriggerState constructor with handler={HasHandler}", handler != null);
            Handler = handler;
        }

        public EventHandler<DependencyPropertyChangedEventArgs>? Handler { get; }
    }
}
