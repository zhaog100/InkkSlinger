using System;
using System.Globalization;
using InkkSlinger.Logging;

namespace InkkSlinger;

public interface IMultiValueConverter
{
    object? Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture);

    object?[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture);
}

public static class IMultiValueConverterExtensions
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<IMultiValueConverter>();
    public static object? LogConvert(
        this IMultiValueConverter converter,
        object?[] values,
        Type targetType,
        object? parameter,
        CultureInfo culture)
    {
        Log.Debug(
            "[IMultiValueConverter] Convert entry: values={Values}, targetType={TargetType}, parameter={Parameter}, culture={Culture}",
            values,
            targetType,
            parameter,
            culture);

        var result = converter.Convert(values, targetType, parameter, culture);

        Log.Debug(
            "[IMultiValueConverter] Convert exit: result={Result}",
            result);

        return result;
    }

    public static object?[] LogConvertBack(
        this IMultiValueConverter converter,
        object? value,
        Type[] targetTypes,
        object? parameter,
        CultureInfo culture)
    {
        Log.Debug(
            "[IMultiValueConverter] ConvertBack entry: value={Value}, targetTypes={TargetTypes}, parameter={Parameter}, culture={Culture}",
            value,
            targetTypes,
            parameter,
            culture);

        var result = converter.ConvertBack(value, targetTypes, parameter, culture);

        Log.Debug(
            "[IMultiValueConverter] ConvertBack exit: result={Result}",
            result);

        return result;
    }
}
