using System;
using System.Collections.Generic;
using System.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class Int32Animation : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Int32Animation>();
    public int? From { get; set; }

    public int? To { get; set; }

    public int? By { get; set; }

    public IEasingFunction? EasingFunction { get; set; }

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[Int32Animation] GetCurrentValue called with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}",
            defaultOriginValue, defaultDestinationValue, progress);

        var eased = EasingFunction?.Ease(progress) ?? progress;
        var from = From ?? ConvertToInt32(defaultOriginValue);
        var to = ResolveToValue(from, defaultDestinationValue);
        var result = (int)Math.Round(from + ((to - from) * Math.Clamp(eased, 0f, 1f)));

        Log.Debug("[Int32Animation] GetCurrentValue returning {Result}, eased={Eased}, from={From}, to={To}",
            result, eased, from, to);
        return result;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[Int32Animation] ResolveNaturalDuration called, Duration.HasTimeSpan={HasTimeSpan}", Duration.HasTimeSpan);

        if (Duration.HasTimeSpan)
        {
            var result = Duration.TimeSpan!.Value;
            Log.Debug("[Int32Animation] ResolveNaturalDuration returning Duration.TimeSpan={Duration}", result);
            return result;
        }

        var defaultResult = TimeSpan.FromSeconds(0.3);
        Log.Debug("[Int32Animation] ResolveNaturalDuration returning default 0.3s");
        return defaultResult;
    }

    private int ResolveToValue(int from, object? defaultDestinationValue)
    {
        Log.Debug("[Int32Animation] ResolveToValue called with from={From}, defaultDestinationValue={DefaultDestinationValue}, To={To}, By={By}",
            from, defaultDestinationValue, To, By);

        if (To.HasValue)
        {
            Log.Debug("[Int32Animation] ResolveToValue returning To.Value={ToValue}", To.Value);
            return To.Value;
        }

        if (By.HasValue)
        {
            var result = from + By.Value;
            Log.Debug("[Int32Animation] ResolveToValue returning from + By={Result}", result);
            return result;
        }

        var converted = ConvertToInt32(defaultDestinationValue);
        Log.Debug("[Int32Animation] ResolveToValue returning converted defaultDestinationValue={Converted}", converted);
        return converted;
    }

    private static int ConvertToInt32(object? value)
    {
        Log.Debug("[Int32Animation] ConvertToInt32 called with value={Value}, type={Type}", value, value?.GetType().Name ?? "null");

        var result = value switch
        {
            int i => i,
            float f => (int)Math.Round(f),
            double d => (int)Math.Round(d),
            _ => 0
        };

        Log.Debug("[Int32Animation] ConvertToInt32 returning {Result}", result);
        return result;
    }
}

public abstract class Int32KeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Int32KeyFrame>();

    protected Int32KeyFrame(int value, KeyTime keyTime)
    {
        Log.Debug("[Int32Animation] Int32KeyFrame constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
        Value = value;
        KeyTime = keyTime;
        Log.Debug("[Int32Animation] Int32KeyFrame constructed with Value={Value}, KeyTime={KeyTime}", Value, KeyTime);
    }

    public int Value { get; set; }

    public KeyTime KeyTime { get; set; }

    internal abstract int InterpolateValue(int baseValue, float keyFrameProgress);
}

public sealed class LinearInt32KeyFrame : Int32KeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<LinearInt32KeyFrame>();

    public LinearInt32KeyFrame()
        : this(0, TimeSpan.Zero)
    {
        Log.Debug("[Int32Animation] LinearInt32KeyFrame default constructor");
    }

    public LinearInt32KeyFrame(int value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[Int32Animation] LinearInt32KeyFrame constructor with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    internal override int InterpolateValue(int baseValue, float keyFrameProgress)
    {
        Log.Debug("[Int32Animation] LinearInt32KeyFrame InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}",
            baseValue, keyFrameProgress);

        var t = Math.Clamp(keyFrameProgress, 0f, 1f);
        var result = (int)Math.Round(baseValue + ((Value - baseValue) * t));

        Log.Debug("[Int32Animation] LinearInt32KeyFrame InterpolateValue returning {Result}, t={T}", result, t);
        return result;
    }
}

public sealed class DiscreteInt32KeyFrame : Int32KeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DiscreteInt32KeyFrame>();

    public DiscreteInt32KeyFrame()
        : this(0, TimeSpan.Zero)
    {
        Log.Debug("[Int32Animation] DiscreteInt32KeyFrame default constructor");
    }

    public DiscreteInt32KeyFrame(int value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[Int32Animation] DiscreteInt32KeyFrame constructor with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    internal override int InterpolateValue(int baseValue, float keyFrameProgress)
    {
        Log.Debug("[Int32Animation] DiscreteInt32KeyFrame InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}",
            baseValue, keyFrameProgress);

        int result;
        if (keyFrameProgress < 1f)
        {
            result = baseValue;
            Log.Debug("[Int32Animation] DiscreteInt32KeyFrame InterpolateValue returning baseValue (keyFrameProgress < 1f)");
        }
        else
        {
            result = Value;
            Log.Debug("[Int32Animation] DiscreteInt32KeyFrame InterpolateValue returning Value (keyFrameProgress >= 1f)");
        }

        return result;
    }
}

