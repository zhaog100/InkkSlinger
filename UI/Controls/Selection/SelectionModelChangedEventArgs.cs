using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class SelectionModelChangedEventArgs : System.EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SelectionModelChangedEventArgs>();

    public SelectionModelChangedEventArgs(
        IReadOnlyList<int> removedIndices,
        IReadOnlyList<int> addedIndices,
        IReadOnlyList<object> removedItems,
        IReadOnlyList<object> addedItems)
    {
        Log.Debug("[SelectionModelChangedEventArgs] Constructor entry with removedIndices={RemovedIndicesCount}, addedIndices={AddedIndicesCount}, removedItems={RemovedItemsCount}, addedItems={AddedItemsCount}",
            removedIndices?.Count ?? -1,
            addedIndices?.Count ?? -1,
            removedItems?.Count ?? -1,
            addedItems?.Count ?? -1);

        if (removedIndices == null)
        {
            Log.Warning("[SelectionModelChangedEventArgs] removedIndices is null, defaulting to empty list");
            removedIndices = Array.Empty<int>();
        }

        if (addedIndices == null)
        {
            Log.Warning("[SelectionModelChangedEventArgs] addedIndices is null, defaulting to empty list");
            addedIndices = Array.Empty<int>();
        }

        if (removedItems == null)
        {
            Log.Warning("[SelectionModelChangedEventArgs] removedItems is null, defaulting to empty list");
            removedItems = Array.Empty<object>();
        }

        if (addedItems == null)
        {
            Log.Warning("[SelectionModelChangedEventArgs] addedItems is null, defaulting to empty list");
            addedItems = Array.Empty<object>();
        }

        RemovedIndices = removedIndices;
        Log.Debug("[SelectionModelChangedEventArgs] Assigned RemovedIndices, Count={Count}", removedIndices.Count);

        AddedIndices = addedIndices;
        Log.Debug("[SelectionModelChangedEventArgs] Assigned AddedIndices, Count={Count}", addedIndices.Count);

        RemovedItems = removedItems;
        Log.Debug("[SelectionModelChangedEventArgs] Assigned RemovedItems, Count={Count}", removedItems.Count);

        AddedItems = addedItems;
        Log.Debug("[SelectionModelChangedEventArgs] Assigned AddedItems, Count={Count}", addedItems.Count);

        Log.Information("[SelectionModelChangedEventArgs] Constructor exit: removedCount={RemovedCount}, addedCount={AddedCount}",
            removedIndices.Count, addedIndices.Count);
    }

    public IReadOnlyList<int> RemovedIndices { get; }

    public IReadOnlyList<int> AddedIndices { get; }

    public IReadOnlyList<object> RemovedItems { get; }

    public IReadOnlyList<object> AddedItems { get; }
}
