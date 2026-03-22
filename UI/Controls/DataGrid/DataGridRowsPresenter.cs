using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class DataGridRowsPresenter
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridRowsPresenter>();

    public DataGridRowsPresenter(DataGrid owner)
    {
        Log.Debug("[DataGridRowsPresenter] Constructor entry with owner={Owner}", owner);

        RowsHost = new VirtualizingStackPanel
        {
            Orientation = Orientation.Vertical,
            IsVirtualizing = true,
            CacheLength = 1f,
            CacheLengthUnit = VirtualizationCacheLengthUnit.Page
        };
        Log.Debug("[DataGridRowsPresenter] RowsHost VirtualizingStackPanel created with Orientation=Vertical, IsVirtualizing=True, CacheLength=1, CacheLengthUnit=Page");

        owner.AttachItemsHost(RowsHost);
        Log.Debug("[DataGridRowsPresenter] Attached RowsHost to owner");

        ScrollViewer = new ScrollViewer
        {
            Content = RowsHost,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Auto,
            LineScrollAmount = 24f,
            BorderThickness = 0f,
            Background = Color.Transparent
        };
        Log.Debug("[DataGridRowsPresenter] ScrollViewer created with VerticalScrollBarVisibility=Auto, HorizontalScrollBarVisibility=Auto, LineScrollAmount=24, BorderThickness=0, Background=Transparent");

        ScrollViewer.SetVisualParent(owner);
        Log.Debug("[DataGridRowsPresenter] ScrollViewer visual parent set to owner");

        ScrollViewer.SetLogicalParent(owner);
        Log.Debug("[DataGridRowsPresenter] ScrollViewer logical parent set to owner");

        Log.Information("[DataGridRowsPresenter] DataGridRowsPresenter constructed successfully");
    }

    public ScrollViewer ScrollViewer { get; }

    public VirtualizingStackPanel RowsHost { get; }

    public void SyncRows(
        DataGrid owner,
        IReadOnlyList<DataGridRowState> rows,
        IReadOnlyList<DataGridColumnState> displayColumns,
        int startIndex,
        bool invalidateMeasure = true)
    {
        Log.Debug("[DataGridRowsPresenter] SyncRows entry: startIndex={StartIndex}, invalidateMeasure={InvalidateMeasure}, rows.Count={RowsCount}", startIndex, invalidateMeasure, rows.Count);

        var selectedRowIndices = owner.GetSelectedRowIndicesForVisualState();
        Log.Debug("[DataGridRowsPresenter] Retrieved selected row indices: count={SelectedRowIndicesCount}", selectedRowIndices.Count);

        var selectedCellKeys = owner.GetSelectedCellKeysForVisualState();
        Log.Debug("[DataGridRowsPresenter] Retrieved selected cell keys: count={SelectedCellKeysCount}", selectedCellKeys.Count);

        var itemContainers = owner.GetItemContainersForPresenter();
        Log.Debug("[DataGridRowsPresenter] Retrieved item containers: count={ItemContainersCount}", itemContainers.Count);

        if (rows.Count == 0 || itemContainers.Count == 0)
        {
            Log.Warning("[DataGridRowsPresenter] Early return in SyncRows: rows.Count={RowsCount}, itemContainers.Count={ItemContainersCount}", rows.Count, itemContainers.Count);
            RowsHost.IsVirtualizing = owner.EnableRowVirtualization;
            Log.Debug("[DataGridRowsPresenter] Set RowsHost.IsVirtualizing={IsVirtualizing}", owner.EnableRowVirtualization);
            return;
        }

        var begin = Math.Clamp(startIndex, 0, itemContainers.Count - 1);
        Log.Debug("[DataGridRowsPresenter] Calculated begin index: begin={Begin}, clamped from startIndex={StartIndex}, itemContainers.Count={ItemContainersCount}", begin, startIndex, itemContainers.Count);

        for (var i = begin; i < itemContainers.Count; i++)
        {
            Log.Debug("[DataGridRowsPresenter] SyncRows loop iteration: i={Index}, itemContainers.Count={ItemContainersCount}", i, itemContainers.Count);

            if (itemContainers[i] is not DataGridRow row)
            {
                Log.Debug("[DataGridRowsPresenter] Skipping item at index {Index}: not a DataGridRow, type={ItemType}", i, itemContainers[i]?.GetType().Name ?? "null");
                continue;
            }

            Log.Debug("[DataGridRowsPresenter] Configuring row at index {Index}", i);
            row.Configure(
                owner,
                rows[i],
                displayColumns,
                owner.RowHeadersVisibleForLayout,
                owner.HorizontalGridLinesVisibleForLayout,
                owner.VerticalGridLinesVisibleForLayout,
                owner.HorizontalGridLinesBrush,
                owner.VerticalGridLinesBrush);

            var isAlternatingRow = i % 2 == 1;
            row.RowBackground = isAlternatingRow ? owner.AlternatingRowBackground : owner.RowBackground;
            Log.Debug("[DataGridRowsPresenter] Set row background at index {Index}: IsAlternating={IsAlternatingRow}, RowBackground={RowBackground}", i, isAlternatingRow, row.RowBackground);

            row.UpdateSelectionState(
                owner.SelectionUnit,
                selectedRowIndices,
                selectedCellKeys,
                owner.AreAllCellsSelectedForVisualState,
                owner.CurrentRowIndexForTesting,
                owner.CurrentColumnIndexForTesting,
                rows[i].AreDetailsVisible);
            Log.Debug("[DataGridRowsPresenter] Updated selection state for row at index {Index}", i);
        }

        RowsHost.IsVirtualizing = owner.EnableRowVirtualization;
        Log.Debug("[DataGridRowsPresenter] Set RowsHost.IsVirtualizing={IsVirtualizing}", owner.EnableRowVirtualization);

        if (invalidateMeasure)
        {
            Log.Debug("[DataGridRowsPresenter] Invalidating measure on RowsHost");
            RowsHost.InvalidateMeasure();
        }
        else
        {
            Log.Debug("[DataGridRowsPresenter] Invalidating arrange on RowsHost");
            RowsHost.InvalidateArrange();
        }

        Log.Information("[DataGridRowsPresenter] SyncRows completed: processed {ProcessedCount} items from startIndex={StartIndex}", itemContainers.Count - begin, startIndex);
    }

    public void ReorderColumns(
        DataGrid owner,
        IReadOnlyList<DataGridRowState> rows,
        IReadOnlyList<DataGridColumnState> displayColumns)
    {
        Log.Debug("[DataGridRowsPresenter] ReorderColumns entry: rows.Count={RowsCount}, displayColumns.Count={DisplayColumnsCount}", rows.Count, displayColumns.Count);

        var selectedRowIndices = owner.GetSelectedRowIndicesForVisualState();
        Log.Debug("[DataGridRowsPresenter] Retrieved selected row indices for ReorderColumns: count={SelectedRowIndicesCount}", selectedRowIndices.Count);

        var selectedCellKeys = owner.GetSelectedCellKeysForVisualState();
        Log.Debug("[DataGridRowsPresenter] Retrieved selected cell keys for ReorderColumns: count={SelectedCellKeysCount}", selectedCellKeys.Count);

        var itemContainers = owner.GetItemContainersForPresenter();
        Log.Debug("[DataGridRowsPresenter] Retrieved item containers for ReorderColumns: count={ItemContainersCount}", itemContainers.Count);

        if (rows.Count == 0 || itemContainers.Count == 0)
        {
            Log.Warning("[DataGridRowsPresenter] Early return in ReorderColumns: rows.Count={RowsCount}, itemContainers.Count={ItemContainersCount}", rows.Count, itemContainers.Count);
            return;
        }

        Log.Debug("[DataGridRowsPresenter] Starting column reorder loop over {ItemContainersCount} items", itemContainers.Count);
        for (var i = 0; i < itemContainers.Count; i++)
        {
            Log.Debug("[DataGridRowsPresenter] ReorderColumns loop iteration: i={Index}, itemContainers.Count={ItemContainersCount}", i, itemContainers.Count);

            if (itemContainers[i] is not DataGridRow row)
            {
                Log.Debug("[DataGridRowsPresenter] Skipping item at index {Index} in ReorderColumns: not a DataGridRow, type={ItemType}", i, itemContainers[i]?.GetType().Name ?? "null");
                continue;
            }

            Log.Debug("[DataGridRowsPresenter] Reordering columns for row at index {Index}", i);
            row.ReorderColumns(
                owner,
                rows[i],
                displayColumns,
                owner.RowHeadersVisibleForLayout,
                owner.HorizontalGridLinesVisibleForLayout,
                owner.VerticalGridLinesVisibleForLayout,
                owner.HorizontalGridLinesBrush,
                owner.VerticalGridLinesBrush);

            row.UpdateSelectionState(
                owner.SelectionUnit,
                selectedRowIndices,
                selectedCellKeys,
                owner.AreAllCellsSelectedForVisualState,
                owner.CurrentRowIndexForTesting,
                owner.CurrentColumnIndexForTesting,
                rows[i].AreDetailsVisible);
            Log.Debug("[DataGridRowsPresenter] Updated selection state after column reorder for row at index {Index}", i);
        }

        Log.Debug("[DataGridRowsPresenter] Invalidating arrange on RowsHost after column reorder");
        RowsHost.InvalidateArrange();

        Log.Information("[DataGridRowsPresenter] ReorderColumns completed: processed {ProcessedCount} items", itemContainers.Count);
    }

    public IReadOnlyList<DataGridRow> GetRows(IReadOnlyList<UIElement> itemContainers)
    {
        Log.Debug("[DataGridRowsPresenter] GetRows entry: itemContainers.Count={ItemContainersCount}", itemContainers.Count);

        var rows = new List<DataGridRow>();
        Log.Debug("[DataGridRowsPresenter] Created rows list, starting iteration over {ItemContainersCount} item containers", itemContainers.Count);

        for (var i = 0; i < itemContainers.Count; i++)
        {
            Log.Debug("[DataGridRowsPresenter] GetRows loop iteration: i={Index}, itemContainers.Count={ItemContainersCount}", i, itemContainers.Count);

            if (itemContainers[i] is DataGridRow row)
            {
                rows.Add(row);
                Log.Debug("[DataGridRowsPresenter] Added DataGridRow to rows list at index {Index}: total rows collected={RowsCount}", i, rows.Count);
            }
            else
            {
                Log.Debug("[DataGridRowsPresenter] Skipping item at index {Index}: not a DataGridRow, type={ItemType}", i, itemContainers[i]?.GetType().Name ?? "null");
            }
        }

        Log.Information("[DataGridRowsPresenter] GetRows completed: returning {RowsCount} rows from {ItemContainersCount} item containers", rows.Count, itemContainers.Count);
        return rows;
    }
}
