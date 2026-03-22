using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class VisualState
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<VisualState>();

    public VisualState()
        : this(string.Empty)
    {
        Log.Debug("[VisualState] VisualState() instantiated with empty name");
    }

    public VisualState(string name)
    {
        Log.Debug("[VisualState] VisualState(name={Name}) called", name);
        Name = name;
    }

    public string Name { get; set; }

    public IList<Setter> Setters { get; } = new List<Setter>();

    public Storyboard? Storyboard { get; set; }
}

public sealed class VisualStateGroupCollection : List<VisualStateGroup>
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<VisualStateGroupCollection>();

    public VisualStateGroupCollection()
    {
        Log.Debug("[VisualStateGroupCollection] VisualStateGroupCollection() instantiated");
    }
}

public sealed class VisualStateGroup
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<VisualStateGroup>();

    private readonly Dictionary<(DependencyObject Target, DependencyProperty Property), object?> _activeValues = new();

    public VisualStateGroup()
        : this(string.Empty)
    {
        Log.Debug("[VisualStateGroup] VisualStateGroup() instantiated with empty name");
    }

    public VisualStateGroup(string name)
    {
        Log.Debug("[VisualStateGroup] VisualStateGroup(name={Name}) called", name);
        Name = name;
    }

    public string Name { get; set; }

    public IList<VisualState> States { get; } = new List<VisualState>();

    public string? CurrentStateName { get; private set; }

    private Storyboard? _activeStoryboard;

    public bool ContainsState(string stateName)
    {
        Log.Debug("[VisualStateGroup] ContainsState(stateName={StateName}) called", stateName);
        for (var i = 0; i < States.Count; i++)
        {
            Log.Debug("[VisualStateGroup] ContainsState checking States[{Index}] Name={StateName}", i, States[i].Name);
            if (string.Equals(States[i].Name, stateName, System.StringComparison.Ordinal))
            {
                Log.Debug("[VisualStateGroup] ContainsState found match at index {Index}, returning true", i);
                return true;
            }
        }

        Log.Debug("[VisualStateGroup] ContainsState no match found, returning false");
        return false;
    }

    public bool GoToState(TriggerActionContext context, string stateName)
    {
        Log.Debug("[VisualStateGroup] GoToState(context={Context}, stateName={StateName}) called", context, stateName);
        for (var i = 0; i < States.Count; i++)
        {
            var state = States[i];
            Log.Debug("[VisualStateGroup] GoToState checking States[{Index}] Name={StateName}", i, state.Name);
            if (!string.Equals(state.Name, stateName, System.StringComparison.Ordinal))
            {
                Log.Debug("[VisualStateGroup] GoToState name mismatch, continuing loop");
                continue;
            }

            Log.Information("[VisualStateGroup] GoToState matched state at index {Index}, applying setters", i);
            ApplySetters(context, state);

            if (context.Scope != null)
            {
                Log.Debug("[VisualStateGroup] GoToState Scope is not null, managing storyboard");
                _activeStoryboard?.Remove(context.Scope);
                _activeStoryboard = state.Storyboard;
                _activeStoryboard?.Begin(context.Scope, isControllable: true, HandoffBehavior.SnapshotAndReplace);
                Log.Information("[VisualStateGroup] GoToState storyboard {StoryboardId} began", state.Storyboard?.GetHashCode());
            }
            else
            {
                Log.Debug("[VisualStateGroup] GoToState Scope is null, skipping storyboard");
            }

            CurrentStateName = stateName;
            Log.Information("[VisualStateGroup] GoToState completed successfully, CurrentStateName={CurrentStateName}", stateName);
            return true;
        }

        Log.Debug("[VisualStateGroup] GoToState no matching state found, returning false");
        return false;
    }

    internal void ClearState(FrameworkElement? scope)
    {
        Log.Debug("[VisualStateGroup] ClearState(scope={Scope}) called", scope);
        foreach (var pair in _activeValues)
        {
            Log.Debug("[VisualStateGroup] ClearState clearing template trigger value for Target={Target} Property={Property}", pair.Key.Target, pair.Key.Property);
            pair.Key.Target.ClearTemplateTriggerValue(pair.Key.Property);
        }

        Log.Debug("[VisualStateGroup] ClearState clearing _activeValues dictionary, count={Count}", _activeValues.Count);
        _activeValues.Clear();

        if (scope != null)
        {
            Log.Debug("[VisualStateGroup] ClearState scope is not null, removing active storyboard");
            _activeStoryboard?.Remove(scope);
        }
        else
        {
            Log.Debug("[VisualStateGroup] ClearState scope is null, skipping storyboard removal");
        }

        _activeStoryboard = null;
        CurrentStateName = null;
        Log.Information("[VisualStateGroup] ClearState completed, CurrentStateName reset to null");
    }

    private void ApplySetters(TriggerActionContext context, VisualState state)
    {
        Log.Debug("[VisualStateGroup] ApplySetters(context={Context}, state={StateName}) called", context, state.Name);
        var desiredValues = new Dictionary<(DependencyObject Target, DependencyProperty Property), object?>();
        for (var i = 0; i < state.Setters.Count; i++)
        {
            var setter = state.Setters[i];
            Log.Debug("[VisualStateGroup] ApplySetters processing setter[{Index}] TargetName={TargetName} Property={Property}", i, setter.TargetName, setter.Property);
            var target = ResolveTarget(context, setter.TargetName);
            if (target == null)
            {
                Log.Warning("[VisualStateGroup] ApplySetters setter[{Index}] target could not be resolved (TargetName={TargetName}), skipping", i, setter.TargetName);
                continue;
            }

            var value = StyleValueCloneUtility.CloneForAssignment(setter.Value);
            if (value is Freezable freezable && !freezable.IsFrozen)
            {
                Log.Debug("[VisualStateGroup] ApplySetters setter[{Index}] freezing freezable value", i);
                freezable.Freeze();
            }

            desiredValues[(target, setter.Property)] = value;
            Log.Debug("[VisualStateGroup] ApplySetters setter[{Index}] added to desiredValues", i);
        }

        Log.Debug("[VisualStateGroup] ApplySetters clearing inactive template triggers, activeValues count={ActiveCount}", _activeValues.Count);
        foreach (var pair in _activeValues)
        {
            if (!desiredValues.ContainsKey(pair.Key))
            {
                Log.Debug("[VisualStateGroup] ApplySetters clearing inactive trigger for Target={Target} Property={Property}", pair.Key.Target, pair.Key.Property);
                pair.Key.Target.ClearTemplateTriggerValue(pair.Key.Property);
            }
        }

        Log.Debug("[VisualStateGroup] ApplySetters applying new template trigger values, desiredValues count={DesiredCount}", desiredValues.Count);
        foreach (var pair in desiredValues)
        {
            if (_activeValues.TryGetValue(pair.Key, out var activeValue) && Equals(activeValue, pair.Value))
            {
                Log.Debug("[VisualStateGroup] ApplySetters value unchanged for Target={Target} Property={Property}, skipping", pair.Key.Target, pair.Key.Property);
                continue;
            }

            Log.Debug("[VisualStateGroup] ApplySetters setting template trigger for Target={Target} Property={Property}", pair.Key.Target, pair.Key.Property);
            pair.Key.Target.SetTemplateTriggerValue(pair.Key.Property, pair.Value);
        }

        Log.Debug("[VisualStateGroup] ApplySetters updating _activeValues dictionary");
        _activeValues.Clear();
        foreach (var pair in desiredValues)
        {
            _activeValues[pair.Key] = pair.Value;
        }
        Log.Information("[VisualStateGroup] ApplySetters completed for state {StateName}", state.Name);
    }

    private static DependencyObject? ResolveTarget(TriggerActionContext context, string? targetName)
    {
        Log.Debug("[VisualStateGroup] ResolveTarget(context={Context}, targetName={TargetName}) called", context, targetName);
        if (string.IsNullOrWhiteSpace(targetName))
        {
            Log.Debug("[VisualStateGroup] ResolveTarget targetName is null/empty, returning context.Target");
            return context.Target;
        }

        var resolved = context.ResolveByName?.Invoke(targetName) as DependencyObject;
        Log.Debug("[VisualStateGroup] ResolveTarget resolved {TargetName} to {Resolved}", targetName, resolved);
        return resolved;
    }
}