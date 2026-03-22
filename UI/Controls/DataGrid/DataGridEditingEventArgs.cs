using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class DataGridAutoGeneratingColumnEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridAutoGeneratingColumnEventArgs>();

    public DataGridAutoGeneratingColumnEventArgs(string propertyName, Type propertyType, DataGridColumn column)
    {
        Log.Debug("[DataGridAutoGeneratingColumnEventArgs] Constructor called with propertyName={PropertyName}, propertyType={PropertyType}, column={Column}", propertyName, propertyType, column);
        PropertyName = propertyName;
        PropertyType = propertyType;
        Column = column;
    }

    public string PropertyName { get; }

    public Type PropertyType { get; }

    public DataGridColumn Column { get; set; }

    public bool Cancel { get; set; }
}

public sealed class SelectedCellsChangedEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SelectedCellsChangedEventArgs>();

    public SelectedCellsChangedEventArgs(IReadOnlyList<DataGridCellInfo> removedCells, IReadOnlyList<DataGridCellInfo> addedCells)
    {
        Log.Debug("[SelectedCellsChangedEventArgs] Constructor called with removedCells count={RemovedCellsCount}, addedCells count={AddedCellsCount}", removedCells.Count, addedCells.Count);
        RemovedCells = removedCells;
        AddedCells = addedCells;
    }

    public IReadOnlyList<DataGridCellInfo> RemovedCells { get; }

    public IReadOnlyList<DataGridCellInfo> AddedCells { get; }
}

public sealed class DataGridBeginningEditEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridBeginningEditEventArgs>();

    public DataGridBeginningEditEventArgs(object? item, int rowIndex, DataGridColumn column, int columnIndex, DataGridEditTriggerSource triggerSource)
    {
        Log.Debug("[DataGridBeginningEditEventArgs] Constructor called with item={Item}, rowIndex={RowIndex}, column={Column}, columnIndex={ColumnIndex}, triggerSource={TriggerSource}", item, rowIndex, column, columnIndex, triggerSource);
        Item = item;
        RowIndex = rowIndex;
        Column = column;
        ColumnIndex = columnIndex;
        TriggerSource = triggerSource;
    }

    public object? Item { get; }

    public int RowIndex { get; }

    public DataGridColumn Column { get; }

    public int ColumnIndex { get; }

    public DataGridEditTriggerSource TriggerSource { get; }

    public bool Cancel { get; set; }
}

public sealed class DataGridPreparingCellForEditEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridPreparingCellForEditEventArgs>();

    public DataGridPreparingCellForEditEventArgs(object? item, int rowIndex, DataGridColumn column, int columnIndex, UIElement editingElement)
    {
        Log.Debug("[DataGridPreparingCellForEditEventArgs] Constructor called with item={Item}, rowIndex={RowIndex}, column={Column}, columnIndex={ColumnIndex}, editingElement={EditingElement}", item, rowIndex, column, columnIndex, editingElement);
        Item = item;
        RowIndex = rowIndex;
        Column = column;
        ColumnIndex = columnIndex;
        EditingElement = editingElement;
    }

    public object? Item { get; }

    public int RowIndex { get; }

    public DataGridColumn Column { get; }

    public int ColumnIndex { get; }

    public UIElement EditingElement { get; }
}

public sealed class DataGridCellEditEndingEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridCellEditEndingEventArgs>();

    public DataGridCellEditEndingEventArgs(object? item, int rowIndex, DataGridColumn column, int columnIndex, UIElement editingElement, DataGridEditAction editAction)
    {
        Log.Debug("[DataGridCellEditEndingEventArgs] Constructor called with item={Item}, rowIndex={RowIndex}, column={Column}, columnIndex={ColumnIndex}, editingElement={EditingElement}, editAction={EditAction}", item, rowIndex, column, columnIndex, editingElement, editAction);
        Item = item;
        RowIndex = rowIndex;
        Column = column;
        ColumnIndex = columnIndex;
        EditingElement = editingElement;
        EditAction = editAction;
    }

    public object? Item { get; }

    public int RowIndex { get; }

    public DataGridColumn Column { get; }

    public int ColumnIndex { get; }

    public UIElement EditingElement { get; }

    public DataGridEditAction EditAction { get; }

    public bool Cancel { get; set; }
}

public sealed class DataGridRowEditEndingEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridRowEditEndingEventArgs>();

    public DataGridRowEditEndingEventArgs(object? item, int rowIndex, DataGridEditAction editAction)
    {
        Log.Debug("[DataGridRowEditEndingEventArgs] Constructor called with item={Item}, rowIndex={RowIndex}, editAction={EditAction}", item, rowIndex, editAction);
        Item = item;
        RowIndex = rowIndex;
        EditAction = editAction;
    }

    public object? Item { get; }

    public int RowIndex { get; }

    public DataGridEditAction EditAction { get; }

    public bool Cancel { get; set; }
}