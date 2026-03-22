using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class AnimationTimeline : Timeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<AnimationTimeline>();

    public string TargetName { get; set; } = string.Empty;

    public string TargetProperty { get; set; } = string.Empty;

    internal abstract object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress);
}

public sealed class DoubleAnimation : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DoubleAnimation>();

    public float? From { get; set; }

    public float? To { get; set; }

    public float? By { get; set; }

    public IEasingFunction? EasingFunction { get; set; }

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[DoubleAnimation] GetCurrentValue called with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}",
            defaultOriginValue, defaultDestinationValue, progress);

        var eased = EasingFunction?.Ease(progress) ?? progress;
        Log.Debug("[DoubleAnimation] Easing applied: progress={Progress}, eased={Eased}", progress, eased);

        var from = From ?? ConvertToSingle(defaultOriginValue);
        Log.Debug("[DoubleAnimation] From value resolved: From={From}, resolvedFrom={ResolvedFrom}", From, from);

        var to = ResolveToValue(from, defaultDestinationValue);
        Log.Debug("[DoubleAnimation] To value resolved: to={To}", to);

        var result = MathHelper.Lerp(from, to, eased);
        Log.Debug("[DoubleAnimation] GetCurrentValue returning: {Result}", result);

        return result;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[DoubleAnimation] ResolveNaturalDuration called");

        if (Duration.HasTimeSpan)
        {
            var duration = Duration.TimeSpan!.Value;
            Log.Debug("[DoubleAnimation] ResolveNaturalDuration returning explicit duration={Duration}", duration);
            return duration;
        }

        var defaultDuration = TimeSpan.FromSeconds(0.3);
        Log.Debug("[DoubleAnimation] ResolveNaturalDuration returning default duration={Duration}", defaultDuration);
        return defaultDuration;
    }

    private float ResolveToValue(float from, object? defaultDestinationValue)
    {
        Log.Debug("[DoubleAnimation] ResolveToValue called with from={From}, defaultDestinationValue={DefaultDestinationValue}", from, defaultDestinationValue);

        if (To.HasValue)
        {
            var result = To.Value;
            Log.Debug("[DoubleAnimation] ResolveToValue using To.Value={ToValue}", result);
            return result;
        }

        if (By.HasValue)
        {
            var result = from + By.Value;
            Log.Debug("[DoubleAnimation] ResolveToValue using By: from={From}, By={By}, result={Result}", from, By.Value, result);
            return result;
        }

        var fallback = ConvertToSingle(defaultDestinationValue);
        Log.Debug("[DoubleAnimation] ResolveToValue falling back to ConvertToSingle: defaultDestinationValue={DefaultDestinationValue}, fallback={Fallback}",
            defaultDestinationValue, fallback);
        return fallback;
    }

    private static float ConvertToSingle(object? value)
    {
        Log.Debug("[DoubleAnimation] ConvertToSingle called with value={Value}", value);

        var result = value switch
        {
            float f => f,
            double d => (float)d,
            int i => i,
            _ => 0f
        };

        Log.Debug("[DoubleAnimation] ConvertToSingle returning: {Result}", result);
        return result;
    }
}

public sealed class ColorAnimation : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ColorAnimation>();

    public Microsoft.Xna.Framework.Color? From { get; set; }

    public Microsoft.Xna.Framework.Color? To { get; set; }

    public IEasingFunction? EasingFunction { get; set; }

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[ColorAnimation] GetCurrentValue called with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}",
            defaultOriginValue, defaultDestinationValue, progress);

        var eased = EasingFunction?.Ease(progress) ?? progress;
        Log.Debug("[ColorAnimation] Easing applied: progress={Progress}, eased={Eased}", progress, eased);

        var from = From ?? ConvertToColor(defaultOriginValue);
        Log.Debug("[ColorAnimation] From value resolved: From={From}, resolvedFrom={ResolvedFrom}", From, from);

        var to = To ?? ConvertToColor(defaultDestinationValue);
        Log.Debug("[ColorAnimation] To value resolved: To={To}, resolvedTo={ResolvedTo}", To, to);

        var result = Microsoft.Xna.Framework.Color.Lerp(from, to, eased);
        Log.Debug("[ColorAnimation] GetCurrentValue returning: {Result}", result);

        return result;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[ColorAnimation] ResolveNaturalDuration called");

        if (Duration.HasTimeSpan)
        {
            var duration = Duration.TimeSpan!.Value;
            Log.Debug("[ColorAnimation] ResolveNaturalDuration returning explicit duration={Duration}", duration);
            return duration;
        }

        var defaultDuration = TimeSpan.FromSeconds(0.3);
        Log.Debug("[ColorAnimation] ResolveNaturalDuration returning default duration={Duration}", defaultDuration);
        return defaultDuration;
    }

    private static Microsoft.Xna.Framework.Color ConvertToColor(object? value)
    {
        Log.Debug("[ColorAnimation] ConvertToColor called with value={Value}", value);

        var result = value is Microsoft.Xna.Framework.Color c ? c : Microsoft.Xna.Framework.Color.Transparent;
        Log.Debug("[ColorAnimation] ConvertToColor returning: {Result}", result);

        return result;
    }
}
