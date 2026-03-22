using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class ImplicitStylePolicy
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(ImplicitStylePolicy));

    public static bool ShouldApply(Style? currentStyle, Style? trackedImplicitStyle)
    {
        Log.Debug("[ImplicitStylePolicy] ShouldApply called with currentStyle={CurrentStyle}, trackedImplicitStyle={TrackedImplicitStyle}", currentStyle, trackedImplicitStyle);

        if (currentStyle == null)
        {
            Log.Debug("[ImplicitStylePolicy] ShouldApply early return: currentStyle is null, returning true");
            return true;
        }

        var result = trackedImplicitStyle != null && ReferenceEquals(currentStyle, trackedImplicitStyle);
        Log.Debug("[ImplicitStylePolicy] ShouldApply returning {Result}", result);
        return result;
    }

    public static bool ShouldApply(Style? currentStyle, Style? trackedImplicitStyle, Style? fallbackStyle)
    {
        Log.Debug("[ImplicitStylePolicy] ShouldApply overload called with currentStyle={CurrentStyle}, trackedImplicitStyle={TrackedImplicitStyle}, fallbackStyle={FallbackStyle}", currentStyle, trackedImplicitStyle, fallbackStyle);

        var shouldApplyTracked = ShouldApply(currentStyle, trackedImplicitStyle);
        if (shouldApplyTracked)
        {
            Log.Debug("[ImplicitStylePolicy] ShouldApply overload: tracked implicit style applies, returning true");
            return true;
        }

        var result = fallbackStyle != null && ReferenceEquals(currentStyle, fallbackStyle);
        Log.Debug("[ImplicitStylePolicy] ShouldApply overload returning {Result}", result);
        return result;
    }

    public static bool CanClearImplicit(Style? currentStyle, Style? trackedImplicitStyle)
    {
        Log.Debug("[ImplicitStylePolicy] CanClearImplicit called with currentStyle={CurrentStyle}, trackedImplicitStyle={TrackedImplicitStyle}", currentStyle, trackedImplicitStyle);

        var result = trackedImplicitStyle != null && ReferenceEquals(currentStyle, trackedImplicitStyle);
        Log.Debug("[ImplicitStylePolicy] CanClearImplicit returning {Result}", result);
        return result;
    }
}
