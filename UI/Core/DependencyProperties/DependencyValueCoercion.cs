using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class DependencyValueCoercion
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(DependencyValueCoercion));

    public static bool TryCoerce(object? value, Type targetType, out object? coerced)
    {
        Log.Debug("[DependencyValueCoercion] TryCoerce entry: value={Value}, targetType={TargetType}", value, targetType);

        coerced = value;

        if (value == null)
        {
            Log.Debug("[DependencyValueCoercion] TryCoerce early return: value is null, returning true");
            return true;
        }

        var effectiveTargetType = Nullable.GetUnderlyingType(targetType) ?? targetType;
        Log.Debug("[DependencyValueCoercion] TryCoerce effectiveTargetType={EffectiveTargetType}", effectiveTargetType);

        if (effectiveTargetType.IsInstanceOfType(value))
        {
            Log.Debug("[DependencyValueCoercion] TryCoerce early return: value is instance of target type, returning true");
            return true;
        }

        if (effectiveTargetType == typeof(Color) && value is Brush brush)
        {
            coerced = brush.ToColor();
            Log.Debug("[DependencyValueCoercion] TryCoerce branch: coerced Color from Brush, returning true");
            return true;
        }

        if (effectiveTargetType == typeof(Brush) && value is Color color)
        {
            coerced = new SolidColorBrush(color);
            Log.Debug("[DependencyValueCoercion] TryCoerce branch: coerced Brush from Color, returning true");
            return true;
        }

        Log.Debug("[DependencyValueCoercion] TryCoerce final return: no coercion path available, returning false");
        return false;
    }
}