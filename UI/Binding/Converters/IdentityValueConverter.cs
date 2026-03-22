using System;
using System.Globalization;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class IdentityValueConverter : IValueConverter
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<IdentityValueConverter>();

    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        Log.Debug("[IdentityValueConverter] Convert called with value={Value}, targetType={TargetType}, parameter={Parameter}, culture={Culture}", value, targetType, parameter, culture);
        var result = value;
        Log.Debug("[IdentityValueConverter] Convert returning value={Result}", result);
        return result;
    }

    public object? ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture)
    {
        Log.Debug("[IdentityValueConverter] ConvertBack called with value={Value}, targetType={TargetType}, parameter={Parameter}, culture={Culture}", value, targetType, parameter, culture);
        var result = value;
        Log.Debug("[IdentityValueConverter] ConvertBack returning value={Result}", result);
        return result;
    }
}
