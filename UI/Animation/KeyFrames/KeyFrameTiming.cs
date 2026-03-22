using System;
using System.Collections.Generic;
using System.Linq;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class KeyFrameTiming
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(KeyFrameTiming));

    public static TimeSpan ResolveNaturalDuration<TFrame>(
        IReadOnlyList<TFrame> frames,
        Func<TFrame, KeyTime> keyTimeSelector,
        TimeSpan dynamicFallbackDuration)
    {
        Log.Debug("[KeyFrameTiming] ResolveNaturalDuration called with frames.Count={FrameCount}, dynamicFallbackDuration={DynamicFallbackDuration}",
            frames.Count, dynamicFallbackDuration);

        if (frames.Count == 0)
        {
            Log.Debug("[KeyFrameTiming] ResolveNaturalDuration early return: frames.Count == 0, returning TimeSpan.Zero");
            return TimeSpan.Zero;
        }

        var hasExplicit = false;
        var hasDynamic = false;
        var max = TimeSpan.Zero;
        foreach (var frame in frames)
        {
            var keyTime = keyTimeSelector(frame);
            if (keyTime.IsTimeSpan)
            {
                hasExplicit = true;
                var value = keyTime.TimeSpan!.Value;
                if (value > max)
                {
                    Log.Debug("[KeyFrameTiming] ResolveNaturalDuration updating max: value={Value}, max={Max}", value, max);
                    max = value;
                }
            }
            else
            {
                hasDynamic = true;
            }
        }

        if (hasExplicit)
        {
            Log.Information("[KeyFrameTiming] ResolveNaturalDuration returning explicit max={Max}", max);
            return max;
        }

        var result = hasDynamic ? dynamicFallbackDuration : TimeSpan.Zero;
        Log.Information("[KeyFrameTiming] ResolveNaturalDuration returning hasDynamic={HasDynamic}, result={Result}", hasDynamic, result);
        return result;
    }

    public static IReadOnlyList<(TFrame Frame, TimeSpan Time)> ResolveSchedule<TFrame>(
        IReadOnlyList<TFrame> frames,
        Func<TFrame, KeyTime> keyTimeSelector,
        Func<TFrame, object?> valueSelector,
        object? startValue,
        TimeSpan totalDuration,
        Func<object?, object?, float>? distanceCalculator)
    {
        var count = frames.Count;
        Log.Debug("[KeyFrameTiming] ResolveSchedule called with count={Count}, totalDuration={TotalDuration}, hasDistanceCalculator={HasDistanceCalculator}",
            count, totalDuration, distanceCalculator != null);

        if (count == 0)
        {
            Log.Debug("[KeyFrameTiming] ResolveSchedule early return: count == 0, returning empty array");
            return Array.Empty<(TFrame Frame, TimeSpan Time)>();
        }

        var resolved = new TimeSpan?[count];
        for (var i = 0; i < count; i++)
        {
            var keyTime = keyTimeSelector(frames[i]);
            if (keyTime.IsTimeSpan)
            {
                resolved[i] = keyTime.TimeSpan!.Value;
            }
        }

        var index = 0;
        while (index < count)
        {
            if (resolved[index].HasValue)
            {
                Log.Debug("[KeyFrameTiming] ResolveSchedule skipping resolved index={Index}", index);
                index++;
                continue;
            }

            var runStart = index;
            while (index < count && !resolved[index].HasValue)
            {
                index++;
            }

            var runEnd = index - 1;
            var hasNextAnchor = index < count;

            var startTime = runStart > 0 && resolved[runStart - 1].HasValue
                ? resolved[runStart - 1]!.Value
                : TimeSpan.Zero;
            var endTime = hasNextAnchor ? resolved[index]!.Value : totalDuration;
            if (endTime < startTime)
            {
                Log.Debug("[KeyFrameTiming] ResolveSchedule clamping endTime to startTime: endTime={EndTime}, startTime={StartTime}", endTime, startTime);
                endTime = startTime;
            }

            var allPaced = distanceCalculator != null;
            if (allPaced)
            {
                for (var i = runStart; i <= runEnd; i++)
                {
                    if (keyTimeSelector(frames[i]).Type != KeyTimeType.Paced)
                    {
                        Log.Debug("[KeyFrameTiming] ResolveSchedule found non-paced frame at index={Index}, allPaced=false", i);
                        allPaced = false;
                        break;
                    }
                }
            }

            if (allPaced && TryResolvePacedRun(
                    frames,
                    resolved,
                    runStart,
                    runEnd,
                    index,
                    startTime,
                    endTime,
                    valueSelector,
                    startValue,
                    distanceCalculator!))
            {
                Log.Debug("[KeyFrameTiming] ResolveSchedule paced run resolved for runStart={RunStart}, runEnd={RunEnd}", runStart, runEnd);
                continue;
            }

            Log.Debug("[KeyFrameTiming] ResolveSchedule resolving uniform run for runStart={RunStart}, runEnd={RunEnd}", runStart, runEnd);
            ResolveUniformRun(resolved, runStart, runEnd, startTime, endTime, hasNextAnchor);
        }

        // Keep keyframe progression deterministic for ties while evaluating in timeline order.
        var result = frames
            .Select((frame, i) => (Frame: frame, Time: resolved[i] ?? TimeSpan.Zero, Index: i))
            .OrderBy(x => x.Time)
            .ThenBy(x => x.Index)
            .Select(x => (x.Frame, x.Time))
            .ToList();

        Log.Information("[KeyFrameTiming] ResolveSchedule returning {Count} scheduled keyframes", result.Count);
        return result;
    }

    private static void ResolveUniformRun(
        TimeSpan?[] resolved,
        int runStart,
        int runEnd,
        TimeSpan startTime,
        TimeSpan endTime,
        bool hasNextAnchor)
    {
        Log.Debug("[KeyFrameTiming] ResolveUniformRun called with runStart={RunStart}, runEnd={RunEnd}, startTime={StartTime}, endTime={EndTime}, hasNextAnchor={HasNextAnchor}",
            runStart, runEnd, startTime, endTime, hasNextAnchor);

        var count = runEnd - runStart + 1;
        if (count <= 0)
        {
            Log.Debug("[KeyFrameTiming] ResolveUniformRun early return: count={Count} <= 0", count);
            return;
        }

        var denominator = hasNextAnchor ? count + 1 : count;
        var ticks = Math.Max(0L, endTime.Ticks - startTime.Ticks);
        for (var i = 0; i < count; i++)
        {
            var fraction = (double)(i + 1) / denominator;
            resolved[runStart + i] = startTime + TimeSpan.FromTicks((long)(ticks * fraction));
        }

        Log.Debug("[KeyFrameTiming] ResolveUniformRun completed, resolved {Count} time slots", count);
    }

    private static bool TryResolvePacedRun<TFrame>(
        IReadOnlyList<TFrame> frames,
        TimeSpan?[] resolved,
        int runStart,
        int runEnd,
        int nextAnchorIndex,
        TimeSpan startTime,
        TimeSpan endTime,
        Func<TFrame, object?> valueSelector,
        object? startValue,
        Func<object?, object?, float> distanceCalculator)
    {
        Log.Debug("[KeyFrameTiming] TryResolvePacedRun called with runStart={RunStart}, runEnd={RunEnd}, nextAnchorIndex={NextAnchorIndex}, startTime={StartTime}, endTime={EndTime}",
            runStart, runEnd, nextAnchorIndex, startTime, endTime);

        var distances = new List<float>();
        var previous = runStart > 0 ? valueSelector(frames[runStart - 1]) : startValue;
        var cumulative = new float[runEnd - runStart + 1];
        var totalDistance = 0f;

        for (var i = runStart; i <= runEnd; i++)
        {
            var current = valueSelector(frames[i]);
            var distance = Math.Max(0f, distanceCalculator(previous, current));
            distances.Add(distance);
            totalDistance += distance;
            cumulative[i - runStart] = totalDistance;
            previous = current;
        }

        if (nextAnchorIndex < frames.Count)
        {
            var nextValue = valueSelector(frames[nextAnchorIndex]);
            totalDistance += Math.Max(0f, distanceCalculator(previous, nextValue));
            Log.Debug("[KeyFrameTiming] TryResolvePacedRun extended to next anchor, updated totalDistance={TotalDistance}", totalDistance);
        }

        if (totalDistance <= 0.0001f)
        {
            Log.Debug("[KeyFrameTiming] TryResolvePacedRun returning false: totalDistance={TotalDistance} <= 0.0001f", totalDistance);
            return false;
        }

        var spanTicks = Math.Max(0L, endTime.Ticks - startTime.Ticks);
        for (var i = runStart; i <= runEnd; i++)
        {
            var fraction = cumulative[i - runStart] / totalDistance;
            resolved[i] = startTime + TimeSpan.FromTicks((long)(spanTicks * fraction));
        }

        Log.Information("[KeyFrameTiming] TryResolvePacedRun succeeded for runStart={RunStart}, runEnd={RunEnd}, totalDistance={TotalDistance}", runStart, runEnd, totalDistance);
        return true;
    }
}
