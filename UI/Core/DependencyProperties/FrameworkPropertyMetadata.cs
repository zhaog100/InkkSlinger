using InkkSlinger.Logging;

namespace InkkSlinger;

public class FrameworkPropertyMetadata
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<FrameworkPropertyMetadata>();

    public FrameworkPropertyMetadata(
        object? defaultValue = null,
        FrameworkPropertyMetadataOptions options = FrameworkPropertyMetadataOptions.None,
        PropertyChangedCallback? propertyChangedCallback = null,
        CoerceValueCallback? coerceValueCallback = null)
    {
        Log.Debug("[FrameworkPropertyMetadata] Constructor entry with defaultValue={DefaultValue}, options={Options}, propertyChangedCallback={HasPropertyChangedCallback}, coerceValueCallback={HasCoerceValueCallback}",
            defaultValue, options, propertyChangedCallback != null, coerceValueCallback != null);

        DefaultValue = defaultValue;
        Options = options;
        PropertyChangedCallback = propertyChangedCallback;
        CoerceValueCallback = coerceValueCallback;

        Log.Debug("[FrameworkPropertyMetadata] Constructor exit, DefaultValue={DefaultValue}, Options={Options}",
            DefaultValue, Options);
    }

    public object? DefaultValue { get; }

    public FrameworkPropertyMetadataOptions Options { get; }

    public PropertyChangedCallback? PropertyChangedCallback { get; }

    public CoerceValueCallback? CoerceValueCallback { get; }

    public bool Inherits
    {
        get
        {
            var result = (Options & FrameworkPropertyMetadataOptions.Inherits) != 0;
            Log.Debug("[FrameworkPropertyMetadata] Inherits accessed, returning={Result}", result);
            return result;
        }
    }

    public bool AffectsMeasure
    {
        get
        {
            var result = (Options & FrameworkPropertyMetadataOptions.AffectsMeasure) != 0;
            Log.Debug("[FrameworkPropertyMetadata] AffectsMeasure accessed, returning={Result}", result);
            return result;
        }
    }

    public bool AffectsArrange
    {
        get
        {
            var result = (Options & FrameworkPropertyMetadataOptions.AffectsArrange) != 0;
            Log.Debug("[FrameworkPropertyMetadata] AffectsArrange accessed, returning={Result}", result);
            return result;
        }
    }

    public bool AffectsRender
    {
        get
        {
            var result = (Options & FrameworkPropertyMetadataOptions.AffectsRender) != 0;
            Log.Debug("[FrameworkPropertyMetadata] AffectsRender accessed, returning={Result}", result);
            return result;
        }
    }

    public bool BindsTwoWayByDefault
    {
        get
        {
            var result = (Options & FrameworkPropertyMetadataOptions.BindsTwoWayByDefault) != 0;
            Log.Debug("[FrameworkPropertyMetadata] BindsTwoWayByDefault accessed, returning={Result}", result);
            return result;
        }
    }

    public bool VisibilityAffectsMeasure
    {
        get
        {
            var result = (Options & FrameworkPropertyMetadataOptions.VisibilityAffectsMeasure) != 0;
            Log.Debug("[FrameworkPropertyMetadata] VisibilityAffectsMeasure accessed, returning={Result}", result);
            return result;
        }
    }
}
