using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly struct DataGridCellInfo : IEquatable<DataGridCellInfo>
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridCellInfo>();

    public DataGridCellInfo(object? item, DataGridColumn? column)
    {
        Log.Debug("[DataGridCellInfo] Constructor called with item={Item}, column={Column}", item, column);
        Item = item;
        Column = column;
    }

    public object? Item { get; }

    public DataGridColumn? Column { get; }

    public bool IsValid => Column != null;

    public bool Equals(DataGridCellInfo other)
    {
        var result = Equals(Item, other.Item) && Equals(Column, other.Column);
        Log.Debug("[DataGridCellInfo] Equals(DataGridCellInfo) called with other.Item={OtherItem}, other.Column={OtherColumn}, result={Result}", other.Item, other.Column, result);
        return result;
    }

    public override bool Equals(object? obj)
    {
        var result = obj is DataGridCellInfo other && Equals(other);
        Log.Debug("[DataGridCellInfo] Equals(object) called with obj={Obj}, result={Result}", obj, result);
        return result;
    }

    public override int GetHashCode()
    {
        var result = HashCode.Combine(Item, Column);
        Log.Debug("[DataGridCellInfo] GetHashCode called, returning={HashCode}", result);
        return result;
    }

    public static bool operator ==(DataGridCellInfo left, DataGridCellInfo right)
    {
        var result = left.Equals(right);
        Log.Debug("[DataGridCellInfo] operator== called with left.Item={LeftItem}, left.Column={LeftColumn}, right.Item={RightItem}, right.Column={RightColumn}, result={Result}", left.Item, left.Column, right.Item, right.Column, result);
        return result;
    }

    public static bool operator !=(DataGridCellInfo left, DataGridCellInfo right)
    {
        var result = !left.Equals(right);
        Log.Debug("[DataGridCellInfo] operator!= called with left.Item={LeftItem}, left.Column={LeftColumn}, right.Item={RightItem}, right.Column={RightColumn}, result={Result}", left.Item, left.Column, right.Item, right.Column, result);
        return result;
    }
}