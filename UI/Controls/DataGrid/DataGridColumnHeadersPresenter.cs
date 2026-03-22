using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class DataGridColumnHeadersPresenter
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridColumnHeadersPresenter>();
    private readonly List<DataGridColumnHeader> _headers = new();

    public IReadOnlyList<DataGridColumnHeader> Headers => _headers;

    public void SyncHeaders(
        DataGrid owner,
        IReadOnlyList<DataGridColumnState> displayColumns,
        EventHandler<RoutedSimpleEventArgs> clickHandler)
    {
        Log.Debug("[DataGridColumnHeadersPresenter] SyncHeaders called with owner={Owner}, displayColumns.Count={DisplayColumnsCount}, clickHandler={ClickHandler}",
            owner != null, displayColumns.Count, clickHandler != null);

        if (_headers.Count == displayColumns.Count)
        {
            Log.Debug("[DataGridColumnHeadersPresenter] Header count matches displayColumns, updating existing headers. Count={Count}", _headers.Count);

            for (var i = 0; i < displayColumns.Count; i++)
            {
                _headers[i].Owner = owner;
                _headers[i].BindState(displayColumns[i]);
                Log.Debug("[DataGridColumnHeadersPresenter] Updated header at index {Index}", i);
            }

            Log.Information("[DataGridColumnHeadersPresenter] SyncHeaders early return - header count matched. HeadersUpdated={Count}", displayColumns.Count);
            return;
        }

        Log.Debug("[DataGridColumnHeadersPresenter] Header count mismatch (_headers.Count={HeadersCount} vs displayColumns.Count={DisplayColumnsCount}), recreating headers",
            _headers.Count, displayColumns.Count);

        foreach (var header in _headers)
        {
            header.Click -= clickHandler;
            header.SetVisualParent(null);
            header.SetLogicalParent(null);
            Log.Debug("[DataGridColumnHeadersPresenter] Detached header from clickHandler and parents");
        }

        Log.Debug("[DataGridColumnHeadersPresenter] Clearing headers collection. PreviousCount={Count}", _headers.Count);
        _headers.Clear();

        for (var i = 0; i < displayColumns.Count; i++)
        {
            var header = new DataGridColumnHeader
            {
                Owner = owner
            };
            header.BindState(displayColumns[i]);
            header.Click += clickHandler;
            header.SetVisualParent(owner);
            header.SetLogicalParent(owner);
            _headers.Add(header);
            Log.Debug("[DataGridColumnHeadersPresenter] Created and added new header at index {Index} with width={Width}",
                i, displayColumns[i].Width);
        }

        Log.Information("[DataGridColumnHeadersPresenter] SyncHeaders completed. NewHeadersCount={Count}", _headers.Count);
    }

    public void MeasureHeaders(IReadOnlyList<DataGridColumnState> displayColumns, float headerHeight)
    {
        Log.Debug("[DataGridColumnHeadersPresenter] MeasureHeaders called with displayColumns.Count={DisplayColumnsCount}, headerHeight={HeaderHeight}",
            displayColumns.Count, headerHeight);

        for (var i = 0; i < _headers.Count; i++)
        {
            var width = i < displayColumns.Count ? displayColumns[i].Width : 0f;
            _headers[i].Measure(new Vector2(width, headerHeight));
            Log.Debug("[DataGridColumnHeadersPresenter] Measured header at index {Index} with width={Width}, height={Height}",
                i, width, headerHeight);
        }

        Log.Information("[DataGridColumnHeadersPresenter] MeasureHeaders completed. HeadersMeasured={Count}", _headers.Count);
    }

    public void ArrangeHeaders(
        DataGrid owner,
        float x,
        float y,
        float rowHeaderWidth,
        float headerHeight,
        int frozenColumnCount,
        float horizontalOffset,
        bool isVisible)
    {
        Log.Debug("[DataGridColumnHeadersPresenter] ArrangeHeaders called with x={X}, y={Y}, rowHeaderWidth={RowHeaderWidth}, headerHeight={HeaderHeight}, frozenColumnCount={FrozenColumnCount}, horizontalOffset={HorizontalOffset}, isVisible={IsVisible}",
            x, y, rowHeaderWidth, headerHeight, frozenColumnCount, horizontalOffset, isVisible);

        var runningFrozenX = x + rowHeaderWidth;
        var runningScrollableX = x + rowHeaderWidth - horizontalOffset;
        var displayColumns = owner.DisplayColumnsForTesting;

        Log.Debug("[DataGridColumnHeadersPresenter] Initial runningFrozenX={RunningFrozenX}, runningScrollableX={RunningScrollableX}, displayColumns.Count={DisplayColumnsCount}",
            runningFrozenX, runningScrollableX, displayColumns.Count);

        for (var i = 0; i < _headers.Count; i++)
        {
            var width = i < displayColumns.Count ? displayColumns[i].Width : 0f;
            var isFrozen = i < frozenColumnCount;
            var headerX = isFrozen ? runningFrozenX : runningScrollableX;

            Log.Debug("[DataGridColumnHeadersPresenter] Arranging header at index {Index}: width={Width}, isFrozen={IsFrozen}, headerX={HeaderX}",
                i, width, isFrozen, headerX);

            _headers[i].IsVisible = isVisible;
            _headers[i].Arrange(new LayoutRect(headerX, y, width, headerHeight));

            if (isFrozen)
            {
                runningFrozenX += width;
                Log.Debug("[DataGridColumnHeadersPresenter] Updated runningFrozenX to {RunningFrozenX} after frozen header at index {Index}",
                    runningFrozenX, i);
            }

            runningScrollableX += width;
            Log.Debug("[DataGridColumnHeadersPresenter] Updated runningScrollableX to {RunningScrollableX} after header at index {Index}",
                runningScrollableX, i);
        }

        Log.Information("[DataGridColumnHeadersPresenter] ArrangeHeaders completed. HeadersArranged={Count}, FinalFrozenX={FinalFrozenX}, FinalScrollableX={FinalScrollableX}",
            _headers.Count, runningFrozenX, runningScrollableX);
    }
}
