using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class DataGridRow : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridRow>();

    public new static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(
            nameof(IsSelected),
            typeof(bool),
            typeof(DataGridRow),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty RowBackgroundProperty =
        DependencyProperty.Register(
            nameof(RowBackground),
            typeof(Color),
            typeof(DataGridRow),
            new FrameworkPropertyMetadata(new Color(24, 34, 49), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SelectedRowBackgroundProperty =
        DependencyProperty.Register(
            nameof(SelectedRowBackground),
            typeof(Color),
            typeof(DataGridRow),
            new FrameworkPropertyMetadata(new Color(44, 74, 112), FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly List<DataGridCell> _cells = new();
    private readonly DataGridRowHeader _rowHeader = new();
    private readonly DataGridDetailsPresenter _detailsPresenter = new();
    private readonly List<DataGridColumnState> _columns = new();
    private readonly DataGridRowHeaderLaneCoordinator _rowHeaderLaneCoordinator = new();

    public DataGridRow()
    {
        Log.Debug("[DataGridRow] DataGridRow constructed");
        _rowHeader.SetVisualParent(this);
        _rowHeader.SetLogicalParent(this);
        _detailsPresenter.SetVisualParent(this);
        _detailsPresenter.SetLogicalParent(this);
    }

    public new bool IsSelected
    {
        get
        {
            var value = GetValue<bool>(IsSelectedProperty);
            Log.Debug("[DataGridRow] IsSelected getter returned {IsSelected}", value);
            return value;
        }
        set
        {
            Log.Debug("[DataGridRow] IsSelected setter called with {IsSelected}", value);
            SetValue(IsSelectedProperty, value);
        }
    }

    public Color RowBackground
    {
        get
        {
            var value = GetValue<Color>(RowBackgroundProperty);
            Log.Debug("[DataGridRow] RowBackground getter returned R={R} G={G} B={B} A={A}", value.R, value.G, value.B, value.A);
            return value;
        }
        set
        {
            Log.Debug("[DataGridRow] RowBackground setter called with R={R} G={G} B={B} A={A}", value.R, value.G, value.B, value.A);
            SetValue(RowBackgroundProperty, value);
        }
    }

    public Color SelectedRowBackground
    {
        get
        {
            var value = GetValue<Color>(SelectedRowBackgroundProperty);
            Log.Debug("[DataGridRow] SelectedRowBackground getter returned R={R} G={G} B={B} A={A}", value.R, value.G, value.B, value.A);
            return value;
        }
        set
        {
            Log.Debug("[DataGridRow] SelectedRowBackground setter called with R={R} G={G} B={B} A={A}", value.R, value.G, value.B, value.A);
            SetValue(SelectedRowBackgroundProperty, value);
        }
    }

    internal int RowIndex { get; set; }

    internal object? Item { get; private set; }

    internal IReadOnlyList<DataGridCell> Cells => _cells;

    internal DataGridRowHeader RowHeaderForTesting => _rowHeader;

    internal DataGrid? Owner { get; private set; }

    internal DataGridDetailsPresenter DetailsPresenterForTesting => _detailsPresenter;

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[DataGridRow] GetVisualChildren called, yielding {ChildCount} children (_rowHeader + {CellCount} cells + _detailsPresenter)", 2 + _cells.Count, _cells.Count);
        yield return _rowHeader;
        foreach (var cell in _cells)
        {
            yield return cell;
        }

        yield return _detailsPresenter;
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var count = _cells.Count + 2;
        Log.Debug("[DataGridRow] GetVisualChildCountForTraversal returned {Count}", count);
        return count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[DataGridRow] GetVisualChildAtForTraversal called with index={Index}", index);
        if (index == 0)
        {
            Log.Debug("[DataGridRow] GetVisualChildAtForTraversal returning _rowHeader at index={Index}", index);
            return _rowHeader;
        }

        if (index == _cells.Count + 1)
        {
            Log.Debug("[DataGridRow] GetVisualChildAtForTraversal returning _detailsPresenter at index={Index} (cells.Count + 1 = {CellsCountPlusOne})", index, _cells.Count + 1);
            return _detailsPresenter;
        }

        var cellIndex = index - 1;
        if ((uint)cellIndex < (uint)_cells.Count)
        {
            Log.Debug("[DataGridRow] GetVisualChildAtForTraversal returning cell at index={Index}, cellIndex={CellIndex}", index, cellIndex);
            return _cells[cellIndex];
        }

        Log.Error("[DataGridRow] GetVisualChildAtForTraversal threw ArgumentOutOfRangeException for index={Index}, cells.Count={CellsCount}", index, _cells.Count);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[DataGridRow] GetLogicalChildren called, yielding {ChildCount} children", 2 + _cells.Count);
        yield return _rowHeader;
        foreach (var cell in _cells)
        {
            yield return cell;
        }

        yield return _detailsPresenter;
    }

    internal void Configure(
        DataGrid owner,
        DataGridRowState rowState,
        IReadOnlyList<DataGridColumnState> columns,
        bool showRowHeader,
        bool showHorizontalGridLines,
        bool showVerticalGridLines,
        Color horizontalGridLineBrush,
        Color verticalGridLineBrush)
    {
        Log.Information("[DataGridRow] Configure called: rowIndex={RowIndex}, columnCount={ColumnCount}, showRowHeader={ShowRowHeader}, showHorizontalGridLines={ShowHorizontalGridLines}, showVerticalGridLines={ShowVerticalGridLines}",
            rowState.RowIndex, columns.Count, showRowHeader, showHorizontalGridLines, showVerticalGridLines);

        var previousColumnCount = _cells.Count;
        var previousStateCount = _columns.Count;
        Log.Debug("[DataGridRow] Configure: previousColumnCount={PreviousColumnCount}, previousStateCount={PreviousStateCount}", previousColumnCount, previousStateCount);

        Owner = owner;
        RowIndex = rowState.RowIndex;
        Item = rowState.Item;
        Log.Debug("[DataGridRow] Configure: Owner set, RowIndex={RowIndex}, Item set", RowIndex);

        _rowHeaderLaneCoordinator.ConfigureHeader(_rowHeader, owner, rowState, showRowHeader);
        _columns.Clear();
        Log.Debug("[DataGridRow] Configure: _columns cleared, count={Count}", _columns.Count);
        _columns.AddRange(columns);
        Log.Debug("[DataGridRow] Configure: _columns.AddRange({Count}) added", columns.Count);
        SyncDetailsPresenter(owner, rowState.Item, rowState.AreDetailsVisible);

        while (_cells.Count > columns.Count)
        {
            var index = _cells.Count - 1;
            var removed = _cells[index];
            Log.Debug("[DataGridRow] Configure: removing cell at index={Index} (_cells.Count={CellsCount} > columns.Count={ColumnsCount})", index, _cells.Count, columns.Count);
            removed.SetVisualParent(null);
            removed.SetLogicalParent(null);
            _cells.RemoveAt(index);
        }

        while (_cells.Count < columns.Count)
        {
            var cell = new DataGridCell();
            Log.Debug("[DataGridRow] Configure: adding new DataGridCell at index={Index} (_cells.Count={CellsCount} < columns.Count={ColumnsCount})", _cells.Count, _cells.Count, columns.Count);
            cell.SetVisualParent(this);
            cell.SetLogicalParent(this);
            _cells.Add(cell);
        }

        for (var i = 0; i < columns.Count; i++)
        {
            var cell = _cells[i];
            Log.Debug("[DataGridRow] Configure: binding cell at index={Index}", i);
            cell.BindState(
                owner,
                rowState,
                columns[i],
                showHorizontalGridLines,
                showVerticalGridLines,
                horizontalGridLineBrush,
                verticalGridLineBrush);
        }

        if (previousColumnCount != _cells.Count || previousStateCount != _columns.Count)
        {
            Log.Debug("[DataGridRow] Configure: counts changed (columns: {PrevCols}->{CurrCols}, states: {PrevStates}->{CurrStates}), calling InvalidateMeasure",
                previousColumnCount, _cells.Count, previousStateCount, _columns.Count);
            InvalidateMeasure();
        }
        else
        {
            Log.Debug("[DataGridRow] Configure: counts unchanged, calling InvalidateVisual");
            InvalidateVisual();
        }
    }

    internal void UpdateSelectionState(
        DataGridSelectionUnit selectionUnit,
        IReadOnlySet<int> selectedRowIndices,
        IReadOnlySet<long> selectedCellKeys,
        bool allCellsSelected,
        int currentRowIndex,
        int currentColumnIndex,
        bool areDetailsVisible)
    {
        Log.Information("[DataGridRow] UpdateSelectionState called: selectionUnit={SelectionUnit}, allCellsSelected={AllCellsSelected}, currentRowIndex={CurrentRowIndex}, currentColumnIndex={CurrentColumnIndex}, areDetailsVisible={AreDetailsVisible}",
            selectionUnit, allCellsSelected, currentRowIndex, currentColumnIndex, areDetailsVisible);

        var isRowSelected = selectedRowIndices.Contains(RowIndex);
        Log.Debug("[DataGridRow] UpdateSelectionState: RowIndex={RowIndex}, isRowSelected={IsRowSelected}", RowIndex, isRowSelected);

        IsSelected = isRowSelected;
        SyncDetailsPresenter(Owner, Item, areDetailsVisible);

        for (var i = 0; i < _cells.Count; i++)
        {
            var isCellSelected = selectedCellKeys.Contains(CreateCellSelectionKey(RowIndex, i));
            var selected = selectionUnit switch
            {
                DataGridSelectionUnit.Cell => allCellsSelected || isCellSelected,
                DataGridSelectionUnit.CellOrRowHeader => allCellsSelected || isRowSelected || isCellSelected,
                _ => isRowSelected
            };
            Log.Debug("[DataGridRow] UpdateSelectionState: cell index={Index}, selectionUnit={SelectionUnit}, isCellSelected={IsCellSelected}, selected={Selected}",
                i, selectionUnit, isCellSelected, selected);

            var currentCellSelected = currentRowIndex == RowIndex && currentColumnIndex == i &&
                                      (selectionUnit == DataGridSelectionUnit.Cell || selectionUnit == DataGridSelectionUnit.CellOrRowHeader);
            Log.Debug("[DataGridRow] UpdateSelectionState: cell index={Index}, currentCellSelected={CurrentCellSelected}", i, currentCellSelected);
            _cells[i].IsSelected = selected || currentCellSelected;
        }
    }

    internal void ReorderColumns(
        DataGrid owner,
        DataGridRowState rowState,
        IReadOnlyList<DataGridColumnState> columns,
        bool showRowHeader,
        bool showHorizontalGridLines,
        bool showVerticalGridLines,
        Color horizontalGridLineBrush,
        Color verticalGridLineBrush)
    {
        Log.Information("[DataGridRow] ReorderColumns called: rowIndex={RowIndex}, columnCount={ColumnCount}", rowState.RowIndex, columns.Count);

        if (_cells.Count != columns.Count || _columns.Count != columns.Count)
        {
            Log.Debug("[DataGridRow] ReorderColumns: cell/column count mismatch (_cells.Count={CellsCount} vs columns.Count={ColumnsCount}, _columns.Count={ColumnsStateCount}), calling Configure",
                _cells.Count, columns.Count, _columns.Count);
            Configure(owner, rowState, columns, showRowHeader, showHorizontalGridLines, showVerticalGridLines, horizontalGridLineBrush, verticalGridLineBrush);
            return;
        }

        var cellsByColumn = new Dictionary<DataGridColumn, DataGridCell>(columns.Count);
        for (var i = 0; i < _cells.Count; i++)
        {
            var column = _cells[i].ColumnState?.Column;
            Log.Debug("[DataGridRow] ReorderColumns: checking cell index={Index}, column={Column}", i, column?.GetType().Name ?? "null");
            if (column == null || !cellsByColumn.TryAdd(column, _cells[i]))
            {
                Log.Warning("[DataGridRow] ReorderColumns: column is null or TryAdd failed for cell index={Index}, calling Configure", i);
                Configure(owner, rowState, columns, showRowHeader, showHorizontalGridLines, showVerticalGridLines, horizontalGridLineBrush, verticalGridLineBrush);
                return;
            }
        }

        var reorderedCells = new List<DataGridCell>(columns.Count);
        var orderChanged = false;
        for (var i = 0; i < columns.Count; i++)
        {
            if (!cellsByColumn.TryGetValue(columns[i].Column, out var cell))
            {
                Log.Warning("[DataGridRow] ReorderColumns: column not found in cellsByColumn at index={Index}, calling Configure", i);
                Configure(owner, rowState, columns, showRowHeader, showHorizontalGridLines, showVerticalGridLines, horizontalGridLineBrush, verticalGridLineBrush);
                return;
            }

            reorderedCells.Add(cell);
            if (!ReferenceEquals(_cells[i], cell))
            {
                Log.Debug("[DataGridRow] ReorderColumns: cell at index={Index} differs, marking orderChanged=true", i);
                orderChanged = true;
            }
        }

        Log.Debug("[DataGridRow] ReorderColumns: orderChanged={OrderChanged}", orderChanged);
        Owner = owner;
        RowIndex = rowState.RowIndex;
        Item = rowState.Item;
        _rowHeaderLaneCoordinator.ConfigureHeader(_rowHeader, owner, rowState, showRowHeader);
        _columns.Clear();
        _columns.AddRange(columns);
        SyncDetailsPresenter(owner, rowState.Item, rowState.AreDetailsVisible);

        if (orderChanged)
        {
            Log.Debug("[DataGridRow] ReorderColumns: clearing and re-adding cells in new order");
            _cells.Clear();
            _cells.AddRange(reorderedCells);
        }

        for (var i = 0; i < columns.Count; i++)
        {
            Log.Debug("[DataGridRow] ReorderColumns: binding cell at index={Index}, refreshContent=false", i);
            _cells[i].BindState(
                owner,
                rowState,
                columns[i],
                showHorizontalGridLines,
                showVerticalGridLines,
                horizontalGridLineBrush,
                verticalGridLineBrush,
                refreshContent: false);
        }

        if (orderChanged)
        {
            Log.Debug("[DataGridRow] ReorderColumns: orderChanged=true, calling InvalidateArrange");
            InvalidateArrange();
        }

        Log.Debug("[DataGridRow] ReorderColumns: calling InvalidateVisual");
        InvalidateVisual();
    }

    private static long CreateCellSelectionKey(int rowIndex, int columnIndex)
    {
        var key = ((long)rowIndex << 32) | (uint)columnIndex;
        Log.Debug("[DataGridRow] CreateCellSelectionKey: rowIndex={RowIndex}, columnIndex={ColumnIndex}, key=0x{Key:X}", rowIndex, columnIndex, key);
        return key;
    }

    internal void RefreshCellContents()
    {
        Log.Debug("[DataGridRow] RefreshCellContents called for {CellCount} cells", _cells.Count);
        for (var i = 0; i < _cells.Count; i++)
        {
            Log.Debug("[DataGridRow] RefreshCellContents: refreshing cell at index={Index}", i);
            _cells[i].RefreshContentFromState();
        }
    }

    public override void InvalidateMeasure()
    {
        Log.Debug("[DataGridRow] InvalidateMeasure called");
        base.InvalidateMeasure();
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[DataGridRow] OnDependencyPropertyChanged: property={Property}, oldValue={OldValue}, newValue={NewValue}",
            args.Property?.Name ?? "null", args.OldValue, args.NewValue);
        base.OnDependencyPropertyChanged(args);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[DataGridRow] MeasureOverride called with availableSize={AvailableSize}", availableSize);

        var rowHeaderWidth = _rowHeaderLaneCoordinator.ResolveWidth(Owner);
        var rowHeight = Owner?.EffectiveRowHeightForLayout ?? 24f;
        Log.Debug("[DataGridRow] MeasureOverride: rowHeaderWidth={RowHeaderWidth}, rowHeight={RowHeight}", rowHeaderWidth, rowHeight);

        _rowHeaderLaneCoordinator.MeasureHeader(_rowHeader, rowHeaderWidth, rowHeight);

        for (var i = 0; i < _cells.Count; i++)
        {
            var width = i < _columns.Count ? _columns[i].Width : 100f;
            Log.Debug("[DataGridRow] MeasureOverride: measuring cell index={Index} with width={Width}", i, width);
            _cells[i].Measure(new Vector2(width, rowHeight));
        }

        _detailsPresenter.Measure(new Vector2(MathF.Max(0f, availableSize.X - rowHeaderWidth), float.PositiveInfinity));
        var detailsHeight = _detailsPresenter.IsVisibleDetails ? _detailsPresenter.DesiredSize.Y : 0f;
        Log.Debug("[DataGridRow] MeasureOverride: detailsHeight={DetailsHeight}, isVisibleDetails={IsVisibleDetails}", detailsHeight, _detailsPresenter.IsVisibleDetails);

        var totalWidth = rowHeaderWidth;
        for (var i = 0; i < _columns.Count; i++)
        {
            totalWidth += _columns[i].Width;
        }

        var result = new Vector2(totalWidth, rowHeight + detailsHeight);
        Log.Debug("[DataGridRow] MeasureOverride returned {Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[DataGridRow] ArrangeOverride called with finalSize={FinalSize}", finalSize);

        var x = LayoutSlot.X;
        var y = LayoutSlot.Y;
        var rowHeaderWidth = _rowHeaderLaneCoordinator.ResolveWidth(Owner);
        var detailsHeight = _detailsPresenter.IsVisibleDetails ? _detailsPresenter.DesiredSize.Y : 0f;
        var rowHeight = MathF.Max(0f, finalSize.Y - detailsHeight);
        var horizontalOffset = Owner?.HorizontalOffsetForTesting ?? 0f;

        Log.Debug("[DataGridRow] ArrangeOverride: x={X}, y={Y}, rowHeaderWidth={RowHeaderWidth}, detailsHeight={DetailsHeight}, rowHeight={RowHeight}, horizontalOffset={HorizontalOffset}",
            x, y, rowHeaderWidth, detailsHeight, rowHeight, horizontalOffset);

        _rowHeaderLaneCoordinator.ArrangeHeader(_rowHeader, x + horizontalOffset, y, rowHeaderWidth, rowHeight);

        var frozenCount = Math.Clamp(Owner?.FrozenColumnCount ?? 0, 0, _columns.Count);
        var runningFrozenX = x + rowHeaderWidth + horizontalOffset;
        var runningScrollableX = x + rowHeaderWidth;
        Log.Debug("[DataGridRow] ArrangeOverride: frozenCount={FrozenCount}, runningFrozenX={RunningFrozenX}, runningScrollableX={RunningScrollableX}",
            frozenCount, runningFrozenX, runningScrollableX);

        for (var i = 0; i < _cells.Count; i++)
        {
            var width = i < _columns.Count ? _columns[i].Width : 100f;
            var cellX = i < frozenCount ? runningFrozenX : runningScrollableX;
            Log.Debug("[DataGridRow] ArrangeOverride: arranging cell index={Index} at x={CellX}, width={Width}", i, cellX, width);
            _cells[i].Arrange(new LayoutRect(cellX, y, width, rowHeight));
            if (i < frozenCount)
            {
                runningFrozenX += width;
            }

            runningScrollableX += width;
        }

        _detailsPresenter.Arrange(new LayoutRect(
            x + rowHeaderWidth + horizontalOffset,
            y + rowHeight,
            MathF.Max(0f, finalSize.X - rowHeaderWidth),
            detailsHeight));

        Log.Debug("[DataGridRow] ArrangeOverride returned {FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        var hasStyleDrivenBackground = GetValueSource(BackgroundProperty) != DependencyPropertyValueSource.Default;
        Log.Debug("[DataGridRow] OnRender: hasStyleDrivenBackground={HasStyleDrivenBackground}, IsSelected={IsSelected}", hasStyleDrivenBackground, IsSelected);

        var fill = hasStyleDrivenBackground
            ? Background
            : (IsSelected ? SelectedRowBackground : RowBackground);
        Log.Debug("[DataGridRow] OnRender: fill color R={R} G={G} B={B} A={A}", fill.R, fill.G, fill.B, fill.A);

        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, fill, Opacity);
    }


    private int ResolveCellIndex(Vector2 point)
    {
        Log.Debug("[DataGridRow] ResolveCellIndex called with point={Point}", point);
        for (var i = 0; i < _cells.Count; i++)
        {
            var slot = _cells[i].LayoutSlot;
            var containsPoint = point.X >= slot.X && point.X <= slot.X + slot.Width && point.Y >= slot.Y && point.Y <= slot.Y + slot.Height;
            Log.Debug("[DataGridRow] ResolveCellIndex: checking cell index={Index}, slot={Slot}, containsPoint={ContainsPoint}", i, slot, containsPoint);
            if (containsPoint)
            {
                Log.Debug("[DataGridRow] ResolveCellIndex returned {Index}", i);
                return i;
            }
        }

        var result = _cells.Count > 0 ? 0 : -1;
        Log.Debug("[DataGridRow] ResolveCellIndex: no cell contains point, _cells.Count={CellsCount}, returning {Result}", _cells.Count, result);
        return result;
    }

    internal int ResolveCellIndexAtPoint(Vector2 point)
    {
        Log.Debug("[DataGridRow] ResolveCellIndexAtPoint called with point={Point}", point);
        var result = ResolveCellIndex(point);
        Log.Debug("[DataGridRow] ResolveCellIndexAtPoint returned {Result}", result);
        return result;
    }

    internal bool IsPointInRowHeader(Vector2 point)
    {
        var slot = _rowHeader.LayoutSlot;
        var result = point.X >= slot.X && point.X <= slot.X + slot.Width && point.Y >= slot.Y && point.Y <= slot.Y + slot.Height;
        Log.Debug("[DataGridRow] IsPointInRowHeader called with point={Point}, slot={Slot}, result={Result}", point, slot, result);
        return result;
    }

    private void SyncDetailsPresenter(DataGrid? owner, object? item, bool areDetailsVisible)
    {
        Log.Debug("[DataGridRow] SyncDetailsPresenter called: areDetailsVisible={AreDetailsVisible}, hasTemplate={HasTemplate}",
            areDetailsVisible, owner?.RowDetailsTemplate != null);

        var template = owner?.RowDetailsTemplate;
        var canShowDetails = areDetailsVisible && template != null;
        Log.Debug("[DataGridRow] SyncDetailsPresenter: canShowDetails={CanShowDetails} (areDetailsVisible={AreDetailsVisible} && template={Template})",
            canShowDetails, areDetailsVisible, template?.GetType().Name ?? "null");

        _detailsPresenter.ContentTemplate = template;
        _detailsPresenter.Content = canShowDetails ? item : null;
        _detailsPresenter.IsVisibleDetails = canShowDetails;
        _detailsPresenter.IsVisible = canShowDetails;

        Log.Debug("[DataGridRow] SyncDetailsPresenter: _detailsPresenter updated (content={Content}, isVisibleDetails={IsVisibleDetails}, isVisible={IsVisible})",
            canShowDetails ? "item" : "null", canShowDetails, canShowDetails);
    }
}
