using System;
using System.Collections.Generic;
using System.Linq;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class DoubleKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DoubleKeyFrame>();

    protected DoubleKeyFrame(float value, KeyTime keyTime)
    {
        Log.Debug("[DoubleKeyFrame] Created with value={Value}, keyTime={KeyTime}", value, keyTime);
        Value = value;
        KeyTime = keyTime;
    }

    public float Value { get; set; }

    public KeyTime KeyTime { get; set; }

    internal abstract float InterpolateValue(float baseValue, float keyFrameProgress);
}

public sealed class LinearDoubleKeyFrame : DoubleKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<LinearDoubleKeyFrame>();

    public LinearDoubleKeyFrame()
        : this(0f, TimeSpan.Zero)
    {
        Log.Debug("[LinearDoubleKeyFrame] Default constructor called");
    }

    public LinearDoubleKeyFrame(float value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[LinearDoubleKeyFrame] Constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    internal override float InterpolateValue(float baseValue, float keyFrameProgress)
    {
        Log.Debug("[LinearDoubleKeyFrame] InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var clampedProgress = Math.Clamp(keyFrameProgress, 0f, 1f);
        var result = MathHelper.Lerp(baseValue, Value, clampedProgress);
        Log.Debug("[LinearDoubleKeyFrame] InterpolateValue returning {Result}, clampedProgress={ClampedProgress}", result, clampedProgress);
        return result;
    }
}

public sealed class DiscreteDoubleKeyFrame : DoubleKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DiscreteDoubleKeyFrame>();

    public DiscreteDoubleKeyFrame()
        : this(0f, TimeSpan.Zero)
    {
        Log.Debug("[DiscreteDoubleKeyFrame] Default constructor called");
    }

    public DiscreteDoubleKeyFrame(float value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[DiscreteDoubleKeyFrame] Constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    internal override float InterpolateValue(float baseValue, float keyFrameProgress)
    {
        Log.Debug("[DiscreteDoubleKeyFrame] InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        float result;
        if (keyFrameProgress < 1f)
        {
            result = baseValue;
            Log.Debug("[DiscreteDoubleKeyFrame] InterpolateValue returning baseValue (keyFrameProgress < 1f)");
        }
        else
        {
            result = Value;
            Log.Debug("[DiscreteDoubleKeyFrame] InterpolateValue returning Value (keyFrameProgress >= 1f)");
        }
        return result;
    }
}

public sealed class SplineDoubleKeyFrame : DoubleKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SplineDoubleKeyFrame>();

    public SplineDoubleKeyFrame()
        : this(0f, TimeSpan.Zero)
    {
        Log.Debug("[SplineDoubleKeyFrame] Default constructor called");
    }

    public SplineDoubleKeyFrame(float value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[SplineDoubleKeyFrame] Constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    public IEasingFunction? KeySpline { get; set; }

    internal override float InterpolateValue(float baseValue, float keyFrameProgress)
    {
        Log.Debug("[SplineDoubleKeyFrame] InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}, hasKeySpline={HasKeySpline}", baseValue, keyFrameProgress, KeySpline != null);
        float t;
        if (KeySpline != null)
        {
            t = KeySpline.Ease(keyFrameProgress);
            Log.Debug("[SplineDoubleKeyFrame] Applied easing function, easedT={EasedT}", t);
        }
        else
        {
            t = keyFrameProgress;
            Log.Debug("[SplineDoubleKeyFrame] No easing function, using keyFrameProgress directly");
        }
        var clampedT = Math.Clamp(t, 0f, 1f);
        var result = MathHelper.Lerp(baseValue, Value, clampedT);
        Log.Debug("[SplineDoubleKeyFrame] InterpolateValue returning {Result}, clampedT={ClampedT}", result, clampedT);
        return result;
    }
}

public abstract class ColorKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ColorKeyFrame>();

    protected ColorKeyFrame(Color value, KeyTime keyTime)
    {
        Log.Debug("[ColorKeyFrame] Created with value={Value}, keyTime={KeyTime}", value, keyTime);
        Value = value;
        KeyTime = keyTime;
    }

    public Color Value { get; set; }

    public KeyTime KeyTime { get; set; }

    internal abstract Color InterpolateValue(Color baseValue, float keyFrameProgress);
}

public sealed class LinearColorKeyFrame : ColorKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<LinearColorKeyFrame>();

    public LinearColorKeyFrame()
        : this(Color.Transparent, TimeSpan.Zero)
    {
        Log.Debug("[LinearColorKeyFrame] Default constructor called");
    }

    public LinearColorKeyFrame(Color value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[LinearColorKeyFrame] Constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    internal override Color InterpolateValue(Color baseValue, float keyFrameProgress)
    {
        Log.Debug("[LinearColorKeyFrame] InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var clampedProgress = Math.Clamp(keyFrameProgress, 0f, 1f);
        var result = Color.Lerp(baseValue, Value, clampedProgress);
        Log.Debug("[LinearColorKeyFrame] InterpolateValue returning {Result}, clampedProgress={ClampedProgress}", result, clampedProgress);
        return result;
    }
}

public sealed class DiscreteColorKeyFrame : ColorKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DiscreteColorKeyFrame>();

    public DiscreteColorKeyFrame()
        : this(Color.Transparent, TimeSpan.Zero)
    {
        Log.Debug("[DiscreteColorKeyFrame] Default constructor called");
    }

    public DiscreteColorKeyFrame(Color value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[DiscreteColorKeyFrame] Constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    internal override Color InterpolateValue(Color baseValue, float keyFrameProgress)
    {
        Log.Debug("[DiscreteColorKeyFrame] InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        Color result;
        if (keyFrameProgress < 1f)
        {
            result = baseValue;
            Log.Debug("[DiscreteColorKeyFrame] InterpolateValue returning baseValue (keyFrameProgress < 1f)");
        }
        else
        {
            result = Value;
            Log.Debug("[DiscreteColorKeyFrame] InterpolateValue returning Value (keyFrameProgress >= 1f)");
        }
        return result;
    }
}

public sealed class SplineColorKeyFrame : ColorKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SplineColorKeyFrame>();

    public SplineColorKeyFrame()
        : this(Color.Transparent, TimeSpan.Zero)
    {
        Log.Debug("[SplineColorKeyFrame] Default constructor called");
    }

    public SplineColorKeyFrame(Color value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[SplineColorKeyFrame] Constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    public IEasingFunction? KeySpline { get; set; }

    internal override Color InterpolateValue(Color baseValue, float keyFrameProgress)
    {
        Log.Debug("[SplineColorKeyFrame] InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}, hasKeySpline={HasKeySpline}", baseValue, keyFrameProgress, KeySpline != null);
        float t;
        if (KeySpline != null)
        {
            t = KeySpline.Ease(keyFrameProgress);
            Log.Debug("[SplineColorKeyFrame] Applied easing function, easedT={EasedT}", t);
        }
        else
        {
            t = keyFrameProgress;
            Log.Debug("[SplineColorKeyFrame] No easing function, using keyFrameProgress directly");
        }
        var clampedT = Math.Clamp(t, 0f, 1f);
        var result = Color.Lerp(baseValue, Value, clampedT);
        Log.Debug("[SplineColorKeyFrame] InterpolateValue returning {Result}, clampedT={ClampedT}", result, clampedT);
        return result;
    }
}

public sealed class DoubleAnimationUsingKeyFrames : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DoubleAnimationUsingKeyFrames>();

    private readonly List<DoubleKeyFrame> _keyFrames = new();

    public DoubleAnimationUsingKeyFrames()
    {
        Log.Debug("[DoubleAnimationUsingKeyFrames] Default constructor called");
    }

    public IList<DoubleKeyFrame> KeyFrames => _keyFrames;

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[DoubleAnimationUsingKeyFrames] GetCurrentValue called with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}",
            defaultOriginValue, defaultDestinationValue, progress);

        var startValue = defaultOriginValue switch
        {
            float f => f,
            double d => (float)d,
            int i => i,
            _ => 0f
        };
        Log.Debug("[DoubleAnimationUsingKeyFrames] Resolved startValue={StartValue} from defaultOriginValue type {Type}", startValue, defaultOriginValue?.GetType().Name ?? "null");

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[DoubleAnimationUsingKeyFrames] GetCurrentValue early return: no keyframes, returning startValue={StartValue}", startValue);
            return startValue;
        }

        Log.Debug("[DoubleAnimationUsingKeyFrames] Resolving keyframe schedule with {KeyFrameCount} keyframes", _keyFrames.Count);
        var ordered = KeyFrameTiming.ResolveSchedule(
            _keyFrames,
            k => k.KeyTime,
            k => k.Value,
            startValue,
            ResolveNaturalDuration(),
            static (from, to) =>
            {
                static float ToSingle(object? value)
                {
                    return value switch
                    {
                        float f => f,
                        double d => (float)d,
                        int i => i,
                        _ => 0f
                    };
                }

                return MathF.Abs(ToSingle(to) - ToSingle(from));
            });
        Log.Debug("[DoubleAnimationUsingKeyFrames] Keyframe schedule resolved with {OrderedCount} ordered frames", ordered.Count);

        var total = ResolveNaturalDuration();
        var now = TimeSpan.FromTicks((long)(total.Ticks * Math.Clamp(progress, 0f, 1f)));
        Log.Debug("[DoubleAnimationUsingKeyFrames] Animation time: total={Total}, now={Now}", total, now);

        DoubleKeyFrame? previousFrame = null;
        TimeSpan previousTime = TimeSpan.Zero;
        var iterationIndex = 0;
        foreach (var (frame, frameTime) in ordered)
        {
            Log.Debug("[DoubleAnimationUsingKeyFrames] Iteration {Iteration}: checking frame at time={FrameTime}, now={Now}", iterationIndex, frameTime, now);
            if (now <= frameTime)
            {
                var startTime = previousFrame == null ? TimeSpan.Zero : previousTime;
                var segmentDurationTicks = Math.Max(1L, frameTime.Ticks - startTime.Ticks);
                var segmentProgress = (float)(now.Ticks - startTime.Ticks) / segmentDurationTicks;
                var baseValue = previousFrame?.Value ?? startValue;
                Log.Debug("[DoubleAnimationUsingKeyFrames] Frame found at index {Iteration}: startTime={StartTime}, segmentDurationTicks={SegmentDurationTicks}, segmentProgress={SegmentProgress}, baseValue={BaseValue}",
                    iterationIndex, startTime, segmentDurationTicks, segmentProgress, baseValue);
                var result = frame.InterpolateValue(baseValue, segmentProgress);
                Log.Debug("[DoubleAnimationUsingKeyFrames] GetCurrentValue returning {Result}", result);
                return result;
            }

            previousFrame = frame;
            previousTime = frameTime;
            iterationIndex++;
        }

        var lastValue = ordered[^1].Frame.Value;
        Log.Debug("[DoubleAnimationUsingKeyFrames] GetCurrentValue returning last frame value={LastValue}", lastValue);
        return lastValue;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[DoubleAnimationUsingKeyFrames] ResolveNaturalDuration called, Duration.HasTimeSpan={HasTimeSpan}", Duration.HasTimeSpan);

        if (Duration.HasTimeSpan)
        {
            var timeSpan = Duration.TimeSpan!.Value;
            Log.Debug("[DoubleAnimationUsingKeyFrames] ResolveNaturalDuration returning Duration.TimeSpan={TimeSpan}", timeSpan);
            return timeSpan;
        }

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[DoubleAnimationUsingKeyFrames] ResolveNaturalDuration returning TimeSpan.Zero (no keyframes)");
            return TimeSpan.Zero;
        }

        var naturalDuration = KeyFrameTiming.ResolveNaturalDuration(_keyFrames, k => k.KeyTime, TimeSpan.FromSeconds(1));
        Log.Debug("[DoubleAnimationUsingKeyFrames] ResolveNaturalDuration returning computed duration={NaturalDuration}", naturalDuration);
        return naturalDuration;
    }
}

