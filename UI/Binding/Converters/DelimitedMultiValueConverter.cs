using System;
using System.Globalization;
using System.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class DelimitedMultiValueConverter : IMultiValueConverter
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DelimitedMultiValueConverter>();

    public string Separator { get; set; } = "|";

    public object? Convert(object?[] values, Type targetType, object? parameter, CultureInfo culture)
    {
        Log.Debug("[DelimitedMultiValueConverter] Convert entry: values.Length={ValuesLength}, targetType={TargetType}, parameter={Parameter}, culture={CultureName}",
            values?.Length ?? -1, targetType?.FullName, parameter, culture?.Name);

        if (values == null)
        {
            Log.Warning("[DelimitedMultiValueConverter] Convert early return: values is null");
            return string.Empty;
        }

        if (values.Length == 0)
        {
            Log.Debug("[DelimitedMultiValueConverter] Convert early return: values is empty");
            return string.Empty;
        }

        string separator;
        try
        {
            separator = Separator ?? "|";
            Log.Debug("[DelimitedMultiValueConverter] Convert using separator={Separator}", separator);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DelimitedMultiValueConverter] Convert failed to get Separator, using fallback");
            separator = "|";
        }

        object?[] safeValues = values;
        if (safeValues.Any(v => v == null))
        {
            Log.Debug("[DelimitedMultiValueConverter] Convert: some values are null, using null-safe conversion");
            safeValues = values.Select(v => v?.ToString() ?? string.Empty).ToArray();
        }
        else
        {
            Log.Debug("[DelimitedMultiValueConverter] Convert: all values are non-null");
        }

        var result = string.Join(separator, safeValues.Select(v => v?.ToString() ?? string.Empty));
        Log.Information("[DelimitedMultiValueConverter] Convert completed: result={Result}", result);
        return result;
    }

    public object?[] ConvertBack(object? value, Type[] targetTypes, object? parameter, CultureInfo culture)
    {
        Log.Debug("[DelimitedMultiValueConverter] ConvertBack entry: value={Value}, targetTypes.Length={TargetTypesLength}, parameter={Parameter}, culture={CultureName}",
            value, targetTypes?.Length ?? -1, parameter, culture?.Name);

        if (targetTypes == null)
        {
            Log.Warning("[DelimitedMultiValueConverter] ConvertBack early return: targetTypes is null");
            return Array.Empty<object?>();
        }

        if (targetTypes.Length == 0)
        {
            Log.Debug("[DelimitedMultiValueConverter] ConvertBack early return: targetTypes is empty");
            return Array.Empty<object?>();
        }

        var text = value?.ToString() ?? string.Empty;
        Log.Debug("[DelimitedMultiValueConverter] ConvertBack: text={Text}", text);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[DelimitedMultiValueConverter] ConvertBack: text is empty, returning empty strings");
            var emptyResult = new object?[targetTypes.Length];
            for (var i = 0; i < targetTypes.Length; i++)
            {
                emptyResult[i] = string.Empty;
            }
            return emptyResult;
        }

        string separator;
        try
        {
            separator = Separator ?? "|";
            Log.Debug("[DelimitedMultiValueConverter] ConvertBack using separator={Separator}", separator);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DelimitedMultiValueConverter] ConvertBack failed to get Separator, using fallback");
            separator = "|";
        }

        string[] parts;
        try
        {
            parts = text.Split(new[] { separator }, StringSplitOptions.None);
            Log.Debug("[DelimitedMultiValueConverter] ConvertBack: split into {PartsLength} parts", parts.Length);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[DelimitedMultiValueConverter] ConvertBack failed to split text, returning empty result");
            var errorResult = new object?[targetTypes.Length];
            for (var i = 0; i < targetTypes.Length; i++)
            {
                errorResult[i] = string.Empty;
            }
            return errorResult;
        }

        var result = new object?[targetTypes.Length];
        for (var i = 0; i < targetTypes.Length; i++)
        {
            if (i < parts.Length)
            {
                result[i] = parts[i];
                Log.Debug("[DelimitedMultiValueConverter] ConvertBack: result[{Index}] = {Value}", i, result[i]);
            }
            else
            {
                result[i] = string.Empty;
                Log.Debug("[DelimitedMultiValueConverter] ConvertBack: result[{Index}] = string.Empty (no part available)", i);
            }
        }

        Log.Information("[DelimitedMultiValueConverter] ConvertBack completed: returning {ResultLength} values", result.Length);
        return result;
    }
}
