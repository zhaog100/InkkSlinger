using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class PriorityBinding : BindingBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PriorityBinding>();

    public IList<Binding> Bindings { get; } = new List<Binding>();

    public string? BindingGroupName
    {
        get => _bindingGroupName;
        set
        {
            Log.Debug("[PriorityBinding] Setting BindingGroupName from '{OldValue}' to '{NewValue}'", _bindingGroupName, value);
            _bindingGroupName = value;
        }
    }

    public UpdateSourceExceptionFilterCallback? UpdateSourceExceptionFilter
    {
        get => _updateSourceExceptionFilter;
        set
        {
            Log.Debug("[PriorityBinding] Setting UpdateSourceExceptionFilter from '{OldValue}' to '{NewValue}'",
                _updateSourceExceptionFilter != null ? "Set" : "Null",
                value != null ? "Set" : "Null");
            _updateSourceExceptionFilter = value;
        }
    }

    private string? _bindingGroupName;
    private UpdateSourceExceptionFilterCallback? _updateSourceExceptionFilter;
}