public sealed class ColorAnimationUsingKeyFrames : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ColorAnimationUsingKeyFrames>();

    private readonly List<ColorKeyFrame> _keyFrames = new();

    public ColorAnimationUsingKeyFrames()
    {
        Log.Debug("[ColorAnimationUsingKeyFrames] Default constructor called");
    }

    public IList<ColorKeyFrame> KeyFrames => _keyFrames;

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[ColorAnimationUsingKeyFrames] GetCurrentValue called with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}",
            defaultOriginValue, defaultDestinationValue, progress);

        var startValue = defaultOriginValue is Color c ? c : Color.Transparent;
        Log.Debug("[ColorAnimationUsingKeyFrames] Resolved startValue={StartValue}", startValue);

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[ColorAnimationUsingKeyFrames] GetCurrentValue early return: no keyframes, returning startValue={StartValue}", startValue);
            return startValue;
        }

        Log.Debug("[ColorAnimationUsingKeyFrames] Resolving keyframe schedule with {KeyFrameCount} keyframes", _keyFrames.Count);
        var ordered = KeyFrameTiming.ResolveSchedule(
            _keyFrames,
            k => k.KeyTime,
            k => k.Value,
            startValue,
            ResolveNaturalDuration(),
            static (from, to) =>
            {
                var a = from is Color fromColor ? fromColor : Color.Transparent;
                var b = to is Color toColor ? toColor : Color.Transparent;
                var dr = b.R - a.R;
                var dg = b.G - a.G;
                var db = b.B - a.B;
                var da = b.A - a.A;
                return MathF.Sqrt((dr * dr) + (dg * dg) + (db * db) + (da * da));
            });
        Log.Debug("[ColorAnimationUsingKeyFrames] Keyframe schedule resolved with {OrderedCount} ordered frames", ordered.Count);

        var total = ResolveNaturalDuration();
        var now = TimeSpan.FromTicks((long)(total.Ticks * Math.Clamp(progress, 0f, 1f)));
        Log.Debug("[ColorAnimationUsingKeyFrames] Animation time: total={Total}, now={Now}", total, now);

        ColorKeyFrame? previousFrame = null;
        TimeSpan previousTime = TimeSpan.Zero;
        var iterationIndex = 0;
        foreach (var (frame, frameTime) in ordered)
        {
            Log.Debug("[ColorAnimationUsingKeyFrames] Iteration {Iteration}: checking frame at time={FrameTime}, now={Now}", iterationIndex, frameTime, now);
            if (now <= frameTime)
            {
                var startTime = previousFrame == null ? TimeSpan.Zero : previousTime;
                var segmentDurationTicks = Math.Max(1L, frameTime.Ticks - startTime.Ticks);
                var segmentProgress = (float)(now.Ticks - startTime.Ticks) / segmentDurationTicks;
                var baseValue = previousFrame?.Value ?? startValue;
                Log.Debug("[ColorAnimationUsingKeyFrames] Frame found at index {Iteration}: startTime={StartTime}, segmentDurationTicks={SegmentDurationTicks}, segmentProgress={SegmentProgress}, baseValue={BaseValue}",
                    iterationIndex, startTime, segmentDurationTicks, segmentProgress, baseValue);
                var result = frame.InterpolateValue(baseValue, segmentProgress);
                Log.Debug("[ColorAnimationUsingKeyFrames] GetCurrentValue returning {Result}", result);
                return result;
            }

            previousFrame = frame;
            previousTime = frameTime;
            iterationIndex++;
        }

        var lastValue = ordered[^1].Frame.Value;
        Log.Debug("[ColorAnimationUsingKeyFrames] GetCurrentValue returning last frame value={LastValue}", lastValue);
        return lastValue;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[ColorAnimationUsingKeyFrames] ResolveNaturalDuration called, Duration.HasTimeSpan={HasTimeSpan}", Duration.HasTimeSpan);

        if (Duration.HasTimeSpan)
        {
            var timeSpan = Duration.TimeSpan!.Value;
            Log.Debug("[ColorAnimationUsingKeyFrames] ResolveNaturalDuration returning Duration.TimeSpan={TimeSpan}", timeSpan);
            return timeSpan;
        }

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[ColorAnimationUsingKeyFrames] ResolveNaturalDuration returning TimeSpan.Zero (no keyframes)");
            return TimeSpan.Zero;
        }

        var naturalDuration = KeyFrameTiming.ResolveNaturalDuration(_keyFrames, k => k.KeyTime, TimeSpan.FromSeconds(1));
        Log.Debug("[ColorAnimationUsingKeyFrames] ResolveNaturalDuration returning computed duration={NaturalDuration}", naturalDuration);
        return naturalDuration;
    }
}
