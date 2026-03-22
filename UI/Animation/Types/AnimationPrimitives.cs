using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public enum FillBehavior
{
    HoldEnd,
    Stop
}

public enum HandoffBehavior
{
    SnapshotAndReplace,
    Compose
}

public enum EasingMode
{
    EaseOut,
    EaseIn,
    EaseInOut
}

public enum ClockState
{
    Stopped,
    Active,
    Filling
}

public enum TimeSeekOrigin
{
    BeginTime,
    Duration
}

public enum KeyTimeType
{
    TimeSpan,
    Uniform,
    Paced
}

public readonly struct KeyTime : IEquatable<KeyTime>
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(KeyTime));

    public static readonly KeyTime Uniform = new(KeyTimeType.Uniform, null);
    public static readonly KeyTime Paced = new(KeyTimeType.Paced, null);

    public KeyTime(TimeSpan timeSpan)
        : this(KeyTimeType.TimeSpan, timeSpan)
    {
        Log.Debug("[KeyTime] Constructor with TimeSpan created: timeSpan={TimeSpan}", timeSpan);
    }

    private KeyTime(KeyTimeType type, TimeSpan? timeSpan)
    {
        Type = type;
        TimeSpan = timeSpan;
        Log.Debug("[KeyTime] Private constructor created: type={KeyTimeType}, timeSpan={TimeSpan}", type, timeSpan);
    }

    public KeyTimeType Type { get; }

    public TimeSpan? TimeSpan { get; }

    public bool IsTimeSpan => Type == KeyTimeType.TimeSpan && TimeSpan.HasValue;

    public static implicit operator KeyTime(TimeSpan timeSpan) => new(timeSpan);

    public bool Equals(KeyTime other)
    {
        var result = Type == other.Type && Nullable.Equals(TimeSpan, other.TimeSpan);
        Log.Debug("[KeyTime] Equals called: other={Other}, result={Result}", other, result);
        return result;
    }

    public override bool Equals(object? obj)
    {
        var result = obj is KeyTime other && Equals(other);
        Log.Debug("[KeyTime] Equals(object) called: obj={Obj}, result={Result}", obj, result);
        return result;
    }

    public override int GetHashCode()
    {
        var result = HashCode.Combine((int)Type, TimeSpan);
        Log.Debug("[KeyTime] GetHashCode called: result={HashCode}", result);
        return result;
    }
}

public readonly struct Duration : IEquatable<Duration>
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(Duration));

    public static readonly Duration Automatic = new(null, isAutomatic: true, isForever: false);
    public static readonly Duration Forever = new(null, isAutomatic: false, isForever: true);

    public Duration(TimeSpan timeSpan)
        : this(timeSpan, isAutomatic: false, isForever: false)
    {
        Log.Debug("[Duration] Constructor with TimeSpan created: timeSpan={TimeSpan}", timeSpan);
    }

    private Duration(TimeSpan? timeSpan, bool isAutomatic, bool isForever)
    {
        TimeSpan = timeSpan;
        IsAutomatic = isAutomatic;
        IsForever = isForever;
        Log.Debug("[Duration] Private constructor created: timeSpan={TimeSpan}, isAutomatic={IsAutomatic}, isForever={IsForever}",
            timeSpan, isAutomatic, isForever);
    }

    public TimeSpan? TimeSpan { get; }

    public bool HasTimeSpan => TimeSpan.HasValue;

    public bool IsAutomatic { get; }

    public bool IsForever { get; }

    public static implicit operator Duration(TimeSpan timeSpan) => new(timeSpan);

    public bool Equals(Duration other)
    {
        var result = Nullable.Equals(TimeSpan, other.TimeSpan) &&
                     IsAutomatic == other.IsAutomatic &&
                     IsForever == other.IsForever;
        Log.Debug("[Duration] Equals called: other={Other}, result={Result}", other, result);
        return result;
    }

    public override bool Equals(object? obj)
    {
        var result = obj is Duration other && Equals(other);
        Log.Debug("[Duration] Equals(object) called: obj={Obj}, result={Result}", obj, result);
        return result;
    }

    public override int GetHashCode()
    {
        var result = HashCode.Combine(TimeSpan, IsAutomatic, IsForever);
        Log.Debug("[Duration] GetHashCode called: result={HashCode}", result);
        return result;
    }
}

