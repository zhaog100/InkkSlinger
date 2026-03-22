using System;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using System.Runtime.CompilerServices;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class AnimationManager
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<AnimationManager>();
    private static readonly AnimationManager Instance = new();
    private readonly List<StoryboardInstance> _storyboards = new();
    private readonly Dictionary<StoryboardControlKey, StoryboardInstance> _controllableByName = new();
    private readonly Dictionary<AnimationLaneKey, AppliedLaneState> _appliedLanes = new();
    private ConditionalWeakTable<Storyboard, StoryboardInstance.PreparedStoryboardMetadata> _preparedStoryboardMetadata = new();
    private long _nextSequence;
    private int _nextStoryboardInstanceId;
    private TimeSpan _currentTime = TimeSpan.Zero;

    public static AnimationManager Current => Instance;

    public TimeSpan CurrentTime => _currentTime;

    public bool HasRunningAnimations =>
        _storyboards.Any(static storyboard => storyboard.HasTimeAdvancingAnimations);

    public void ResetForTests()
    {
        Log.Debug("[AnimationManager] ResetForTests called");
        foreach (var state in _appliedLanes.Values)
        {
            try
            {
                Log.Debug("[AnimationManager] Clearing applied lane state for key={LaneKey}", state.Sink.Key);
                state.Sink.ClearValue(state.BaseValue);
            }
            catch (TargetInvocationException ex) when (ex.InnerException is InvalidOperationException)
            {
                Log.Warning("[AnimationManager] TargetInvocationException with InvalidOperationException inner during ResetForTests for key={LaneKey}", state.Sink.Key);
                // Test reset must be best-effort even if a lane targeted a now-frozen CLR object.
            }
            catch (InvalidOperationException)
            {
                Log.Warning("[AnimationManager] InvalidOperationException during ResetForTests for key={LaneKey}", state.Sink.Key);
                // Test reset must be best-effort even if a lane targeted a now-frozen CLR object.
            }
        }

        Log.Debug("[AnimationManager] Clearing collections: appliedLanes={AppliedLanesCount}, storyboards={StoryboardsCount}, controllableByName={ControllableCount}",
            _appliedLanes.Count, _storyboards.Count, _controllableByName.Count);
        _appliedLanes.Clear();
        _preparedStoryboardMetadata = new ConditionalWeakTable<Storyboard, StoryboardInstance.PreparedStoryboardMetadata>();
        _storyboards.Clear();
        _controllableByName.Clear();
        _nextSequence = 0L;
        _currentTime = TimeSpan.Zero;
        Log.Information("[AnimationManager] ResetForTests completed");
    }

    public void Update(GameTime gameTime)
    {
        Log.Debug("[AnimationManager] Update called with gameTime={GameTime}", gameTime.TotalGameTime);
        _currentTime = gameTime.TotalGameTime;
        if (_storyboards.Count == 0 && _appliedLanes.Count == 0)
        {
            Log.Debug("[AnimationManager] Update early return: no storyboards and no applied lanes");
            return;
        }

        Log.Debug("[AnimationManager] Updating {StoryboardCount} storyboards", _storyboards.Count);
        foreach (var instance in _storyboards)
        {
            instance.Update(_currentTime);
        }

        ComposeAndApplyActiveLanes();
        CleanupCompletedStoryboards();
    }

    public void BeginStoryboard(
        Storyboard storyboard,
        FrameworkElement containingObject,
        string? controlName,
        Func<string, object?>? resolveTargetByName,
        bool isControllable,
        HandoffBehavior handoff)
    {
        Log.Information("[AnimationManager] BeginStoryboard: storyboard={StoryboardId}, containingObject={ContainingObject}, controlName={ControlName}, isControllable={IsControllable}, handoff={Handoff}",
            storyboard.GetHashCode(), containingObject.GetHashCode(), controlName, isControllable, handoff);
        var instance = new StoryboardInstance(
            this,
            storyboard,
            containingObject,
            resolveTargetByName,
            _currentTime,
            controlName,
            isControllable);

        instance.Start(handoff);
        _storyboards.Add(instance);
        Log.Debug("[AnimationManager] BeginStoryboard: added storyboard instance, storyboards count={Count}", _storyboards.Count);
        InvalidateFrozenLaneState(instance);
        if (isControllable && !string.IsNullOrWhiteSpace(controlName))
        {
            _controllableByName[new StoryboardControlKey(containingObject, controlName)] = instance;
            Log.Debug("[AnimationManager] BeginStoryboard: registered controllable with key=StoryboardControlKey({ContainingObject}, {ControlName})",
                containingObject.GetHashCode(), controlName);
        }
    }

    public void PrepareStoryboardMetadata(Storyboard storyboard)
    {
        Log.Debug("[AnimationManager] PrepareStoryboardMetadata called for storyboard={StoryboardId}", storyboard.GetHashCode());
        _ = GetOrCreatePreparedStoryboardMetadata(storyboard);
    }

    public void PauseStoryboard(Storyboard storyboard, FrameworkElement containingObject)
    {
        Log.Debug("[AnimationManager] PauseStoryboard: storyboard={StoryboardId}, containingObject={ContainingObject}",
            storyboard.GetHashCode(), containingObject.GetHashCode());
        foreach (var instance in FindInstances(storyboard, containingObject))
        {
            instance.Pause(_currentTime);
        }
    }

    public void ResumeStoryboard(Storyboard storyboard, FrameworkElement containingObject)
    {
        Log.Debug("[AnimationManager] ResumeStoryboard: storyboard={StoryboardId}, containingObject={ContainingObject}",
            storyboard.GetHashCode(), containingObject.GetHashCode());
        foreach (var instance in FindInstances(storyboard, containingObject))
        {
            instance.Resume(_currentTime);
            InvalidateFrozenLaneState(instance);
        }
    }

    public void StopStoryboard(Storyboard storyboard, FrameworkElement containingObject)
    {
        Log.Debug("[AnimationManager] StopStoryboard: storyboard={StoryboardId}, containingObject={ContainingObject}",
            storyboard.GetHashCode(), containingObject.GetHashCode());
        foreach (var instance in FindInstances(storyboard, containingObject))
        {
            instance.Stop();
        }
    }

    public void RemoveStoryboard(Storyboard storyboard, FrameworkElement containingObject)
    {
        Log.Debug("[AnimationManager] RemoveStoryboard: storyboard={StoryboardId}, containingObject={ContainingObject}",
            storyboard.GetHashCode(), containingObject.GetHashCode());
        foreach (var instance in FindInstances(storyboard, containingObject))
        {
            instance.Remove();
        }
    }

    public void SeekStoryboard(Storyboard storyboard, FrameworkElement containingObject, TimeSpan offset)
    {
        Log.Debug("[AnimationManager] SeekStoryboard: storyboard={StoryboardId}, containingObject={ContainingObject}, offset={Offset}",
            storyboard.GetHashCode(), containingObject.GetHashCode(), offset);
        foreach (var instance in FindInstances(storyboard, containingObject))
        {
            instance.Seek(offset, TimeSeekOrigin.BeginTime, _currentTime);
            InvalidateFrozenLaneState(instance);
        }
    }

    public void SetStoryboardSpeedRatio(Storyboard storyboard, FrameworkElement containingObject, float speedRatio)
    {
        Log.Debug("[AnimationManager] SetStoryboardSpeedRatio: storyboard={StoryboardId}, containingObject={ContainingObject}, speedRatio={SpeedRatio}",
            storyboard.GetHashCode(), containingObject.GetHashCode(), speedRatio);
        foreach (var instance in FindInstances(storyboard, containingObject))
        {
            instance.SpeedRatio = Math.Max(0.01f, speedRatio);
            InvalidateFrozenLaneState(instance);
        }
    }

    public void SkipStoryboardToFill(Storyboard storyboard, FrameworkElement containingObject)
    {
        Log.Debug("[AnimationManager] SkipStoryboardToFill: storyboard={StoryboardId}, containingObject={ContainingObject}",
            storyboard.GetHashCode(), containingObject.GetHashCode());
        foreach (var instance in FindInstances(storyboard, containingObject))
        {
            instance.SkipToFill(_currentTime);
            InvalidateFrozenLaneState(instance);
        }
    }

    internal bool TryResolveControllable(FrameworkElement containingObject, string controlName, out StoryboardInstance? instance)
    {
        Log.Debug("[AnimationManager] TryResolveControllable: containingObject={ContainingObject}, controlName={ControlName}",
            containingObject.GetHashCode(), controlName);
        var result = _controllableByName.TryGetValue(new StoryboardControlKey(containingObject, controlName), out instance);
        Log.Debug("[AnimationManager] TryResolveControllable result={Result}, instance={InstanceDebugId}",
            result, instance?.DebugId);
        return result;
    }

    internal void SetControllableSpeedRatio(StoryboardInstance instance, float speedRatio)
    {
        Log.Debug("[AnimationManager] SetControllableSpeedRatio: instance={InstanceDebugId}, speedRatio={SpeedRatio}",
            instance.DebugId, speedRatio);
        instance.SpeedRatio = Math.Max(0.01f, speedRatio);
        InvalidateFrozenLaneState(instance);
    }

    internal long ReserveSequence()
    {
        var result = ++_nextSequence;
        Log.Debug("[AnimationManager] ReserveSequence: returning {Sequence}", result);
        return result;
    }

    internal int ReserveStoryboardInstanceId()
    {
        var result = ++_nextStoryboardInstanceId;
        Log.Debug("[AnimationManager] ReserveStoryboardInstanceId: returning {InstanceId}", result);
        return result;
    }

    internal void RemoveFromLane(AnimationLaneKey key, StoryboardInstance owner, HandoffBehavior handoff)
    {
        Log.Debug("[AnimationManager] RemoveFromLane: key={LaneKey}, owner={OwnerDebugId}, handoff={Handoff}",
            key, owner.DebugId, handoff);
        if (handoff != HandoffBehavior.SnapshotAndReplace)
        {
            Log.Debug("[AnimationManager] RemoveFromLane early return: handoff != SnapshotAndReplace");
            return;
        }

        InvalidateFrozenLaneState(key);

        foreach (var instance in _storyboards)
        {
            if (ReferenceEquals(instance, owner))
            {
                continue;
            }

            instance.RemoveLane(key);
        }
    }

    internal void RemoveFromLanes(IReadOnlyCollection<AnimationLaneKey> keys, StoryboardInstance owner, HandoffBehavior handoff)
    {
        Log.Debug("[AnimationManager] RemoveFromLanes: keyCount={KeyCount}, owner={OwnerDebugId}, handoff={Handoff}",
            keys.Count, owner.DebugId, handoff);
        if (handoff != HandoffBehavior.SnapshotAndReplace || keys.Count == 0)
        {
            Log.Debug("[AnimationManager] RemoveFromLanes early return: handoff != SnapshotAndReplace or keys empty");
            return;
        }

        foreach (var key in keys)
        {
            InvalidateFrozenLaneState(key);
        }

        foreach (var instance in _storyboards)
        {
            if (ReferenceEquals(instance, owner))
            {
                continue;
            }

            instance.RemoveLanes(keys);
        }
    }

    private IEnumerable<StoryboardInstance> FindInstances(Storyboard storyboard, FrameworkElement containingObject)
    {
        Log.Debug("[AnimationManager] FindInstances: storyboard={StoryboardId}, containingObject={ContainingObject}",
            storyboard.GetHashCode(), containingObject.GetHashCode());
        var result = _storyboards.Where(s => ReferenceEquals(s.Storyboard, storyboard) && ReferenceEquals(s.Scope, containingObject));
        var count = result.Count();
        Log.Debug("[AnimationManager] FindInstances: found {Count} instances", count);
        return result;
    }

    internal StoryboardInstance.PreparedStoryboardMetadata GetOrCreatePreparedStoryboardMetadata(Storyboard storyboard)
    {
        Log.Debug("[AnimationManager] GetOrCreatePreparedStoryboardMetadata: storyboard={StoryboardId}", storyboard.GetHashCode());
        if (_preparedStoryboardMetadata.TryGetValue(storyboard, out var prepared))
        {
            Log.Debug("[AnimationManager] GetOrCreatePreparedStoryboardMetadata: cache hit");
            return prepared;
        }

        Log.Debug("[AnimationManager] GetOrCreatePreparedStoryboardMetadata: cache miss, creating new metadata");
        prepared = StoryboardInstance.PreparedStoryboardMetadata.Create(storyboard);
        _preparedStoryboardMetadata.Add(storyboard, prepared);
        return prepared;
    }

    private void ComposeAndApplyActiveLanes()
    {
        Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes entered");
        var activeByLane = new Dictionary<AnimationLaneKey, List<LaneContribution>>();
        foreach (var storyboard in _storyboards)
        {
            foreach (var entry in storyboard.Entries)
            {
                if (_appliedLanes.TryGetValue(entry.Key, out var appliedState) && appliedState.IsParkedFrozen)
                {
                    continue;
                }

                if (!entry.TryGetContribution(out var contribution))
                {
                    continue;
                }

                if (!activeByLane.TryGetValue(contribution.Key, out var lane))
                {
                    lane = new List<LaneContribution>();
                    activeByLane[contribution.Key] = lane;
                }

                lane.Add(contribution);
            }
        }

        Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: active lanes computed, processing inactives");
        var inactive = _appliedLanes.Keys.Where(k => !activeByLane.ContainsKey(k)).ToList();
        foreach (var key in inactive)
        {
            var state = _appliedLanes[key];
            if (state.IsParkedFrozen && HasLiveContributionForLane(key))
            {
                Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: skipping inactive key={LaneKey} due to live contribution", key);
                continue;
            }

            Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: clearing and removing inactive key={LaneKey}", key);
            state.Sink.ClearValue(state.BaseValue);
            _appliedLanes.Remove(key);
        }

        Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: processing {ActiveLaneCount} active lanes", activeByLane.Count);
        foreach (var pair in activeByLane)
        {
            var key = pair.Key;
            var laneContributions = pair.Value.OrderBy(c => c.Sequence).ToList();
            var sink = laneContributions[0].Sink;
            if (!_appliedLanes.TryGetValue(key, out var applied))
            {
                Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: creating new AppliedLaneState for key={LaneKey}", key);
                applied = new AppliedLaneState(sink, sink.GetValue());
                _appliedLanes[key] = applied;
            }

            var hasTimeAdvancingContribution = laneContributions.Exists(static contribution => contribution.IsTimeAdvancing);
            var contributionSignature = 0;
            if (!hasTimeAdvancingContribution)
            {
                contributionSignature = ComputeContributionSignature(laneContributions);
                if (applied.HasFrozenContributionSignature && applied.FrozenContributionSignature == contributionSignature)
                {
                    Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: parking frozen for key={LaneKey}, signature={Signature}", key, contributionSignature);
                    applied.IsParkedFrozen = true;
                    continue;
                }
            }

            object? current = applied.BaseValue;
            for (var i = 0; i < laneContributions.Count; i++)
            {
                var contribution = laneContributions[i];
                current = i == 0
                    ? contribution.Value
                    : ComposeValue(current, contribution.OriginValue, contribution.Value);
            }

            var converted = ConvertForSinkType(current, sink.ValueType);
            if (!applied.HasLastAppliedValue || !ValuesEqual(applied.LastAppliedValue, converted))
            {
                Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: setting value for key={LaneKey}", key);
                sink.SetValue(converted);
                applied.LastAppliedValue = converted;
                applied.HasLastAppliedValue = true;
            }

            if (hasTimeAdvancingContribution)
            {
                Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: time-advancing contribution for key={LaneKey}", key);
                applied.HasFrozenContributionSignature = false;
                applied.FrozenContributionSignature = 0;
                applied.IsParkedFrozen = false;
            }
            else
            {
                Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes: freezing contribution for key={LaneKey}, signature={Signature}", key, contributionSignature);
                applied.HasFrozenContributionSignature = true;
                applied.FrozenContributionSignature = contributionSignature;
                applied.IsParkedFrozen = true;
            }
        }
        Log.Debug("[AnimationManager] ComposeAndApplyActiveLanes completed");
    }

    private bool HasLiveContributionForLane(AnimationLaneKey key)
    {
        foreach (var storyboard in _storyboards)
        {
            foreach (var entry in storyboard.Entries)
            {
                if (!entry.Key.Equals(key))
                {
                    continue;
                }

                if (entry.TryGetContribution(out _))
                {
                    return true;
                }
            }
        }

        return false;
    }

    private void InvalidateFrozenLaneState(StoryboardInstance storyboard)
    {
        Log.Debug("[AnimationManager] InvalidateFrozenLaneState for storyboard instance={InstanceDebugId}", storyboard.DebugId);
        foreach (var entry in storyboard.Entries)
        {
            InvalidateFrozenLaneState(entry.Key);
        }
    }

    private void InvalidateFrozenLaneState(AnimationLaneKey key)
    {
        if (!_appliedLanes.TryGetValue(key, out var state))
        {
            Log.Debug("[AnimationManager] InvalidateFrozenLaneState: key={LaneKey} not found in applied lanes", key);
            return;
        }

        Log.Debug("[AnimationManager] InvalidateFrozenLaneState: invalidating key={LaneKey}", key);
        state.IsParkedFrozen = false;
        state.HasFrozenContributionSignature = false;
        state.FrozenContributionSignature = 0;
    }

    private static int ComputeContributionSignature(IReadOnlyList<LaneContribution> contributions)
    {
        var hash = new HashCode();
        for (var i = 0; i < contributions.Count; i++)
        {
            var contribution = contributions[i];
            hash.Add(contribution.OwnerStoryboardInstanceId);
            hash.Add(contribution.Sequence);
            hash.Add(contribution.TargetPropertyPath, StringComparer.Ordinal);
            hash.Add(ComputeValueHashCode(contribution.Value));
        }

        return hash.ToHashCode();
    }

    private static int ComputeValueHashCode(object? value)
    {
        if (value == null)
        {
            return 0;
        }

        return value switch
        {
            float number => HashCode.Combine(number),
            double number => HashCode.Combine(number),
            decimal number => HashCode.Combine(number),
            Vector2 vector => HashCode.Combine(vector.X, vector.Y),
            Thickness thickness => HashCode.Combine(thickness.Left, thickness.Top, thickness.Right, thickness.Bottom),
            Color color => HashCode.Combine(color.R, color.G, color.B, color.A),
            _ => value.GetHashCode()
        };
    }

    private static bool ValuesEqual(object? left, object? right)
    {
        if (ReferenceEquals(left, right))
        {
            return true;
        }

        if (left == null || right == null)
        {
            return false;
        }

        return left switch
        {
            float leftFloat when right is float rightFloat => leftFloat.Equals(rightFloat),
            double leftDouble when right is double rightDouble => leftDouble.Equals(rightDouble),
            decimal leftDecimal when right is decimal rightDecimal => leftDecimal.Equals(rightDecimal),
            Vector2 leftVector when right is Vector2 rightVector => leftVector.Equals(rightVector),
            Thickness leftThickness when right is Thickness rightThickness =>
                leftThickness.Left.Equals(rightThickness.Left) &&
                leftThickness.Top.Equals(rightThickness.Top) &&
                leftThickness.Right.Equals(rightThickness.Right) &&
                leftThickness.Bottom.Equals(rightThickness.Bottom),
            Color leftColor when right is Color rightColor => leftColor.Equals(rightColor),
            _ => left.Equals(right)
        };
    }

    private static object? ComposeValue(object? current, object? origin, object? value)
    {
        if (value == null)
        {
            return current;
        }

        if (current == null || origin == null)
        {
            return value;
        }

        if (TryConvertToDouble(current, out var currentDouble) &&
            TryConvertToDouble(origin, out var originDouble) &&
            TryConvertToDouble(value, out var valueDouble))
        {
            return currentDouble + (valueDouble - originDouble);
        }

        if (current is Color currentColor && origin is Color originColor && value is Color valueColor)
        {
            var dr = valueColor.R - originColor.R;
            var dg = valueColor.G - originColor.G;
            var db = valueColor.B - originColor.B;
            var da = valueColor.A - originColor.A;
            return new Color(
                (byte)Math.Clamp(currentColor.R + dr, byte.MinValue, byte.MaxValue),
                (byte)Math.Clamp(currentColor.G + dg, byte.MinValue, byte.MaxValue),
                (byte)Math.Clamp(currentColor.B + db, byte.MinValue, byte.MaxValue),
                (byte)Math.Clamp(currentColor.A + da, byte.MinValue, byte.MaxValue));
        }

        if (current is Vector2 currentPoint && origin is Vector2 originPoint && value is Vector2 valuePoint)
        {
            return currentPoint + (valuePoint - originPoint);
        }

        if (current is Thickness currentThickness &&
            origin is Thickness originThickness &&
            value is Thickness valueThickness)
        {
            return new Thickness(
                currentThickness.Left + (valueThickness.Left - originThickness.Left),
                currentThickness.Top + (valueThickness.Top - originThickness.Top),
                currentThickness.Right + (valueThickness.Right - originThickness.Right),
                currentThickness.Bottom + (valueThickness.Bottom - originThickness.Bottom));
        }

        return value;
    }

    private static object? ConvertForSinkType(object? value, Type targetType)
    {
        if (value == null)
        {
            return null;
        }

        if (targetType.IsInstanceOfType(value))
        {
            return value;
        }

        if (targetType == typeof(float) && value is double asDouble)
        {
            return (float)asDouble;
        }

        if (targetType == typeof(double) && value is float asFloat)
        {
            return (double)asFloat;
        }

        return Convert.ChangeType(value, targetType, System.Globalization.CultureInfo.InvariantCulture);
    }

    private static bool TryConvertToDouble(object value, out double result)
    {
        switch (value)
        {
            case byte b:
                result = b;
                return true;
            case sbyte sb:
                result = sb;
                return true;
            case short s:
                result = s;
                return true;
            case ushort us:
                result = us;
                return true;
            case int i:
                result = i;
                return true;
            case uint ui:
                result = ui;
                return true;
            case long l:
                result = l;
                return true;
            case ulong ul:
                result = ul;
                return true;
            case float f:
                result = f;
                return true;
            case double d:
                result = d;
                return true;
            case decimal m:
                result = (double)m;
                return true;
            default:
                result = 0d;
                return false;
        }
    }

    private void CleanupCompletedStoryboards()
    {
        Log.Debug("[AnimationManager] CleanupCompletedStoryboards: starting with {Count} storyboards", _storyboards.Count);
        for (var i = _storyboards.Count - 1; i >= 0; i--)
        {
            var instance = _storyboards[i];
            if (!instance.IsCompleted)
            {
                continue;
            }

            Log.Debug("[AnimationManager] CleanupCompletedStoryboards: removing completed instance={InstanceDebugId} at index={Index}",
                instance.DebugId, i);
            _storyboards.RemoveAt(i);
            if (instance.ControlName != null)
            {
                _controllableByName.Remove(new StoryboardControlKey(instance.Scope, instance.ControlName));
                Log.Debug("[AnimationManager] CleanupCompletedStoryboards: removed controllable entry for {ControlName}", instance.ControlName);
            }
        }
        Log.Debug("[AnimationManager] CleanupCompletedStoryboards: completed with {Count} storyboards remaining", _storyboards.Count);
    }

    private sealed class AppliedLaneState
    {
        public AppliedLaneState(AnimationValueSink sink, object? baseValue)
        {
            Sink = sink;
            BaseValue = baseValue;
        }

        public AnimationValueSink Sink { get; }

        public object? BaseValue { get; }

        public object? LastAppliedValue { get; set; }

        public bool HasLastAppliedValue { get; set; }

        public int FrozenContributionSignature { get; set; }

        public bool HasFrozenContributionSignature { get; set; }

        public bool IsParkedFrozen { get; set; }
    }
}