public sealed class SplineInt32KeyFrame : Int32KeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SplineInt32KeyFrame>();

    public SplineInt32KeyFrame()
        : this(0, TimeSpan.Zero)
    {
        Log.Debug("[Int32Animation] SplineInt32KeyFrame default constructor");
    }

    public SplineInt32KeyFrame(int value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[Int32Animation] SplineInt32KeyFrame constructor with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    public IEasingFunction? KeySpline { get; set; }

    internal override int InterpolateValue(int baseValue, float keyFrameProgress)
    {
        Log.Debug("[Int32Animation] SplineInt32KeyFrame InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}",
            baseValue, keyFrameProgress);

        var t = KeySpline?.Ease(keyFrameProgress) ?? keyFrameProgress;
        var clampedT = Math.Clamp(t, 0f, 1f);
        var result = (int)Math.Round(baseValue + ((Value - baseValue) * clampedT));

        Log.Debug("[Int32Animation] SplineInt32KeyFrame InterpolateValue returning {Result}, t={T}, clampedT={ClampedT}",
            result, t, clampedT);
        return result;
    }
}

public sealed class Int32AnimationUsingKeyFrames : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Int32AnimationUsingKeyFrames>();

    private readonly List<Int32KeyFrame> _keyFrames = new();

    public IList<Int32KeyFrame> KeyFrames => _keyFrames;

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.GetCurrentValue called with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}",
            defaultOriginValue, defaultDestinationValue, progress);

        var startValue = defaultOriginValue switch
        {
            int i => i,
            float f => (int)Math.Round(f),
            double d => (int)Math.Round(d),
            _ => 0
        };

        Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.GetCurrentValue resolved startValue={StartValue}", startValue);

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.GetCurrentValue returning startValue (no key frames)");
            return startValue;
        }

        var ordered = KeyFrameTiming.ResolveSchedule(
            _keyFrames,
            k => k.KeyTime,
            k => k.Value,
            startValue,
            ResolveNaturalDuration(),
            static (from, to) => MathF.Abs(ConvertToInt32(to) - ConvertToInt32(from)));
        var total = ResolveNaturalDuration();
        var now = TimeSpan.FromTicks((long)(total.Ticks * Math.Clamp(progress, 0f, 1f)));

        Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.GetCurrentValue keyFrameCount={KeyFrameCount}, total={Total}, now={Now}",
            _keyFrames.Count, total, now);

        Int32KeyFrame? previousFrame = null;
        TimeSpan previousTime = TimeSpan.Zero;
        foreach (var (frame, frameTime) in ordered)
        {
            Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.GetCurrentValue iterating frame at frameTime={FrameTime}, now <= frameTime={Condition}",
                frameTime, now <= frameTime);

            if (now <= frameTime)
            {
                var startTime = previousFrame == null ? TimeSpan.Zero : previousTime;
                var segmentDurationTicks = Math.Max(1L, frameTime.Ticks - startTime.Ticks);
                var segmentProgress = (float)(now.Ticks - startTime.Ticks) / segmentDurationTicks;
                var baseValue = previousFrame?.Value ?? startValue;

                Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.GetCurrentValue interpolating with baseValue={BaseValue}, segmentProgress={SegmentProgress}",
                    baseValue, segmentProgress);

                var result = frame.InterpolateValue(baseValue, segmentProgress);
                Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.GetCurrentValue returning {Result}", result);
                return result;
            }

            previousFrame = frame;
            previousTime = frameTime;
        }

        var lastValue = ordered[^1].Frame.Value;
        Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.GetCurrentValue returning last key frame value={LastValue}", lastValue);
        return lastValue;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.ResolveNaturalDuration called, Duration.HasTimeSpan={HasTimeSpan}, keyFrameCount={KeyFrameCount}",
            Duration.HasTimeSpan, _keyFrames.Count);

        if (Duration.HasTimeSpan)
        {
            var result = Duration.TimeSpan!.Value;
            Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.ResolveNaturalDuration returning Duration.TimeSpan={Duration}", result);
            return result;
        }

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.ResolveNaturalDuration returning TimeSpan.Zero (no key frames)");
            return TimeSpan.Zero;
        }

        var resolved = KeyFrameTiming.ResolveNaturalDuration(_keyFrames, k => k.KeyTime, TimeSpan.FromSeconds(1));
        Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.ResolveNaturalDuration returning resolved={Resolved}", resolved);
        return resolved;
    }

    private static int ConvertToInt32(object? value)
    {
        Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.ConvertToInt32 called with value={Value}, type={Type}",
            value, value?.GetType().Name ?? "null");

        var result = value switch
        {
            int i => i,
            float f => (int)Math.Round(f),
            double d => (int)Math.Round(d),
            _ => 0
        };

        Log.Debug("[Int32Animation] Int32AnimationUsingKeyFrames.ConvertToInt32 returning {Result}", result);
        return result;
    }
}
