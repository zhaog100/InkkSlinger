using System;
using System.Threading;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class Condition
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Condition>();

    private static int _propertyId;
    private DependencyProperty? _observedValueProperty;

    public DependencyProperty? Property { get; set; }

    public Binding? Binding { get; set; }

    public object? Value { get; set; }

    internal void ValidateForMultiTrigger(int index)
    {
        Log.Debug("[Condition] ValidateForMultiTrigger called with index={Index}", index);
        if (Property == null || Binding != null)
        {
            Log.Warning("[Condition] MultiTrigger validation failed at index={Index}: Property={Property}, Binding={Binding}", index, Property, Binding);
            throw new InvalidOperationException(
                $"MultiTrigger condition at index {index} requires Property and forbids Binding.");
        }
        Log.Debug("[Condition] ValidateForMultiTrigger passed for index={Index}", index);
    }

    internal void ValidateForMultiDataTrigger(int index)
    {
        Log.Debug("[Condition] ValidateForMultiDataTrigger called with index={Index}", index);
        if (Binding == null || Property != null)
        {
            Log.Warning("[Condition] MultiDataTrigger validation failed at index={Index}: Binding={Binding}, Property={Property}", index, Binding, Property);
            throw new InvalidOperationException(
                $"MultiDataTrigger condition at index {index} requires Binding and forbids Property.");
        }
        Log.Debug("[Condition] ValidateForMultiDataTrigger passed for index={Index}", index);
    }

    internal DependencyProperty GetOrCreateObservedValueProperty()
    {
        Log.Debug("[Condition] GetOrCreateObservedValueProperty called");
        if (_observedValueProperty != null)
        {
            Log.Debug("[Condition] GetOrCreateObservedValueProperty early return: _observedValueProperty already exists");
            return _observedValueProperty;
        }

        var newPropertyId = Interlocked.Increment(ref _propertyId);
        Log.Information("[Condition] Registering new ConditionObservedValue property with id={PropertyId}", newPropertyId);
        _observedValueProperty = DependencyProperty.RegisterAttached(
            "ConditionObservedValue_" + newPropertyId,
            typeof(object),
            typeof(Condition),
            new FrameworkPropertyMetadata(null));
        Log.Debug("[Condition] GetOrCreateObservedValueProperty created property={PropertyName}", _observedValueProperty.Name);
        return _observedValueProperty;
    }

    internal static Binding CloneBinding(Binding source)
    {
        Log.Debug("[Condition] CloneBinding called with source={SourcePath}", source?.Path);
        var cloned = new Binding
        {
            Path = source.Path,
            Source = source.Source,
            ElementName = source.ElementName,
            RelativeSourceMode = source.RelativeSourceMode,
            RelativeSourceAncestorType = source.RelativeSourceAncestorType,
            RelativeSourceAncestorLevel = source.RelativeSourceAncestorLevel,
            Mode = source.Mode,
            UpdateSourceTrigger = source.UpdateSourceTrigger,
            FallbackValue = source.FallbackValue,
            TargetNullValue = source.TargetNullValue
        };
        Log.Information("[Condition] CloneBinding completed, cloned path={ClonedPath}", cloned.Path);
        return cloned;
    }
}