internal sealed class StoryboardInstance
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<StoryboardInstance>();
    private readonly AnimationManager _manager;
    private readonly List<AnimationLaneEntry> _entries = new();
    private readonly Func<string, object?>? _resolveTargetByName;
    private TimeSpan _startedAt;
    private TimeSpan _pauseStartedAt;
    private TimeSpan _pausedDuration = TimeSpan.Zero;

    public StoryboardInstance(
        AnimationManager manager,
        Storyboard storyboard,
        FrameworkElement scope,
        Func<string, object?>? resolveTargetByName,
        TimeSpan startedAt,
        string? controlName,
        bool isControllable)
    {
        Log.Debug("[AnimationManager] StoryboardInstance constructor: storyboard={StoryboardId}, scope={ScopeId}, controlName={ControlName}, isControllable={IsControllable}",
            storyboard.GetHashCode(), scope.GetHashCode(), controlName, isControllable);
        _manager = manager;
        Storyboard = storyboard;
        Scope = scope;
        _resolveTargetByName = resolveTargetByName;
        _startedAt = startedAt;
        ControlName = controlName;
        IsControllable = isControllable;
        DebugId = manager.ReserveStoryboardInstanceId();
        Log.Information("[AnimationManager] StoryboardInstance created: debugId={DebugId}", DebugId);
    }

    public int DebugId { get; }

    public Storyboard Storyboard { get; }

    public FrameworkElement Scope { get; }

    public string? ControlName { get; }

    public bool IsControllable { get; }

    public bool IsCompleted { get; private set; }

    public bool IsPaused { get; private set; }

    public bool HasTimeAdvancingAnimations =>
        !IsCompleted &&
        !IsPaused &&
        _entries.Exists(static entry => entry.IsTimeAdvancing && !entry.IsStopped);

    public float SpeedRatio { get; set; } = 1f;

    public IReadOnlyList<AnimationLaneEntry> Entries => _entries;

    public void Start(HandoffBehavior handoff)
    {
        Log.Information("[AnimationManager] StoryboardInstance.Start: debugId={DebugId}, handoff={Handoff}", DebugId, handoff);
        var laneKeysToReplace = new HashSet<AnimationLaneKey>();
        var resolvedTargetCache = new Dictionary<string, object?>(StringComparer.Ordinal);
        var preparedMetadata = _manager.GetOrCreatePreparedStoryboardMetadata(Storyboard);

        Log.Debug("[AnimationManager] StoryboardInstance.Start: processing {LaneCount} lanes for debugId={DebugId}",
            preparedMetadata.Lanes.Count, DebugId);
        foreach (var descriptor in preparedMetadata.Lanes)
        {
            var target = ResolveTarget(descriptor.Animation, Scope, _resolveTargetByName, resolvedTargetCache);
            if (target == null)
            {
                Log.Debug("[AnimationManager] StoryboardInstance.Start: target unresolved for animation, skipping lane");
                continue;
            }

            var sink = AnimationPropertyPathResolver.Resolve(target, descriptor.Animation.TargetProperty);
            if (sink == null)
            {
                Log.Debug("[AnimationManager] StoryboardInstance.Start: sink unresolved for target={Target}, property={Property}",
                    target.GetHashCode(), descriptor.Animation.TargetProperty);
                continue;
            }

            laneKeysToReplace.Add(sink.Key);
            _entries.Add(
                new AnimationLaneEntry(
                    sink,
                    descriptor.Animation,
                    _startedAt,
                    _manager.ReserveSequence(),
                    descriptor.ParentBeginOffset,
                    descriptor.ParentSpeedRatio,
                    DebugId,
                    ControlName,
                    descriptor.Animation.TargetProperty));
            Log.Debug("[AnimationManager] StoryboardInstance.Start: added lane entry for property={Property}", descriptor.Animation.TargetProperty);
        }

        _manager.RemoveFromLanes(laneKeysToReplace, this, handoff);
        IsCompleted = _entries.Count == 0;
        Log.Information("[AnimationManager] StoryboardInstance.Start completed: debugId={DebugId}, isCompleted={IsCompleted}, entries={EntryCount}",
            DebugId, IsCompleted, _entries.Count);
    }

    public void Update(TimeSpan now)
    {
        Log.Debug("[AnimationManager] StoryboardInstance.Update: debugId={DebugId}, now={Now}", DebugId, now);
        if (IsCompleted || IsPaused)
        {
            Log.Debug("[AnimationManager] StoryboardInstance.Update early return: isCompleted={IsCompleted}, isPaused={IsPaused}", IsCompleted, IsPaused);
            return;
        }

        foreach (var entry in _entries)
        {
            entry.SpeedRatio = SpeedRatio * Math.Max(0.01f, entry.Animation.SpeedRatio);
            entry.Advance(now, _pausedDuration);
        }

        IsCompleted = _entries.All(e => e.IsStopped);
        Log.Debug("[AnimationManager] StoryboardInstance.Update completed: debugId={DebugId}, isCompleted={IsCompleted}", DebugId, IsCompleted);
    }

    public void Pause(TimeSpan now)
    {
        Log.Debug("[AnimationManager] StoryboardInstance.Pause: debugId={DebugId}, now={Now}", DebugId, now);
        if (IsCompleted || IsPaused)
        {
            Log.Debug("[AnimationManager] StoryboardInstance.Pause early return: isCompleted={IsCompleted}, isPaused={IsPaused}", IsCompleted, IsPaused);
            return;
        }

        IsPaused = true;
        _pauseStartedAt = now;
        Log.Information("[AnimationManager] StoryboardInstance.Pause completed: debugId={DebugId}", DebugId);
    }

    public void Resume(TimeSpan now)
    {
        Log.Debug("[AnimationManager] StoryboardInstance.Resume: debugId={DebugId}, now={Now}", DebugId, now);
        if (IsCompleted || !IsPaused)
        {
            Log.Debug("[AnimationManager] StoryboardInstance.Resume early return: isCompleted={IsCompleted}, isPaused={IsPaused}", IsCompleted, IsPaused);
            return;
        }

        IsPaused = false;
        _pausedDuration += now - _pauseStartedAt;
        Log.Information("[AnimationManager] StoryboardInstance.Resume completed: debugId={DebugId}, totalPausedDuration={PausedDuration}", DebugId, _pausedDuration);
    }

    public void Stop()
    {
        Log.Debug("[AnimationManager] StoryboardInstance.Stop: debugId={DebugId}", DebugId);
        foreach (var entry in _entries)
        {
            entry.Stop();
        }

        IsCompleted = true;
        Log.Information("[AnimationManager] StoryboardInstance.Stop completed: debugId={DebugId}", DebugId);
    }

    public void Remove()
    {
        Log.Debug("[AnimationManager] StoryboardInstance.Remove: debugId={DebugId}", DebugId);
        foreach (var entry in _entries)
        {
            entry.Remove();
        }

        IsCompleted = true;
        Log.Information("[AnimationManager] StoryboardInstance.Remove completed: debugId={DebugId}", DebugId);
    }

    public void Seek(TimeSpan offset, TimeSeekOrigin origin, TimeSpan now)
    {
        Log.Debug("[AnimationManager] StoryboardInstance.Seek: debugId={DebugId}, offset={Offset}, origin={Origin}, now={Now}",
            DebugId, offset, origin, now);
        var clamped = offset < TimeSpan.Zero ? TimeSpan.Zero : offset;
        if (origin == TimeSeekOrigin.Duration)
        {
            var total = ResolveStoryboardDuration();
            clamped = total - clamped;
            if (clamped < TimeSpan.Zero)
            {
                clamped = TimeSpan.Zero;
            }
        }

        _startedAt = now - clamped;
        _pausedDuration = TimeSpan.Zero;
        if (IsPaused)
        {
            _pauseStartedAt = now;
        }

        foreach (var entry in _entries)
        {
            entry.Seek(now, _startedAt);
        }
        Log.Debug("[AnimationManager] StoryboardInstance.Seek completed: debugId={DebugId}, newStartedAt={StartedAt}", DebugId, _startedAt);
    }

    public void SkipToFill(TimeSpan now)
    {
        Log.Debug("[AnimationManager] StoryboardInstance.SkipToFill: debugId={DebugId}, now={Now}", DebugId, now);
        if (Storyboard.RepeatBehavior.IsForever)
        {
            Log.Debug("[AnimationManager] StoryboardInstance.SkipToFill early return: forever repeat behavior");
            return;
        }

        foreach (var entry in _entries)
        {
            entry.SkipToFill(now, _startedAt);
        }

        IsCompleted = _entries.All(e => e.IsStopped);
        Log.Debug("[AnimationManager] StoryboardInstance.SkipToFill completed: debugId={DebugId}, isCompleted={IsCompleted}", DebugId, IsCompleted);
    }

    public void RemoveLane(AnimationLaneKey key)
    {
        Log.Debug("[AnimationManager] StoryboardInstance.RemoveLane: debugId={DebugId}, key={LaneKey}", DebugId, key);
        foreach (var entry in _entries)
        {
            if (entry.Key.Equals(key))
            {
                entry.Remove();
            }
        }
    }

    public void RemoveLanes(IReadOnlyCollection<AnimationLaneKey> keys)
    {
        Log.Debug("[AnimationManager] StoryboardInstance.RemoveLanes: debugId={DebugId}, keyCount={KeyCount}", DebugId, keys.Count);
        if (keys.Count == 0)
        {
            Log.Debug("[AnimationManager] StoryboardInstance.RemoveLanes early return: empty keys");
            return;
        }

        foreach (var entry in _entries)
        {
            if (keys.Contains(entry.Key))
            {
                entry.Remove();
            }
        }
    }

    private TimeSpan ResolveStoryboardDuration()
    {
        if (_entries.Count == 0)
        {
            return TimeSpan.Zero;
        }

        return _entries.Max(e => e.GetTotalDurationWithOffsets());
    }

    private static IEnumerable<LeafAnimationDescriptor> EnumerateLeafAnimations(
        Storyboard storyboard,
        TimeSpan parentBeginOffset,
        float parentSpeedRatio)
    {
        foreach (var child in storyboard.Children)
        {
            if (child is AnimationTimeline animation)
            {
                yield return new LeafAnimationDescriptor(animation, parentBeginOffset, parentSpeedRatio);
                continue;
            }

            if (child is Storyboard nested)
            {
                var nestedOffset = parentBeginOffset + nested.BeginTime;
                var nestedSpeed = parentSpeedRatio * Math.Max(0.01f, nested.SpeedRatio);
                foreach (var descriptor in EnumerateLeafAnimations(nested, nestedOffset, nestedSpeed))
                {
                    yield return descriptor;
                }
            }
        }
    }

    private static object? ResolveTarget(
        AnimationTimeline animation,
        FrameworkElement scope,
        Func<string, object?>? resolveByName,
        Dictionary<string, object?> resolvedTargetCache)
    {
        if (string.IsNullOrWhiteSpace(animation.TargetName))
        {
            return scope;
        }

        if (resolvedTargetCache.TryGetValue(animation.TargetName, out var cached))
        {
            return cached;
        }

        if (resolveByName != null)
        {
            var fromResolver = resolveByName(animation.TargetName);
            if (fromResolver != null)
            {
                resolvedTargetCache[animation.TargetName] = fromResolver;
                return fromResolver;
            }
        }

        var scoped = NameScopeService.FindName(scope, animation.TargetName);
        if (scoped != null)
        {
            resolvedTargetCache[animation.TargetName] = scoped;
            return scoped;
        }

        var resolved = scope.FindName(animation.TargetName);
        resolvedTargetCache[animation.TargetName] = resolved;
        return resolved;
    }

    internal readonly struct LeafAnimationDescriptor
    {
        public LeafAnimationDescriptor(AnimationTimeline animation, TimeSpan parentBeginOffset, float parentSpeedRatio)
        {
            Animation = animation;
            ParentBeginOffset = parentBeginOffset;
            ParentSpeedRatio = parentSpeedRatio;
        }

        public AnimationTimeline Animation { get; }

        public TimeSpan ParentBeginOffset { get; }

        public float ParentSpeedRatio { get; }
    }

    internal sealed class PreparedStoryboardMetadata
    {
        private PreparedStoryboardMetadata(List<LeafAnimationDescriptor> lanes)
        {
            Lanes = lanes;
        }

        internal IReadOnlyList<LeafAnimationDescriptor> Lanes { get; }

        internal static PreparedStoryboardMetadata Create(Storyboard storyboard)
        {
            var lanes = new List<LeafAnimationDescriptor>();
            foreach (var descriptor in EnumerateLeafAnimations(storyboard, TimeSpan.Zero, 1f))
            {
                lanes.Add(descriptor);
            }

            return new PreparedStoryboardMetadata(lanes);
        }
    }

}

