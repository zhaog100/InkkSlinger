using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class PointAnimation : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PointAnimation>();

    public Vector2? From { get; set; }

    public Vector2? To { get; set; }

    public Vector2? By { get; set; }

    public IEasingFunction? EasingFunction { get; set; }

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[PointAnimation] GetCurrentValue entered with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}", defaultOriginValue, defaultDestinationValue, progress);
        var eased = EasingFunction?.Ease(progress) ?? progress;
        Log.Debug("[PointAnimation] Easing applied: eased={Eased}", eased);
        var from = From ?? ConvertToPoint(defaultOriginValue);
        Log.Debug("[PointAnimation] From resolved: from={From}", from);
        var to = ResolveToValue(from, defaultDestinationValue);
        Log.Debug("[PointAnimation] To resolved: to={To}", to);
        var result = Vector2.Lerp(from, to, Math.Clamp(eased, 0f, 1f));
        Log.Debug("[PointAnimation] GetCurrentValue exiting with result={Result}", result);
        return result;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[PointAnimation] ResolveNaturalDuration entered");
        if (Duration.HasTimeSpan)
        {
            Log.Debug("[PointAnimation] ResolveNaturalDuration: using Duration.TimeSpan={TimeSpan}", Duration.TimeSpan.Value);
            return Duration.TimeSpan!.Value;
        }

        Log.Debug("[PointAnimation] ResolveNaturalDuration: using default 0.3 seconds");
        return TimeSpan.FromSeconds(0.3);
    }

    private Vector2 ResolveToValue(Vector2 from, object? defaultDestinationValue)
    {
        Log.Debug("[PointAnimation] ResolveToValue entered with from={From}, defaultDestinationValue={DefaultDestinationValue}", from, defaultDestinationValue);
        if (To.HasValue)
        {
            Log.Debug("[PointAnimation] ResolveToValue: To.HasValue is true, returning To.Value={ToValue}", To.Value);
            return To.Value;
        }

        if (By.HasValue)
        {
            var result = from + By.Value;
            Log.Debug("[PointAnimation] ResolveToValue: By.HasValue is true, returning from + By.Value={Result}", result);
            return result;
        }

        var converted = ConvertToPoint(defaultDestinationValue);
        Log.Debug("[PointAnimation] ResolveToValue: falling back to ConvertToPoint, result={Converted}", converted);
        return converted;
    }

    private static Vector2 ConvertToPoint(object? value)
    {
        Log.Debug("[PointAnimation] ConvertToPoint entered with value={Value}", value);
        var result = value is Vector2 point ? point : Vector2.Zero;
        Log.Debug("[PointAnimation] ConvertToPoint: value is Vector2={IsVector2}, result={Result}", value is Vector2, result);
        return result;
    }
}