public readonly struct RepeatBehavior : IEquatable<RepeatBehavior>
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(RepeatBehavior));

    public static readonly RepeatBehavior Forever = new(null, null, true);

    public RepeatBehavior(double count)
        : this(count, null, false)
    {
        Log.Debug("[RepeatBehavior] Constructor with count created: count={Count}", count);
    }

    public RepeatBehavior(TimeSpan duration)
        : this(null, duration, false)
    {
        Log.Debug("[RepeatBehavior] Constructor with duration created: duration={Duration}", duration);
    }

    private RepeatBehavior(double? count, TimeSpan? duration, bool isForever)
    {
        Count = count;
        Duration = duration;
        IsForever = isForever;
        Log.Debug("[RepeatBehavior] Private constructor created: count={Count}, duration={Duration}, isForever={IsForever}",
            count, duration, isForever);
    }

    public double? Count { get; }

    public TimeSpan? Duration { get; }

    public bool HasCount => Count.HasValue;

    public bool HasDuration => Duration.HasValue;

    public bool IsForever { get; }

    public bool Equals(RepeatBehavior other)
    {
        var result = Nullable.Equals(Count, other.Count) &&
                     Nullable.Equals(Duration, other.Duration) &&
                     IsForever == other.IsForever;
        Log.Debug("[RepeatBehavior] Equals called: other={Other}, result={Result}", other, result);
        return result;
    }

    public override bool Equals(object? obj)
    {
        var result = obj is RepeatBehavior other && Equals(other);
        Log.Debug("[RepeatBehavior] Equals(object) called: obj={Obj}, result={Result}", obj, result);
        return result;
    }

    public override int GetHashCode()
    {
        var result = HashCode.Combine(Count, Duration, IsForever);
        Log.Debug("[RepeatBehavior] GetHashCode called: result={HashCode}", result);
        return result;
    }
}

internal readonly struct AnimationTarget
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(AnimationTarget));

    public AnimationTarget(DependencyObject target, DependencyProperty property)
    {
        Target = target;
        Property = property;
        Log.Debug("[AnimationTarget] Constructor created: target={Target}, property={Property}", target, property);
    }

    public DependencyObject Target { get; }

    public DependencyProperty Property { get; }
}

internal readonly struct StoryboardControlKey : IEquatable<StoryboardControlKey>
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(StoryboardControlKey));

    public StoryboardControlKey(FrameworkElement scope, string name)
    {
        Scope = scope;
        Name = name;
        Log.Debug("[StoryboardControlKey] Constructor created: scope={Scope}, name={Name}", scope, name);
    }

    public FrameworkElement Scope { get; }

    public string Name { get; }

    public bool Equals(StoryboardControlKey other)
    {
        var result = ReferenceEquals(Scope, other.Scope) &&
                     string.Equals(Name, other.Name, StringComparison.Ordinal);
        Log.Debug("[StoryboardControlKey] Equals called: other={Other}, result={Result}", other, result);
        return result;
    }

    public override bool Equals(object? obj)
    {
        var result = obj is StoryboardControlKey other && Equals(other);
        Log.Debug("[StoryboardControlKey] Equals(object) called: obj={Obj}, result={Result}", obj, result);
        return result;
    }

    public override int GetHashCode()
    {
        var result = HashCode.Combine(Scope, Name);
        Log.Debug("[StoryboardControlKey] GetHashCode called: result={HashCode}", result);
        return result;
    }
}