internal sealed class AnimationLaneEntry
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<AnimationLaneEntry>();
    private readonly AnimationValueSink _sink;
    private readonly object? _originValue;
    private readonly object? _destinationValue;
    private readonly TimeSpan _parentBeginOffset;
    private readonly float _parentSpeedRatio;
    private readonly int _ownerStoryboardInstanceId;
    private readonly string? _ownerControlName;
    private readonly string _targetPropertyPath;
    private TimeSpan _startedAt;

    public AnimationLaneEntry(
        AnimationValueSink sink,
        AnimationTimeline animation,
        TimeSpan startedAt,
        long sequence,
        TimeSpan parentBeginOffset,
        float parentSpeedRatio,
        int ownerStoryboardInstanceId,
        string? ownerControlName,
        string targetPropertyPath)
    {
        Log.Debug("[AnimationManager] AnimationLaneEntry constructor: sequence={Sequence}, targetPropertyPath={PropertyPath}",
            sequence, targetPropertyPath);
        _sink = sink;
        Animation = animation;
        _startedAt = startedAt;
        Sequence = sequence;
        _parentBeginOffset = parentBeginOffset;
        _parentSpeedRatio = parentSpeedRatio;
        _ownerStoryboardInstanceId = ownerStoryboardInstanceId;
        _ownerControlName = ownerControlName;
        _targetPropertyPath = targetPropertyPath;
        _originValue = sink.GetValue();
        _destinationValue = _originValue;
    }

    public AnimationLaneKey Key => _sink.Key;

    public AnimationTimeline Animation { get; }

    public long Sequence { get; }

    public bool IsStopped { get; private set; }

    public bool IsTimeAdvancing { get; private set; }

    public float SpeedRatio { get; set; } = 1f;

    public void Seek(TimeSpan now, TimeSpan startedAt)
    {
        Log.Debug("[AnimationManager] AnimationLaneEntry.Seek: sequence={Sequence}, now={Now}, startedAt={StartedAt}",
            Sequence, now, startedAt);
        if (IsStopped)
        {
            Log.Debug("[AnimationManager] AnimationLaneEntry.Seek early return: isStopped=true");
            return;
        }

        _isForcedFillHold = false;
        _startedAt = startedAt;
        Advance(now, TimeSpan.Zero);
    }

    public void SkipToFill(TimeSpan now, TimeSpan startedAt)
    {
        Log.Debug("[AnimationManager] AnimationLaneEntry.SkipToFill: sequence={Sequence}, now={Now}, startedAt={StartedAt}",
            Sequence, now, startedAt);
        if (IsStopped)
        {
            Log.Debug("[AnimationManager] AnimationLaneEntry.SkipToFill early return: isStopped=true");
            return;
        }

        _startedAt = startedAt;
        _isForcedFillHold = false;
        IsTimeAdvancing = false;

        // Forever timelines do not have a terminal fill boundary to skip to.
        if (Animation.RepeatBehavior.IsForever)
        {
            Log.Debug("[AnimationManager] AnimationLaneEntry.SkipToFill early return: forever repeat behavior");
            return;
        }

        var effectiveDuration = ResolveEffectiveDuration(Animation);
        var totalActiveDuration = ResolveTotalActiveDuration(Animation, effectiveDuration);
        var totalActiveTicks = totalActiveDuration.Ticks;
        if (totalActiveTicks <= 0L)
        {
            totalActiveTicks = effectiveDuration.Ticks;
        }

        if (Animation.FillBehavior == FillBehavior.Stop)
        {
            IsStopped = true;
            _isForcedFillHold = false;
            _latest = null;
            Log.Debug("[AnimationManager] AnimationLaneEntry.SkipToFill: FillBehavior=Stop, marking stopped");
            return;
        }

        var cycleProgress = effectiveDuration.Ticks <= 0L
            ? 1f
            : ComputeCycleProgress(totalActiveTicks, effectiveDuration.Ticks, Animation.AutoReverse);
        var holdValue = ConvertForSink(Animation.GetCurrentValue(_originValue, _destinationValue, cycleProgress));
        _latest = new LaneContribution(
            Key,
            _sink,
            Sequence,
            _originValue,
            holdValue,
            isTimeAdvancing: false,
            _ownerStoryboardInstanceId,
            _ownerControlName,
            _targetPropertyPath);
        _isForcedFillHold = true;
        Log.Debug("[AnimationManager] AnimationLaneEntry.SkipToFill: hold value applied, _isForcedFillHold=true");
    }

    public void Stop()
    {
        Log.Debug("[AnimationManager] AnimationLaneEntry.Stop: sequence={Sequence}", Sequence);
        IsStopped = true;
        _isForcedFillHold = false;
        IsTimeAdvancing = false;
    }

    public void Remove()
    {
        Log.Debug("[AnimationManager] AnimationLaneEntry.Remove: sequence={Sequence}", Sequence);
        IsStopped = true;
        _isForcedFillHold = false;
        IsTimeAdvancing = false;
    }

    public void Advance(TimeSpan now, TimeSpan pausedDuration)
    {
        Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: sequence={Sequence}, now={Now}, pausedDuration={PausedDuration}",
            Sequence, now, pausedDuration);
        if (IsStopped)
        {
            Log.Debug("[AnimationManager] AnimationLaneEntry.Advance early return: isStopped=true");
            return;
        }

        if (_isForcedFillHold)
        {
            Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: _isForcedFillHold=true, setting isTimeAdvancing=false");
            IsTimeAdvancing = false;
            return;
        }

        var startAt = _startedAt + _parentBeginOffset + Animation.BeginTime + pausedDuration;
        var elapsed = now - startAt;
        if (elapsed < TimeSpan.Zero)
        {
            Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: elapsed < 0, resetting");
            _latest = null;
            IsTimeAdvancing = false;
            return;
        }

        var effectiveDuration = ResolveEffectiveDuration(Animation);
        if (effectiveDuration <= TimeSpan.Zero)
        {
            Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: effectiveDuration <= 0, handling zero-duration case");
            var finalValue = ConvertForSink(Animation.GetCurrentValue(_originValue, _destinationValue, 1f));
            if (Animation.FillBehavior == FillBehavior.Stop)
            {
                IsStopped = true;
                IsTimeAdvancing = false;
                _latest = null;
                Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: zero-duration FillBehavior.Stop, marking stopped");
            }
            else
            {
                IsTimeAdvancing = false;
                _latest = new LaneContribution(
                    Key,
                    _sink,
                    Sequence,
                    _originValue,
                    finalValue,
                    isTimeAdvancing: false,
                    _ownerStoryboardInstanceId,
                    _ownerControlName,
                    _targetPropertyPath);
                Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: zero-duration FillBehavior.HoldEnd, holding final value");
            }

            return;
        }

        var scaledTicks = (long)(elapsed.Ticks * SpeedRatio * _parentSpeedRatio);
        var scaled = TimeSpan.FromTicks(Math.Max(0L, scaledTicks));
        var cycleTicks = effectiveDuration.Ticks;
        var totalActiveDuration = ResolveTotalActiveDuration(Animation, effectiveDuration);
        var totalActiveTicks = Math.Max(0L, totalActiveDuration.Ticks);
        var scaledTicksClamped = Math.Max(0L, scaled.Ticks);

        if (!Animation.RepeatBehavior.IsForever && scaledTicksClamped >= totalActiveTicks)
        {
            if (Animation.FillBehavior == FillBehavior.HoldEnd && totalActiveTicks > 0L)
            {
                IsTimeAdvancing = false;
                var holdProgress = ComputeCycleProgress(totalActiveTicks, cycleTicks, Animation.AutoReverse);
                var holdValue = ConvertForSink(Animation.GetCurrentValue(_originValue, _destinationValue, holdProgress));
                _latest = new LaneContribution(
                    Key,
                    _sink,
                    Sequence,
                    _originValue,
                    holdValue,
                    isTimeAdvancing: false,
                    _ownerStoryboardInstanceId,
                    _ownerControlName,
                    _targetPropertyPath);
                Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: HoldEnd at boundary, holding");
            }
            else
            {
                IsStopped = true;
                IsTimeAdvancing = false;
                _latest = null;
                Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: past duration, marking stopped");
            }

            return;
        }

        IsTimeAdvancing = true;
        var cycleProgress = ComputeCycleProgress(scaledTicksClamped, cycleTicks, Animation.AutoReverse);
        var currentValue = ConvertForSink(Animation.GetCurrentValue(_originValue, _destinationValue, Math.Clamp(cycleProgress, 0f, 1f)));
        _latest = new LaneContribution(
            Key,
            _sink,
            Sequence,
            _originValue,
            currentValue,
            isTimeAdvancing: true,
            _ownerStoryboardInstanceId,
            _ownerControlName,
            _targetPropertyPath);
        Log.Debug("[AnimationManager] AnimationLaneEntry.Advance: time-advancing, cycleProgress={CycleProgress}", cycleProgress);
    }

    public bool TryGetContribution(out LaneContribution contribution)
    {
        if (_latest.HasValue && !IsStopped)
        {
            contribution = _latest.Value;
            return true;
        }

        contribution = default;
        return false;
    }

    public TimeSpan GetTotalActiveDuration()
    {
        var effectiveDuration = ResolveEffectiveDuration(Animation);
        return ResolveTotalActiveDuration(Animation, effectiveDuration);
    }

    public TimeSpan GetTotalDurationWithOffsets()
    {
        return _parentBeginOffset + Animation.BeginTime + GetTotalActiveDuration();
    }

    private static TimeSpan ResolveEffectiveDuration(Timeline timeline)
    {
        var baseDuration = timeline.ResolveNaturalDuration();
        if (timeline.AutoReverse)
        {
            baseDuration += baseDuration;
        }

        return baseDuration;
    }

    private static TimeSpan ResolveTotalActiveDuration(Timeline timeline, TimeSpan effectiveDuration)
    {
        if (timeline.RepeatBehavior.IsForever)
        {
            return TimeSpan.MaxValue;
        }

        if (timeline.RepeatBehavior.HasDuration)
        {
            return timeline.RepeatBehavior.Duration!.Value;
        }

        var count = timeline.RepeatBehavior.HasCount ? timeline.RepeatBehavior.Count!.Value : 1d;
        return TimeSpan.FromTicks((long)(effectiveDuration.Ticks * Math.Max(0d, count)));
    }

    private object? ConvertForSink(object? value)
    {
        if (value == null)
        {
            return null;
        }

        var targetType = _sink.ValueType;
        if (targetType.IsInstanceOfType(value))
        {
            return value;
        }

        if (targetType == typeof(float) && value is double asDouble)
        {
            return (float)asDouble;
        }

        if (targetType == typeof(double) && value is float asFloat)
        {
            return (double)asFloat;
        }

        return Convert.ChangeType(value, targetType, System.Globalization.CultureInfo.InvariantCulture);
    }

    private LaneContribution? _latest;
    private bool _isForcedFillHold;

    private static float ComputeCycleProgress(long timelineTicks, long cycleTicks, bool autoReverse)
    {
        if (cycleTicks <= 0)
        {
            return 1f;
        }

        var local = timelineTicks % cycleTicks;
        if (timelineTicks > 0 && local == 0)
        {
            local = cycleTicks;
        }

        var progress = (float)local / cycleTicks;
        if (!autoReverse)
        {
            return Math.Clamp(progress, 0f, 1f);
        }

        var mapped = progress <= 0.5f
            ? progress * 2f
            : 1f - ((progress - 0.5f) * 2f);
        return Math.Clamp(mapped, 0f, 1f);
    }
}

internal readonly struct LaneContribution
{
    public LaneContribution(
        AnimationLaneKey key,
        AnimationValueSink sink,
        long sequence,
        object? originValue,
        object? value,
        bool isTimeAdvancing,
        int ownerStoryboardInstanceId,
        string? ownerControlName,
        string targetPropertyPath)
    {
        Key = key;
        Sink = sink;
        Sequence = sequence;
        OriginValue = originValue;
        Value = value;
        IsTimeAdvancing = isTimeAdvancing;
        OwnerStoryboardInstanceId = ownerStoryboardInstanceId;
        OwnerControlName = ownerControlName;
        TargetPropertyPath = targetPropertyPath;
    }

    public AnimationLaneKey Key { get; }

    public AnimationValueSink Sink { get; }

    public long Sequence { get; }

    public object? OriginValue { get; }

    public object? Value { get; }

    public bool IsTimeAdvancing { get; }

    public int OwnerStoryboardInstanceId { get; }

    public string? OwnerControlName { get; }

    public string TargetPropertyPath { get; }
}