public sealed class ThicknessAnimation : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ThicknessAnimation>();

    public Thickness? From { get; set; }

    public Thickness? To { get; set; }

    public Thickness? By { get; set; }

    public IEasingFunction? EasingFunction { get; set; }

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[ThicknessAnimation] GetCurrentValue entered with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}", defaultOriginValue, defaultDestinationValue, progress);
        var eased = EasingFunction?.Ease(progress) ?? progress;
        Log.Debug("[ThicknessAnimation] Easing applied: eased={Eased}", eased);
        var from = From ?? ConvertToThickness(defaultOriginValue);
        Log.Debug("[ThicknessAnimation] From resolved: from={From}", from);
        var to = ResolveToValue(from, defaultDestinationValue);
        Log.Debug("[ThicknessAnimation] To resolved: to={To}", to);
        var result = LerpThickness(from, to, Math.Clamp(eased, 0f, 1f));
        Log.Debug("[ThicknessAnimation] GetCurrentValue exiting with result={Result}", result);
        return result;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[ThicknessAnimation] ResolveNaturalDuration entered");
        if (Duration.HasTimeSpan)
        {
            Log.Debug("[ThicknessAnimation] ResolveNaturalDuration: using Duration.TimeSpan={TimeSpan}", Duration.TimeSpan.Value);
            return Duration.TimeSpan!.Value;
        }

        Log.Debug("[ThicknessAnimation] ResolveNaturalDuration: using default 0.3 seconds");
        return TimeSpan.FromSeconds(0.3);
    }

    private Thickness ResolveToValue(Thickness from, object? defaultDestinationValue)
    {
        Log.Debug("[ThicknessAnimation] ResolveToValue entered with from={From}, defaultDestinationValue={DefaultDestinationValue}", from, defaultDestinationValue);
        if (To.HasValue)
        {
            Log.Debug("[ThicknessAnimation] ResolveToValue: To.HasValue is true, returning To.Value={ToValue}", To.Value);
            return To.Value;
        }

        if (By.HasValue)
        {
            var delta = By.Value;
            var result = new Thickness(
                from.Left + delta.Left,
                from.Top + delta.Top,
                from.Right + delta.Right,
                from.Bottom + delta.Bottom);
            Log.Debug("[ThicknessAnimation] ResolveToValue: By.HasValue is true, returning from + By.Value={Result}", result);
            return result;
        }

        var converted = ConvertToThickness(defaultDestinationValue);
        Log.Debug("[ThicknessAnimation] ResolveToValue: falling back to ConvertToThickness, result={Converted}", converted);
        return converted;
    }

    private static Thickness ConvertToThickness(object? value)
    {
        Log.Debug("[ThicknessAnimation] ConvertToThickness entered with value={Value}", value);
        var result = value is Thickness thickness ? thickness : Thickness.Empty;
        Log.Debug("[ThicknessAnimation] ConvertToThickness: value is Thickness={IsThickness}, result={Result}", value is Thickness, result);
        return result;
    }

    internal static Thickness LerpThickness(Thickness from, Thickness to, float progress)
    {
        Log.Debug("[ThicknessAnimation] LerpThickness entered with from={From}, to={To}, progress={Progress}", from, to, progress);
        var result = new Thickness(
            MathHelper.Lerp(from.Left, to.Left, progress),
            MathHelper.Lerp(from.Top, to.Top, progress),
            MathHelper.Lerp(from.Right, to.Right, progress),
            MathHelper.Lerp(from.Bottom, to.Bottom, progress));
        Log.Debug("[ThicknessAnimation] LerpThickness exiting with result={Result}", result);
        return result;
    }
}

public abstract class PointKeyFrame
{
    protected PointKeyFrame(Vector2 value, KeyTime keyTime)
    {
        Value = value;
        KeyTime = keyTime;
    }

    public Vector2 Value { get; set; }

    public KeyTime KeyTime { get; set; }

    internal abstract Vector2 InterpolateValue(Vector2 baseValue, float keyFrameProgress);
}

public sealed class LinearPointKeyFrame : PointKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<LinearPointKeyFrame>();

    public LinearPointKeyFrame()
        : this(Vector2.Zero, TimeSpan.Zero)
    {
    }

    public LinearPointKeyFrame(Vector2 value, TimeSpan keyTime)
        : base(value, keyTime)
    {
    }

    internal override Vector2 InterpolateValue(Vector2 baseValue, float keyFrameProgress)
    {
        Log.Debug("[LinearPointKeyFrame] InterpolateValue entered with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var clampedProgress = Math.Clamp(keyFrameProgress, 0f, 1f);
        var result = Vector2.Lerp(baseValue, Value, clampedProgress);
        Log.Debug("[LinearPointKeyFrame] InterpolateValue exiting with result={Result}", result);
        return result;
    }
}

public sealed class DiscretePointKeyFrame : PointKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DiscretePointKeyFrame>();

    public DiscretePointKeyFrame()
        : this(Vector2.Zero, TimeSpan.Zero)
    {
    }

    public DiscretePointKeyFrame(Vector2 value, TimeSpan keyTime)
        : base(value, keyTime)
    {
    }

    internal override Vector2 InterpolateValue(Vector2 baseValue, float keyFrameProgress)
    {
        Log.Debug("[DiscretePointKeyFrame] InterpolateValue entered with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var result = keyFrameProgress < 1f ? baseValue : Value;
        Log.Debug("[DiscretePointKeyFrame] InterpolateValue: keyFrameProgress < 1f={Condition}, returning {Result}", keyFrameProgress < 1f, result);
        return result;
    }
}

