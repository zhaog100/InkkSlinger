using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class GroupStyle
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<GroupStyle>();

    private DataTemplate? _headerTemplate;
    private string? _headerStringFormat;

    public DataTemplate? HeaderTemplate
    {
        get
        {
            Log.Debug("[GroupStyle] HeaderTemplate getter called, returning value={Value}", _headerTemplate);
            return _headerTemplate;
        }
        set
        {
            Log.Debug("[GroupStyle] HeaderTemplate setter called with value={Value}", value);
            _headerTemplate = value;
        }
    }

    public string? HeaderStringFormat
    {
        get
        {
            Log.Debug("[GroupStyle] HeaderStringFormat getter called, returning value={Value}", _headerStringFormat);
            return _headerStringFormat;
        }
        set
        {
            Log.Debug("[GroupStyle] HeaderStringFormat setter called with value={Value}", value);
            _headerStringFormat = value;
        }
    }
}
