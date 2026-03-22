using System;
using System.Collections.Generic;
using System.Diagnostics;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class TemplateTriggerEngine
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TemplateTriggerEngine>();

    private readonly Control _owner;
    private readonly Func<string, object?> _resolveTargetByName;
    private readonly Action _invalidateOwner;
    private readonly List<TriggerBase> _attachedTriggers = new();
    private readonly HashSet<DependencyProperty> _conditionProperties = new();
    private readonly Dictionary<(DependencyObject Target, DependencyProperty Property), object?> _activeTriggerValues = new();
    private readonly Dictionary<TriggerBase, bool> _activeTriggerMatches = new();
    private readonly Dictionary<(DependencyObject Target, DependencyProperty Property), object?> _desiredScratch = new();
    private readonly Dictionary<TriggerBase, bool> _matchesScratch = new();
    private readonly Dictionary<string, DependencyObject?> _targetCache = new(StringComparer.Ordinal);
    private readonly Dictionary<(Setter Setter, DependencyObject Target), object?> _preparedSetterValues = new();
    private EventHandler<DependencyPropertyChangedEventArgs>? _ownerChangeHandler;
    private EventHandler? _resourceScopeHandler;
    private bool _isSubscribed;
    private bool _isApplying;
    private bool _reapplyPending;

    public TemplateTriggerEngine(Control owner, Func<string, object?> resolveTargetByName, Action invalidateOwner)
    {
        Log.Debug("[TemplateTriggerEngine] Constructor entered with owner={OwnerType}", owner.GetType().Name);
        _owner = owner;
        _resolveTargetByName = resolveTargetByName;
        _invalidateOwner = invalidateOwner;
        Log.Debug("[TemplateTriggerEngine] Constructor exited");
    }

    public void Apply(IReadOnlyList<TriggerBase> triggers)
    {
        Log.Debug("[TemplateTriggerEngine] Apply entered with triggerCount={TriggerCount}", triggers.Count);
        Clear();

        foreach (var trigger in triggers)
        {
            Log.Debug("[TemplateTriggerEngine] Collecting condition properties for trigger={TriggerType}", trigger.GetType().Name);
            trigger.CollectConditionProperties(_conditionProperties);
            Log.Debug("[TemplateTriggerEngine] Attaching trigger={TriggerType}", trigger.GetType().Name);
            trigger.Attach(_owner, Reapply);
            _attachedTriggers.Add(trigger);
            Log.Debug("[TemplateTriggerEngine] Trigger attached, total attachedTriggers={AttachedCount}", _attachedTriggers.Count);
        }

        if (!_isSubscribed)
        {
            Log.Debug("[TemplateTriggerEngine] Subscribing to owner DependencyPropertyChanged handler");
            _ownerChangeHandler = (_, args) =>
            {
                Log.Debug("[TemplateTriggerEngine] Owner DependencyPropertyChanged fired for property={Property}", args.Property.Name);
                if (_conditionProperties.Contains(args.Property))
                {
                    Log.Debug("[TemplateTriggerEngine] Property {Property} is a condition property, triggering Reapply", args.Property.Name);
                    Reapply();
                }
            };
            _owner.DependencyPropertyChanged += _ownerChangeHandler;
            _isSubscribed = true;
            Log.Information("[TemplateTriggerEngine] Subscribed to owner property changes");
        }
        else
        {
            Log.Debug("[TemplateTriggerEngine] Already subscribed to owner property changes, skipping");
        }

        if (_resourceScopeHandler == null)
        {
            Log.Debug("[TemplateTriggerEngine] Setting up ResourceScopeInvalidated handler");
            _resourceScopeHandler = (_, _) =>
            {
                Log.Debug("[TemplateTriggerEngine] ResourceScopeInvalidated fired, clearing prepared setter values");
                _preparedSetterValues.Clear();
                PrewarmSetterValues();
                Reapply();
            };
            _owner.ResourceScopeInvalidated += _resourceScopeHandler;
            Log.Information("[TemplateTriggerEngine] Subscribed to resource scope invalidation");
        }
        else
        {
            Log.Debug("[TemplateTriggerEngine] Resource scope handler already set, skipping");
        }

        PrewarmStoryboardMetadata();
        PrewarmSetterValues();
        Reapply();
        Log.Information("[TemplateTriggerEngine] Apply completed with {AttachedCount} attached triggers", _attachedTriggers.Count);
    }

    public void Clear()
    {
        Log.Debug("[TemplateTriggerEngine] Clear entered");
        if (_isSubscribed && _ownerChangeHandler != null)
        {
            Log.Debug("[TemplateTriggerEngine] Unsubscribing from owner DependencyPropertyChanged");
            _owner.DependencyPropertyChanged -= _ownerChangeHandler;
            _isSubscribed = false;
            Log.Information("[TemplateTriggerEngine] Unsubscribed from owner property changes");
        }
        else
        {
            Log.Debug("[TemplateTriggerEngine] Not subscribed or handler is null, skipping unsubscribe isSubscribed={IsSubscribed}", _isSubscribed);
        }

        if (_resourceScopeHandler != null)
        {
            Log.Debug("[TemplateTriggerEngine] Unsubscribing from ResourceScopeInvalidated");
            _owner.ResourceScopeInvalidated -= _resourceScopeHandler;
            _resourceScopeHandler = null;
            Log.Information("[TemplateTriggerEngine] Unsubscribed from resource scope invalidation");
        }
        else
        {
            Log.Debug("[TemplateTriggerEngine] Resource scope handler is null, skipping unsubscribe");
        }

        foreach (var trigger in _attachedTriggers)
        {
            Log.Debug("[TemplateTriggerEngine] Detaching trigger={TriggerType}", trigger.GetType().Name);
            trigger.Detach(_owner);
        }

        Log.Debug("[TemplateTriggerEngine] Clearing collections: attachedTriggers={Count}, conditionProperties={Count2}, activeTriggerMatches={Count3}, desiredScratch={Count4}, matchesScratch={Count5}, targetCache={Count6}, preparedSetterValues={Count7}",
            _attachedTriggers.Count, _conditionProperties.Count, _activeTriggerMatches.Count, _desiredScratch.Count, _matchesScratch.Count, _targetCache.Count, _preparedSetterValues.Count);
        _attachedTriggers.Clear();
        _conditionProperties.Clear();
        _activeTriggerMatches.Clear();
        _desiredScratch.Clear();
        _matchesScratch.Clear();
        _targetCache.Clear();
        _preparedSetterValues.Clear();

        Log.Debug("[TemplateTriggerEngine] Clearing active trigger values from {TargetCount} targets", _activeTriggerValues.Count);
        foreach (var pair in _activeTriggerValues.Keys)
        {
            pair.Target.ClearTemplateTriggerValue(pair.Property);
        }

        _activeTriggerValues.Clear();
        Log.Information("[TemplateTriggerEngine] Clear completed, all triggers detached and state cleared");
    }

    private void Reapply()
    {
        Log.Debug("[TemplateTriggerEngine] Reapply entered, isApplying={IsApplying}, reapplyPending={ReapplyPending}", _isApplying, _reapplyPending);
        if (_isApplying)
        {
            _reapplyPending = true;
            Log.Debug("[TemplateTriggerEngine] Reapply already in progress, setting reapplyPending=true and returning");
            return;
        }

        _isApplying = true;
        try
        {
            var iterationCount = 0;
            do
            {
                iterationCount++;
                Log.Debug("[TemplateTriggerEngine] Reapply iteration {Iteration}, reapplyPending was={WasPending}", iterationCount, _reapplyPending);
                _reapplyPending = false;
                _desiredScratch.Clear();
                _matchesScratch.Clear();

                foreach (var trigger in _attachedTriggers)
                {
                    var isMatch = trigger.IsMatch(_owner);
                    _matchesScratch[trigger] = isMatch;
                    Log.Debug("[TemplateTriggerEngine] Trigger {TriggerType} match={IsMatch}", trigger.GetType().Name, isMatch);
                    if (!isMatch)
                    {
                        continue;
                    }

                    foreach (var setter in trigger.Setters)
                    {
                        var target = ResolveTarget(setter.TargetName);
                        if (target == null)
                        {
                            Log.Debug("[TemplateTriggerEngine] Target for setter with TargetName={TargetName} resolved to null, skipping", setter.TargetName ?? "(null)");
                            continue;
                        }

                        Log.Debug("[TemplateTriggerEngine] Resolved setter target to {TargetType}, checking prepared values", target.GetType().Name);
                        if (_preparedSetterValues.TryGetValue((setter, target), out var preparedValue))
                        {
                            _desiredScratch[(target, setter.Property)] = preparedValue;
                            Log.Debug("[TemplateTriggerEngine] Using prepared value for setter, property={Property}", setter.Property.Name);
                            continue;
                        }

                        Log.Debug("[TemplateTriggerEngine] No prepared value, resolving resource reference for property={Property}", setter.Property.Name);
                        if (!ResourceReferenceResolver.TryResolve(target, setter.Property, setter.Value, out var resolvedValue))
                        {
                            Log.Debug("[TemplateTriggerEngine] Resource reference resolution failed for property={Property}", setter.Property.Name);
                            continue;
                        }

                        _desiredScratch[(target, setter.Property)] = PrepareSetterAssignmentValue(resolvedValue);
                        Log.Debug("[TemplateTriggerEngine] Resource resolved and prepared for property={Property}", setter.Property.Name);
                    }
                }

                Log.Debug("[TemplateTriggerEngine] Processing {Count} active trigger values to clear", _activeTriggerValues.Count);
                foreach (var active in _activeTriggerValues)
                {
                    if (!_desiredScratch.ContainsKey(active.Key))
                    {
                        Log.Debug("[TemplateTriggerEngine] Clearing template trigger value for property={Property} on target={TargetType}", active.Key.Property.Name, active.Key.Target.GetType().Name);
                        active.Key.Target.ClearTemplateTriggerValue(active.Key.Property);
                    }
                }

                Log.Debug("[TemplateTriggerEngine] Applying {Count} desired scratch values", _desiredScratch.Count);
                foreach (var pair in _desiredScratch)
                {
                    if (_activeTriggerValues.TryGetValue(pair.Key, out var current) && Equals(current, pair.Value))
                    {
                        Log.Debug("[TemplateTriggerEngine] Property {Property} on {TargetType} unchanged, skipping", pair.Key.Property.Name, pair.Key.Target.GetType().Name);
                        continue;
                    }

                    Log.Debug("[TemplateTriggerEngine] Setting template trigger value for property={Property} on target={TargetType}", pair.Key.Property.Name, pair.Key.Target.GetType().Name);
                    pair.Key.Target.SetTemplateTriggerValue(pair.Key.Property, pair.Value);
                }

                _activeTriggerValues.Clear();
                foreach (var pair in _desiredScratch)
                {
                    _activeTriggerValues[pair.Key] = pair.Value;
                }

                Log.Debug("[TemplateTriggerEngine] Applying trigger actions for {MatchCount} matches", _matchesScratch.Count);
                ApplyActions(_matchesScratch);
            }
            while (_reapplyPending);
            Log.Information("[TemplateTriggerEngine] Reapply completed after {IterationCount} iterations with {ActiveCount} active trigger values", iterationCount, _activeTriggerValues.Count);
        }
        finally
        {
            _isApplying = false;
            Log.Debug("[TemplateTriggerEngine] Reapply finally block: isApplying=false, invalidating owner");
            _invalidateOwner();
        }
    }

    private void ApplyActions(IReadOnlyDictionary<TriggerBase, bool> currentMatches)
    {
        Log.Debug("[TemplateTriggerEngine] ApplyActions entered with {MatchCount} matches", currentMatches.Count);
        foreach (var pair in currentMatches)
        {
            var trigger = pair.Key;
            var isMatch = pair.Value;
            var wasMatch = _activeTriggerMatches.TryGetValue(trigger, out var oldMatch) && oldMatch;
            Log.Debug("[TemplateTriggerEngine] Trigger {TriggerType}: wasMatch={WasMatch}, isMatch={IsMatch}", trigger.GetType().Name, wasMatch, isMatch);
            if (!wasMatch && isMatch)
            {
                Log.Information("[TemplateTriggerEngine] Trigger {TriggerType} entered: invoking {ActionCount} enter actions", trigger.GetType().Name, trigger.EnterActions.Count);
                InvokeActions(trigger.EnterActions);
            }
            else if (wasMatch && !isMatch)
            {
                Log.Information("[TemplateTriggerEngine] Trigger {TriggerType} exited: invoking {ActionCount} exit actions", trigger.GetType().Name, trigger.ExitActions.Count);
                InvokeActions(trigger.ExitActions);
            }
            else
            {
                Log.Debug("[TemplateTriggerEngine] Trigger {TriggerType} state unchanged, no actions", trigger.GetType().Name);
            }
        }

        Log.Debug("[TemplateTriggerEngine] Updating active trigger matches: clearing {OldCount} entries and adding {NewCount} new", _activeTriggerMatches.Count, currentMatches.Count);
        _activeTriggerMatches.Clear();
        foreach (var pair in currentMatches)
        {
            _activeTriggerMatches[pair.Key] = pair.Value;
        }
        Log.Debug("[TemplateTriggerEngine] ApplyActions completed");
    }

    private void InvokeActions(IEnumerable<TriggerAction> actions)
    {
        Log.Debug("[TemplateTriggerEngine] InvokeActions entered with {ActionCount} actions", actions is ICollection<TriggerAction> coll ? coll.Count : -1);
        var context = new TriggerActionContext(
            _owner,
            _owner,
            name => ResolveTarget(name));

        foreach (var action in actions)
        {
            Log.Debug("[TemplateTriggerEngine] Invoking action={ActionType}", action.GetType().Name);
            action.Invoke(context);
        }
        Log.Debug("[TemplateTriggerEngine] InvokeActions completed");
    }

    private void PrewarmStoryboardMetadata()
    {
        Log.Debug("[TemplateTriggerEngine] PrewarmStoryboardMetadata entered");
        if (_owner is not FrameworkElement scope)
        {
            Log.Debug("[TemplateTriggerEngine] Owner is not FrameworkElement ({OwnerType}), skipping prewarm", _owner.GetType().Name);
            return;
        }

        var context = new TriggerActionContext(
            _owner,
            scope,
            name => ResolveTarget(name));

        foreach (var trigger in _attachedTriggers)
        {
            Log.Debug("[TemplateTriggerEngine] Prewarming actions for trigger={TriggerType}: {EnterCount} enter, {ExitCount} exit", trigger.GetType().Name, trigger.EnterActions.Count, trigger.ExitActions.Count);
            PrewarmActions(trigger.EnterActions, context);
            PrewarmActions(trigger.ExitActions, context);
        }
        Log.Information("[TemplateTriggerEngine] PrewarmStoryboardMetadata completed for {TriggerCount} triggers", _attachedTriggers.Count);
    }

    private static void PrewarmActions(IEnumerable<TriggerAction> actions, TriggerActionContext context)
    {
        Log.Debug("[TemplateTriggerEngine] PrewarmActions entered");
        foreach (var action in actions)
        {
            if (action is BeginStoryboard beginStoryboard)
            {
                Log.Debug("[TemplateTriggerEngine] Prewarming BeginStoryboard: preparing metadata and warming resolution path");
                beginStoryboard.PrepareMetadata(context);
                beginStoryboard.WarmResolutionPath(context);
            }
            else
            {
                Log.Debug("[TemplateTriggerEngine] Skipping non-BeginStoryboard action={ActionType}", action.GetType().Name);
            }
        }
        Log.Debug("[TemplateTriggerEngine] PrewarmActions completed");
    }

    private void PrewarmSetterValues()
    {
        Log.Debug("[TemplateTriggerEngine] PrewarmSetterValues entered with {TriggerCount} triggers", _attachedTriggers.Count);
        foreach (var trigger in _attachedTriggers)
        {
            foreach (var setter in trigger.Setters)
            {
                var target = ResolveTarget(setter.TargetName);
                if (target == null)
                {
                    Log.Debug("[TemplateTriggerEngine] Target for setter TargetName={TargetName} resolved to null, skipping", setter.TargetName ?? "(null)");
                    continue;
                }

                Log.Debug("[TemplateTriggerEngine] Resolving setter for property={Property} on target={TargetType}", setter.Property.Name, target.GetType().Name);
                if (!ResourceReferenceResolver.TryResolve(target, setter.Property, setter.Value, out var resolvedValue))
                {
                    Log.Debug("[TemplateTriggerEngine] Resource resolution failed for property={Property}", setter.Property.Name);
                    continue;
                }

                _preparedSetterValues[(setter, target)] = PrepareSetterAssignmentValue(resolvedValue);
                Log.Debug("[TemplateTriggerEngine] Setter value prepared and cached for property={Property}", setter.Property.Name);
            }
        }
        Log.Information("[TemplateTriggerEngine] PrewarmSetterValues completed, {PreparedCount} setter values cached", _preparedSetterValues.Count);
    }

    private static object? PrepareSetterAssignmentValue(object? value)
    {
        Log.Debug("[TemplateTriggerEngine] PrepareSetterAssignmentValue entered with value={ValueType}", value?.GetType().Name ?? "null");
        var prepared = StyleValueCloneUtility.CloneForAssignment(value);
        if (prepared is Freezable freezable && !freezable.IsFrozen)
        {
            Log.Debug("[TemplateTriggerEngine] Freezing Freezable of type={FreezableType}", freezable.GetType().Name);
            freezable.Freeze();
        }

        Log.Debug("[TemplateTriggerEngine] PrepareSetterAssignmentValue returning prepared={PreparedType}", prepared?.GetType().Name ?? "null");
        return prepared;
    }

    private DependencyObject? ResolveTarget(string targetName)
    {
        Log.Debug("[TemplateTriggerEngine] ResolveTarget entered with targetName={TargetName}", targetName ?? "(null)");
        if (string.IsNullOrWhiteSpace(targetName))
        {
            Log.Debug("[TemplateTriggerEngine] TargetName is null/empty/whitespace, returning owner");
            return _owner;
        }

        if (_targetCache.TryGetValue(targetName, out var cached))
        {
            Log.Debug("[TemplateTriggerEngine] Cache hit for targetName={TargetName}, cached={CachedType}", targetName, cached?.GetType().Name ?? "null");
            return cached;
        }

        Log.Debug("[TemplateTriggerEngine] Cache miss for targetName={TargetName}, resolving via callback", targetName);
        var resolved = _resolveTargetByName(targetName) as DependencyObject;
        _targetCache[targetName] = resolved;
        Log.Debug("[TemplateTriggerEngine] Resolved and cached targetName={TargetName} as {ResolvedType}", targetName, resolved?.GetType().Name ?? "null");
        return resolved;
    }

}