public sealed class SplinePointKeyFrame : PointKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SplinePointKeyFrame>();

    public SplinePointKeyFrame()
        : this(Vector2.Zero, TimeSpan.Zero)
    {
    }

    public SplinePointKeyFrame(Vector2 value, TimeSpan keyTime)
        : base(value, keyTime)
    {
    }

    public IEasingFunction? KeySpline { get; set; }

    internal override Vector2 InterpolateValue(Vector2 baseValue, float keyFrameProgress)
    {
        Log.Debug("[SplinePointKeyFrame] InterpolateValue entered with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var t = KeySpline?.Ease(keyFrameProgress) ?? keyFrameProgress;
        Log.Debug("[SplinePointKeyFrame] InterpolateValue: KeySplineEase applied: t={T}", t);
        var result = Vector2.Lerp(baseValue, Value, Math.Clamp(t, 0f, 1f));
        Log.Debug("[SplinePointKeyFrame] InterpolateValue exiting with result={Result}", result);
        return result;
    }
}

public abstract class ThicknessKeyFrame
{
    protected ThicknessKeyFrame(Thickness value, KeyTime keyTime)
    {
        Value = value;
        KeyTime = keyTime;
    }

    public Thickness Value { get; set; }

    public KeyTime KeyTime { get; set; }

    internal abstract Thickness InterpolateValue(Thickness baseValue, float keyFrameProgress);
}

public sealed class LinearThicknessKeyFrame : ThicknessKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<LinearThicknessKeyFrame>();

    public LinearThicknessKeyFrame()
        : this(Thickness.Empty, TimeSpan.Zero)
    {
    }

    public LinearThicknessKeyFrame(Thickness value, TimeSpan keyTime)
        : base(value, keyTime)
    {
    }

    internal override Thickness InterpolateValue(Thickness baseValue, float keyFrameProgress)
    {
        Log.Debug("[LinearThicknessKeyFrame] InterpolateValue entered with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var clampedProgress = Math.Clamp(keyFrameProgress, 0f, 1f);
        var result = ThicknessAnimation.LerpThickness(baseValue, Value, clampedProgress);
        Log.Debug("[LinearThicknessKeyFrame] InterpolateValue exiting with result={Result}", result);
        return result;
    }
}

public sealed class DiscreteThicknessKeyFrame : ThicknessKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DiscreteThicknessKeyFrame>();

    public DiscreteThicknessKeyFrame()
        : this(Thickness.Empty, TimeSpan.Zero)
    {
    }

    public DiscreteThicknessKeyFrame(Thickness value, TimeSpan keyTime)
        : base(value, keyTime)
    {
    }

    internal override Thickness InterpolateValue(Thickness baseValue, float keyFrameProgress)
    {
        Log.Debug("[DiscreteThicknessKeyFrame] InterpolateValue entered with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var result = keyFrameProgress < 1f ? baseValue : Value;
        Log.Debug("[DiscreteThicknessKeyFrame] InterpolateValue: keyFrameProgress < 1f={Condition}, returning {Result}", keyFrameProgress < 1f, result);
        return result;
    }
}

public sealed class SplineThicknessKeyFrame : ThicknessKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SplineThicknessKeyFrame>();

    public SplineThicknessKeyFrame()
        : this(Thickness.Empty, TimeSpan.Zero)
    {
    }

    public SplineThicknessKeyFrame(Thickness value, TimeSpan keyTime)
        : base(value, keyTime)
    {
    }

    public IEasingFunction? KeySpline { get; set; }

    internal override Thickness InterpolateValue(Thickness baseValue, float keyFrameProgress)
    {
        Log.Debug("[SplineThicknessKeyFrame] InterpolateValue entered with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var t = KeySpline?.Ease(keyFrameProgress) ?? keyFrameProgress;
        Log.Debug("[SplineThicknessKeyFrame] InterpolateValue: KeySplineEase applied: t={T}", t);
        var result = ThicknessAnimation.LerpThickness(baseValue, Value, Math.Clamp(t, 0f, 1f));
        Log.Debug("[SplineThicknessKeyFrame] InterpolateValue exiting with result={Result}", result);
        return result;
    }
}

