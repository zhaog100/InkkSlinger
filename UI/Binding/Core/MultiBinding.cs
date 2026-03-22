using System;
using System.Collections.Generic;
using System.Globalization;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class MultiBinding : BindingBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<MultiBinding>();

    public MultiBinding()
    {
        Log.Debug("[MultiBinding] Constructor entered");
        Log.Debug("[MultiBinding] Constructor exiting");
    }

    public IList<Binding> Bindings { get; } = new List<Binding>();

    public IMultiValueConverter? Converter { get; set; }

    public object? ConverterParameter { get; set; }

    public CultureInfo? ConverterCulture { get; set; }

    public IList<ValidationRule> ValidationRules { get; } = new List<ValidationRule>();

    public bool ValidatesOnDataErrors { get; set; }

    public bool ValidatesOnNotifyDataErrors { get; set; }

    public bool ValidatesOnExceptions { get; set; }

    public string? BindingGroupName { get; set; }

    public UpdateSourceExceptionFilterCallback? UpdateSourceExceptionFilter { get; set; }
}
