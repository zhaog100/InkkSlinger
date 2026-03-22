using System.ComponentModel;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class SortDescription
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SortDescription>();

    public SortDescription()
    {
        Log.Debug("[SortDescription] Default constructor entry");
        Log.Information("[SortDescription] SortDescription created with default values: PropertyName={PropertyName}, Direction={Direction}", PropertyName, Direction);
    }

    public SortDescription(string propertyName, ListSortDirection direction)
    {
        Log.Debug("[SortDescription] Parameterized constructor entry with propertyName={PropertyName}, direction={Direction}", propertyName, direction);
        PropertyName = propertyName;
        Direction = direction;
        Log.Information("[SortDescription] SortDescription created: PropertyName={PropertyName}, Direction={Direction}", PropertyName, Direction);
    }

    public string PropertyName
    {
        get
        {
            Log.Debug("[SortDescription] PropertyName getter returning {PropertyName}", _propertyName);
            return _propertyName;
        }
        set
        {
            Log.Debug("[SortDescription] PropertyName setter changing from {OldPropertyName} to {NewPropertyName}", _propertyName, value);
            _propertyName = value;
            Log.Debug("[SortDescription] PropertyName setter completed, new value: {PropertyName}", _propertyName);
        }
    }

    private string _propertyName = string.Empty;

    public ListSortDirection Direction
    {
        get
        {
            Log.Debug("[SortDescription] Direction getter returning {Direction}", _direction);
            return _direction;
        }
        set
        {
            Log.Debug("[SortDescription] Direction setter changing from {OldDirection} to {NewDirection}", _direction, value);
            _direction = value;
            Log.Debug("[SortDescription] Direction setter completed, new value: {Direction}", _direction);
        }
    }

    private ListSortDirection _direction = ListSortDirection.Ascending;
}