public sealed class PointAnimationUsingKeyFrames : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PointAnimationUsingKeyFrames>();

    private readonly List<PointKeyFrame> _keyFrames = new();

    public IList<PointKeyFrame> KeyFrames => _keyFrames;

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[PointAnimationUsingKeyFrames] GetCurrentValue entered with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}", defaultOriginValue, defaultDestinationValue, progress);
        var startValue = defaultOriginValue is Vector2 point ? point : Vector2.Zero;
        Log.Debug("[PointAnimationUsingKeyFrames] StartValue resolved: startValue={StartValue}", startValue);
        if (_keyFrames.Count == 0)
        {
            Log.Debug("[PointAnimationUsingKeyFrames] GetCurrentValue: _keyFrames.Count == 0, returning startValue early");
            return startValue;
        }

        Log.Debug("[PointAnimationUsingKeyFrames] Resolving key frame schedule with {KeyFrameCount} key frames", _keyFrames.Count);
        var ordered = KeyFrameTiming.ResolveSchedule(
            _keyFrames,
            k => k.KeyTime,
            k => k.Value,
            startValue,
            ResolveNaturalDuration(),
            static (from, to) =>
            {
                var a = from is Vector2 fromPoint ? fromPoint : Vector2.Zero;
                var b = to is Vector2 toPoint ? toPoint : Vector2.Zero;
                return Vector2.Distance(a, b);
            });
        Log.Debug("[PointAnimationUsingKeyFrames] Key frame schedule resolved with {OrderedCount} ordered frames", ordered.Count);
        var total = ResolveNaturalDuration();
        var now = TimeSpan.FromTicks((long)(total.Ticks * Math.Clamp(progress, 0f, 1f)));
        Log.Debug("[PointAnimationUsingKeyFrames] Total duration: {Total}, Current time: {Now}", total, now);

        PointKeyFrame? previousFrame = null;
        TimeSpan previousTime = TimeSpan.Zero;
        foreach (var (frame, frameTime) in ordered)
        {
            Log.Debug("[PointAnimationUsingKeyFrames] Evaluating frame at time {FrameTime}, now={Now}", frameTime, now);
            if (now <= frameTime)
            {
                var startTime = previousFrame == null ? TimeSpan.Zero : previousTime;
                var segmentDurationTicks = Math.Max(1L, frameTime.Ticks - startTime.Ticks);
                var segmentProgress = (float)(now.Ticks - startTime.Ticks) / segmentDurationTicks;
                var baseValue = previousFrame?.Value ?? startValue;
                Log.Debug("[PointAnimationUsingKeyFrames] Frame found: interpolating with baseValue={BaseValue}, segmentProgress={SegmentProgress}", baseValue, segmentProgress);
                var result = frame.InterpolateValue(baseValue, segmentProgress);
                Log.Debug("[PointAnimationUsingKeyFrames] GetCurrentValue exiting with interpolated result={Result}", result);
                return result;
            }

            previousFrame = frame;
            previousTime = frameTime;
        }

        var finalResult = ordered[^1].Frame.Value;
        Log.Debug("[PointAnimationUsingKeyFrames] GetCurrentValue: no frame found, returning last frame value={FinalResult}", finalResult);
        return finalResult;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[PointAnimationUsingKeyFrames] ResolveNaturalDuration entered");
        if (Duration.HasTimeSpan)
        {
            Log.Debug("[PointAnimationUsingKeyFrames] ResolveNaturalDuration: using Duration.TimeSpan={TimeSpan}", Duration.TimeSpan.Value);
            return Duration.TimeSpan!.Value;
        }

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[PointAnimationUsingKeyFrames] ResolveNaturalDuration: _keyFrames.Count == 0, returning TimeSpan.Zero");
            return TimeSpan.Zero;
        }

        var result = KeyFrameTiming.ResolveNaturalDuration(_keyFrames, k => k.KeyTime, TimeSpan.FromSeconds(1));
        Log.Debug("[PointAnimationUsingKeyFrames] ResolveNaturalDuration: computed from keyframes, result={Result}", result);
        return result;
    }
}

