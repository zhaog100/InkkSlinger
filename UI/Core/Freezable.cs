using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class Freezable
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Freezable>();

    private bool _isFrozen;

    internal event Action? Changed;

    public bool IsFrozen => _isFrozen;

    public bool CanFreeze => FreezeCore(isChecking: true);

    public void Freeze()
    {
        Log.Debug("[Freezable] Freeze entry");
        if (_isFrozen)
        {
            Log.Debug("[Freezable] Freeze early return - already frozen, isFrozen={IsFrozen}", _isFrozen);
            return;
        }

        Log.Debug("[Freezable] FreezeCore check starting, isChecking=true");
        if (!FreezeCore(isChecking: true))
        {
            Log.Warning("[Freezable] Freeze failed - FreezeCore returned false for type {TypeName}", GetType().Name);
            throw new InvalidOperationException($"{GetType().Name} cannot be frozen.");
        }

        Log.Debug("[Freezable] FreezeCore check passed, performing actual freeze with isChecking=false");
        _ = FreezeCore(isChecking: false);
        _isFrozen = true;
        Log.Information("[Freezable] Successfully frozen type {TypeName}", GetType().Name);
    }

    public Freezable Clone()
    {
        Log.Debug("[Freezable] Clone entry");
        var clone = CreateInstanceCore();
        Log.Debug("[Freezable] Clone created instance via CreateInstanceCore, cloneType={CloneType}", clone.GetType().Name);
        clone.CloneCore(this);
        clone._isFrozen = false;
        Log.Information("[Freezable] Clone completed, clone._isFrozen={CloneIsFrozen}, sourceType={SourceType}", clone._isFrozen, GetType().Name);
        return clone;
    }

    public Freezable CloneCurrentValue()
    {
        Log.Debug("[Freezable] CloneCurrentValue entry");
        var clone = CreateInstanceCore();
        Log.Debug("[Freezable] CloneCurrentValue created instance via CreateInstanceCore, cloneType={CloneType}", clone.GetType().Name);
        clone.CloneCurrentValueCore(this);
        clone._isFrozen = false;
        Log.Information("[Freezable] CloneCurrentValue completed, clone._isFrozen={CloneIsFrozen}, sourceType={SourceType}", clone._isFrozen, GetType().Name);
        return clone;
    }

    protected void ReadPreamble()
    {
        Log.Debug("[Freezable] ReadPreamble entry");
    }

    protected void WritePreamble()
    {
        Log.Debug("[Freezable] WritePreamble entry");
        if (_isFrozen)
        {
            Log.Warning("[Freezable] WritePreamble - Cannot modify frozen {TypeName}", GetType().Name);
            throw new InvalidOperationException($"Cannot modify frozen {GetType().Name}.");
        }
    }

    protected void WritePostscript()
    {
        Log.Debug("[Freezable] WritePostscript entry");
        OnChanged();
        Log.Debug("[Freezable] WritePostscript completed, OnChanged invoked");
    }

    protected virtual void OnChanged()
    {
        Log.Debug("[Freezable] OnChanged entry, Changed handler count={ChangedHandlerCount}", Changed?.GetInvocationList().Length ?? 0);
        Changed?.Invoke();
    }

    protected abstract Freezable CreateInstanceCore();

    protected virtual void CloneCore(Freezable source)
    {
        Log.Debug("[Freezable] CloneCore entry, sourceType={SourceType}", source?.GetType().Name ?? "null");
    }

    protected virtual void CloneCurrentValueCore(Freezable source)
    {
        Log.Debug("[Freezable] CloneCurrentValueCore entry, delegating to CloneCore, sourceType={SourceType}", source?.GetType().Name ?? "null");
        CloneCore(source);
    }

    protected virtual bool FreezeCore(bool isChecking)
    {
        Log.Debug("[Freezable] FreezeCore entry, isChecking={IsChecking}", isChecking);
        Log.Debug("[Freezable] FreezeCore returning true (default implementation)");
        return true;
    }

    protected static bool FreezeValue(Freezable? value, bool isChecking)
    {
        Log.Debug("[Freezable] FreezeValue entry, value={ValueType}, isChecking={IsChecking}", value?.GetType().Name ?? "null", isChecking);
        if (value == null || value.IsFrozen)
        {
            Log.Debug("[Freezable] FreezeValue early return - value is null or already frozen, value={ValueType}, value.IsFrozen={ValueIsFrozen}", value?.GetType().Name ?? "null", value?.IsFrozen ?? false);
            return true;
        }

        Log.Debug("[Freezable] FreezeValue calling value.FreezeCore with isChecking=true");
        if (!value.FreezeCore(isChecking: true))
        {
            Log.Debug("[Freezable] FreezeValue returning false - FreezeCore returned false for value type {ValueType}", value.GetType().Name);
            return false;
        }

        if (!isChecking)
        {
            Log.Debug("[Freezable] FreezeValue performing actual freeze on value");
            value.Freeze();
        }

        Log.Debug("[Freezable] FreezeValue returning true");
        return true;
    }
}
