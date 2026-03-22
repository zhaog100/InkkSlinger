using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class BindingBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<BindingBase>();

    private BindingMode _mode = BindingMode.Default;
    public BindingMode Mode
    {
        get
        {
            var mode = _mode;
            Log.Debug("[BindingBase] Mode getter called, returning mode={Mode}", mode);
            return mode;
        }
        set
        {
            var previousMode = _mode;
            Log.Debug("[BindingBase] Mode setter called with value={Mode}, previous={PreviousMode}", value, previousMode);
            _mode = value;
        }
    }

    private UpdateSourceTrigger _updateSourceTrigger = UpdateSourceTrigger.Default;
    public UpdateSourceTrigger UpdateSourceTrigger
    {
        get
        {
            var trigger = _updateSourceTrigger;
            Log.Debug("[BindingBase] UpdateSourceTrigger getter called, returning trigger={UpdateSourceTrigger}", trigger);
            return trigger;
        }
        set
        {
            var previousTrigger = _updateSourceTrigger;
            Log.Debug("[BindingBase] UpdateSourceTrigger setter called with value={UpdateSourceTrigger}, previous={PreviousTrigger}", value, previousTrigger);
            _updateSourceTrigger = value;
        }
    }

    private object? _fallbackValue;
    public object? FallbackValue
    {
        get
        {
            var fallbackValue = _fallbackValue;
            Log.Debug("[BindingBase] FallbackValue getter called, returning fallbackValue={FallbackValue}", fallbackValue);
            return fallbackValue;
        }
        set
        {
            var previousFallbackValue = _fallbackValue;
            Log.Debug("[BindingBase] FallbackValue setter called with value={FallbackValue}, previous={PreviousFallbackValue}", value, previousFallbackValue);
            _fallbackValue = value;
        }
    }

    private object? _targetNullValue;
    public object? TargetNullValue
    {
        get
        {
            var targetNullValue = _targetNullValue;
            Log.Debug("[BindingBase] TargetNullValue getter called, returning targetNullValue={TargetNullValue}", targetNullValue);
            return targetNullValue;
        }
        set
        {
            var previousTargetNullValue = _targetNullValue;
            Log.Debug("[BindingBase] TargetNullValue setter called with value={TargetNullValue}, previous={PreviousTargetNullValue}", value, previousTargetNullValue);
            _targetNullValue = value;
        }
    }
}
