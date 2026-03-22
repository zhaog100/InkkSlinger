using InkkSlinger.Logging;

namespace InkkSlinger;

public class TabItem : ContentControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TabItem>();

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(string),
            typeof(TabItem),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty IsSelectedProperty =
        DependencyProperty.Register(
            nameof(IsSelected),
            typeof(bool),
            typeof(TabItem),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public string Header
    {
        get
        {
            Log.Debug("[TabItem] Header getter called");
            var value = GetValue<string>(HeaderProperty) ?? string.Empty;
            Log.Debug("[TabItem] Header getter returning value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabItem] Header setter called with value={Value}", value);
            SetValue(HeaderProperty, value);
            Log.Debug("[TabItem] Header setter completed");
        }
    }

    public new bool IsSelected
    {
        get
        {
            Log.Debug("[TabItem] IsSelected getter called");
            var value = GetValue<bool>(IsSelectedProperty);
            Log.Debug("[TabItem] IsSelected getter returning value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[TabItem] IsSelected setter called with value={Value}", value);
            SetValue(IsSelectedProperty, value);
            Log.Debug("[TabItem] IsSelected setter completed");
        }
    }
}