public sealed class ThicknessAnimationUsingKeyFrames : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ThicknessAnimationUsingKeyFrames>();

    private readonly List<ThicknessKeyFrame> _keyFrames = new();

    public IList<ThicknessKeyFrame> KeyFrames => _keyFrames;

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[ThicknessAnimationUsingKeyFrames] GetCurrentValue entered with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}", defaultOriginValue, defaultDestinationValue, progress);
        var startValue = defaultOriginValue is Thickness thickness ? thickness : Thickness.Empty;
        Log.Debug("[ThicknessAnimationUsingKeyFrames] StartValue resolved: startValue={StartValue}", startValue);
        if (_keyFrames.Count == 0)
        {
            Log.Debug("[ThicknessAnimationUsingKeyFrames] GetCurrentValue: _keyFrames.Count == 0, returning startValue early");
            return startValue;
        }

        Log.Debug("[ThicknessAnimationUsingKeyFrames] Resolving key frame schedule with {KeyFrameCount} key frames", _keyFrames.Count);
        var ordered = KeyFrameTiming.ResolveSchedule(
            _keyFrames,
            k => k.KeyTime,
            k => k.Value,
            startValue,
            ResolveNaturalDuration(),
            static (from, to) =>
            {
                var a = from is Thickness fromThickness ? fromThickness : Thickness.Empty;
                var b = to is Thickness toThickness ? toThickness : Thickness.Empty;
                var dl = b.Left - a.Left;
                var dt = b.Top - a.Top;
                var dr = b.Right - a.Right;
                var db = b.Bottom - a.Bottom;
                return MathF.Sqrt((dl * dl) + (dt * dt) + (dr * dr) + (db * db));
            });
        Log.Debug("[ThicknessAnimationUsingKeyFrames] Key frame schedule resolved with {OrderedCount} ordered frames", ordered.Count);
        var total = ResolveNaturalDuration();
        var now = TimeSpan.FromTicks((long)(total.Ticks * Math.Clamp(progress, 0f, 1f)));
        Log.Debug("[ThicknessAnimationUsingKeyFrames] Total duration: {Total}, Current time: {Now}", total, now);

        ThicknessKeyFrame? previousFrame = null;
        TimeSpan previousTime = TimeSpan.Zero;
        foreach (var (frame, frameTime) in ordered)
        {
            Log.Debug("[ThicknessAnimationUsingKeyFrames] Evaluating frame at time {FrameTime}, now={Now}", frameTime, now);
            if (now <= frameTime)
            {
                var startTime = previousFrame == null ? TimeSpan.Zero : previousTime;
                var segmentDurationTicks = Math.Max(1L, frameTime.Ticks - startTime.Ticks);
                var segmentProgress = (float)(now.Ticks - startTime.Ticks) / segmentDurationTicks;
                var baseValue = previousFrame?.Value ?? startValue;
                Log.Debug("[ThicknessAnimationUsingKeyFrames] Frame found: interpolating with baseValue={BaseValue}, segmentProgress={SegmentProgress}", baseValue, segmentProgress);
                var result = frame.InterpolateValue(baseValue, segmentProgress);
                Log.Debug("[ThicknessAnimationUsingKeyFrames] GetCurrentValue exiting with interpolated result={Result}", result);
                return result;
            }

            previousFrame = frame;
            previousTime = frameTime;
        }

        var finalResult = ordered[^1].Frame.Value;
        Log.Debug("[ThicknessAnimationUsingKeyFrames] GetCurrentValue: no frame found, returning last frame value={FinalResult}", finalResult);
        return finalResult;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[ThicknessAnimationUsingKeyFrames] ResolveNaturalDuration entered");
        if (Duration.HasTimeSpan)
        {
            Log.Debug("[ThicknessAnimationUsingKeyFrames] ResolveNaturalDuration: using Duration.TimeSpan={TimeSpan}", Duration.TimeSpan.Value);
            return Duration.TimeSpan!.Value;
        }

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[ThicknessAnimationUsingKeyFrames] ResolveNaturalDuration: _keyFrames.Count == 0, returning TimeSpan.Zero");
            return TimeSpan.Zero;
        }

        var result = KeyFrameTiming.ResolveNaturalDuration(_keyFrames, k => k.KeyTime, TimeSpan.FromSeconds(1));
        Log.Debug("[ThicknessAnimationUsingKeyFrames] ResolveNaturalDuration: computed from keyframes, result={Result}", result);
        return result;
    }
}
