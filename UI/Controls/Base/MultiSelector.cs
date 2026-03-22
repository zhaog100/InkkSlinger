using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class MultiSelector : Selector
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MultiSelector>();

    public void SelectAll()
    {
        Log.Debug("[MultiSelector] SelectAll entered");
        Log.Debug("[MultiSelector] SelectAll: current SelectionMode={SelectionMode}", SelectionMode);

        if (SelectionMode == SelectionMode.Single)
        {
            Log.Warning("[MultiSelector] SelectAll: operation rejected - SelectionMode is Single, multi-selection is required");
            Log.Debug("[MultiSelector] SelectAll early exit due to Single selection mode");
            throw new InvalidOperationException("SelectAll requires multi-selection mode.");
        }

        Log.Information("[MultiSelector] SelectAll: proceeding with select all operation");
        Log.Debug("[MultiSelector] SelectAll: calling SelectAllCore");
        SelectAllCore();
        Log.Debug("[MultiSelector] SelectAll exiting");
    }

    public void UnselectAll()
    {
        Log.Debug("[MultiSelector] UnselectAll entered");
        Log.Information("[MultiSelector] UnselectAll: performing unselect all operation");
        Log.Debug("[MultiSelector] UnselectAll: calling UnselectAllCore");
        UnselectAllCore();
        Log.Debug("[MultiSelector] UnselectAll exiting");
    }

    protected virtual void SelectAllCore()
    {
        Log.Debug("[MultiSelector] SelectAllCore entered");
        Log.Debug("[MultiSelector] SelectAllCore: delegating to SelectAllInternal");
        SelectAllInternal();
        Log.Debug("[MultiSelector] SelectAllCore exiting");
    }

    protected virtual void UnselectAllCore()
    {
        Log.Debug("[MultiSelector] UnselectAllCore entered");
        Log.Debug("[MultiSelector] UnselectAllCore: delegating to ClearSelectionInternal");
        ClearSelectionInternal();
        Log.Debug("[MultiSelector] UnselectAllCore exiting");
    }
}
