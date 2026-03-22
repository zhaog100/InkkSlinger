using System;
using System.Collections.Generic;
using System.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class ObjectKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ObjectKeyFrame>();

    protected ObjectKeyFrame(object? value, KeyTime keyTime)
    {
        Log.Debug("[ObjectKeyFrame] Constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
        Value = value;
        KeyTime = keyTime;
        Log.Debug("[ObjectKeyFrame] ObjectKeyFrame created with Value={Value}, KeyTime={KeyTime}", Value, KeyTime);
    }

    public object? Value { get; set; }

    public KeyTime KeyTime { get; set; }

    internal abstract object? InterpolateValue(object? baseValue, float keyFrameProgress);
}

public sealed class DiscreteObjectKeyFrame : ObjectKeyFrame
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DiscreteObjectKeyFrame>();

    public DiscreteObjectKeyFrame()
        : this(null, TimeSpan.Zero)
    {
        Log.Debug("[DiscreteObjectKeyFrame] Default constructor called, chaining to this(null, TimeSpan.Zero)");
    }

    public DiscreteObjectKeyFrame(object? value, TimeSpan keyTime)
        : base(value, keyTime)
    {
        Log.Debug("[DiscreteObjectKeyFrame] Constructor called with value={Value}, keyTime={KeyTime}", value, keyTime);
    }

    internal override object? InterpolateValue(object? baseValue, float keyFrameProgress)
    {
        Log.Debug("[DiscreteObjectKeyFrame] InterpolateValue called with baseValue={BaseValue}, keyFrameProgress={KeyFrameProgress}", baseValue, keyFrameProgress);
        var result = keyFrameProgress < 1f ? baseValue : Value;
        Log.Debug("[DiscreteObjectKeyFrame] InterpolateValue returning {Result}, keyFrameProgress={KeyFrameProgress} (progress < 1f = {ProgressLessThanOne})", result, keyFrameProgress, keyFrameProgress < 1f);
        return result;
    }
}

public sealed class ObjectAnimationUsingKeyFrames : AnimationTimeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ObjectAnimationUsingKeyFrames>();

    private readonly List<ObjectKeyFrame> _keyFrames = new();

    public ObjectAnimationUsingKeyFrames()
    {
        Log.Debug("[ObjectAnimationUsingKeyFrames] Constructor called, _keyFrames initialized with Count={Count}", _keyFrames.Count);
    }

    public IList<ObjectKeyFrame> KeyFrames => _keyFrames;

    internal override object? GetCurrentValue(object? defaultOriginValue, object? defaultDestinationValue, float progress)
    {
        Log.Debug("[ObjectAnimationUsingKeyFrames] GetCurrentValue called with defaultOriginValue={DefaultOriginValue}, defaultDestinationValue={DefaultDestinationValue}, progress={Progress}", defaultOriginValue, defaultDestinationValue, progress);
        var startValue = defaultOriginValue;
        Log.Debug("[ObjectAnimationUsingKeyFrames] startValue set to defaultOriginValue={StartValue}", startValue);

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[ObjectAnimationUsingKeyFrames] GetCurrentValue early return: _keyFrames.Count == 0, returning startValue={StartValue}", startValue);
            return startValue;
        }

        var ordered = KeyFrameTiming.ResolveSchedule(
            _keyFrames,
            k => k.KeyTime,
            k => k.Value,
            startValue,
            ResolveNaturalDuration(),
            distanceCalculator: null);
        Log.Debug("[ObjectAnimationUsingKeyFrames] Resolved ordered key frames count={Count}", ordered.Count);

        var total = ResolveNaturalDuration();
        Log.Debug("[ObjectAnimationUsingKeyFrames] total duration={Total}", total);

        var now = TimeSpan.FromTicks((long)(total.Ticks * Math.Clamp(progress, 0f, 1f)));
        Log.Debug("[ObjectAnimationUsingKeyFrames] Computed now time={Now}, progress={Progress}, clampedProgress={ClampedProgress}", now, progress, Math.Clamp(progress, 0f, 1f));

        ObjectKeyFrame? previousFrame = null;
        TimeSpan previousTime = TimeSpan.Zero;
        Log.Debug("[ObjectAnimationUsingKeyFrames] Entering foreach loop over {Count} ordered key frames", ordered.Count);

        foreach (var (frame, frameTime) in ordered)
        {
            Log.Debug("[ObjectAnimationUsingKeyFrames] foreach iteration: frame={Frame}, frameTime={FrameTime}, now={Now}, now <= frameTime = {Comparison}", frame, frameTime, now, now <= frameTime);

            if (now <= frameTime)
            {
                var startTime = previousFrame == null ? TimeSpan.Zero : previousTime;
                Log.Debug("[ObjectAnimationUsingKeyFrames] Branch: now <= frameTime, startTime={StartTime}, previousFrame={PreviousFrame}", startTime, previousFrame == null ? "null" : "not null");

                var segmentDurationTicks = Math.Max(1L, frameTime.Ticks - startTime.Ticks);
                Log.Debug("[ObjectAnimationUsingKeyFrames] segmentDurationTicks={SegmentDurationTicks}", segmentDurationTicks);

                var segmentProgress = (float)(now.Ticks - startTime.Ticks) / segmentDurationTicks;
                Log.Debug("[ObjectAnimationUsingKeyFrames] segmentProgress={SegmentProgress}", segmentProgress);

                var baseValue = previousFrame?.Value ?? startValue;
                Log.Debug("[ObjectAnimationUsingKeyFrames] baseValue={BaseValue}, returning interpolated result", baseValue);

                return frame.InterpolateValue(baseValue, segmentProgress);
            }

            Log.Debug("[ObjectAnimationUsingKeyFrames] Updating previousFrame and previousTime");
            previousFrame = frame;
            previousTime = frameTime;
        }

        var finalValue = ordered[^1].Frame.Value;
        Log.Debug("[ObjectAnimationUsingKeyFrames] foreach complete, returning final ordered frame value={FinalValue}", finalValue);
        return finalValue;
    }

    internal override TimeSpan ResolveNaturalDuration()
    {
        Log.Debug("[ObjectAnimationUsingKeyFrames] ResolveNaturalDuration called");

        if (Duration.HasTimeSpan)
        {
            var duration = Duration.TimeSpan!.Value;
            Log.Debug("[ObjectAnimationUsingKeyFrames] ResolveNaturalDuration returning Duration.TimeSpan={Duration}", duration);
            return duration;
        }

        if (_keyFrames.Count == 0)
        {
            Log.Debug("[ObjectAnimationUsingKeyFrames] ResolveNaturalDuration early return: _keyFrames.Count == 0, returning TimeSpan.Zero");
            return TimeSpan.Zero;
        }

        var resolved = KeyFrameTiming.ResolveNaturalDuration(_keyFrames, k => k.KeyTime, TimeSpan.FromSeconds(1));
        Log.Debug("[ObjectAnimationUsingKeyFrames] ResolveNaturalDuration returning resolved={Resolved}", resolved);
        return resolved;
    }
}
