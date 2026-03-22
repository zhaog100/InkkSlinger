using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class TriggerActionContext
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TriggerActionContext>();

    public TriggerActionContext(DependencyObject target, FrameworkElement? scope, Func<string, object?>? resolveByName = null)
    {
        Log.Debug("[TriggerActionContext] Constructor invoked with target={Target}, scope={Scope}, hasResolveByName={HasResolveByName}",
            target, scope, resolveByName != null);
        Target = target;
        Scope = scope;
        ResolveByName = resolveByName;
        Log.Debug("[TriggerActionContext] Constructor completed");
    }

    public DependencyObject Target { get; }

    public FrameworkElement? Scope { get; }

    public Func<string, object?>? ResolveByName { get; }
}

public sealed class BeginStoryboard : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<BeginStoryboard>();

    public Storyboard? Storyboard { get; set; }

    internal object? StoryboardResourceReference { get; set; }

    public string Name { get; set; } = string.Empty;

    public HandoffBehavior HandoffBehavior { get; set; } = HandoffBehavior.SnapshotAndReplace;

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[BeginStoryboard] Invoke called with target={Target}", target);

        if (target is not FrameworkElement scope)
        {
            Log.Debug("[BeginStoryboard] Invoke early return: target is not FrameworkElement, target={Target}", target);
            return;
        }

        var storyboard = ResolveStoryboard(scope);
        if (storyboard == null)
        {
            Log.Debug("[BeginStoryboard] Invoke early return: storyboard is null after resolution");
            return;
        }

        Log.Information("[BeginStoryboard] Beginning storyboard with name={Name}, handoffBehavior={HandoffBehavior}",
            string.IsNullOrWhiteSpace(Name) ? null : Name, HandoffBehavior);

        AnimationManager.Current.BeginStoryboard(
            storyboard,
            scope,
            string.IsNullOrWhiteSpace(Name) ? null : Name,
            null,
            isControllable: true,
            HandoffBehavior);

        Log.Debug("[BeginStoryboard] Invoke completed");
    }

    internal override void Invoke(TriggerActionContext context)
    {
        Log.Debug("[BeginStoryboard] Invoke(TriggerActionContext) called with context target={Target}, scope={Scope}",
            context.Target, context.Scope);

        var scope = context.Scope ?? context.Target as FrameworkElement;
        if (scope == null)
        {
            Log.Debug("[BeginStoryboard] Invoke(TriggerActionContext) early return: scope is null");
            return;
        }

        var storyboard = ResolveStoryboard(scope);
        if (storyboard == null)
        {
            Log.Debug("[BeginStoryboard] Invoke(TriggerActionContext) early return: storyboard is null after resolution");
            return;
        }

        Log.Information("[BeginStoryboard] Invoke(TriggerActionContext) beginning storyboard with name={Name}, handoffBehavior={HandoffBehavior}",
            string.IsNullOrWhiteSpace(Name) ? null : Name, HandoffBehavior);

        AnimationManager.Current.BeginStoryboard(
            storyboard,
            scope,
            string.IsNullOrWhiteSpace(Name) ? null : Name,
            context.ResolveByName,
            isControllable: true,
            HandoffBehavior);

        Log.Debug("[BeginStoryboard] Invoke(TriggerActionContext) completed");
    }

    internal void PrepareMetadata(TriggerActionContext context)
    {
        Log.Debug("[BeginStoryboard] PrepareMetadata called with context target={Target}, scope={Scope}",
            context.Target, context.Scope);

        var scope = context.Scope ?? context.Target as FrameworkElement;
        if (scope == null)
        {
            Log.Debug("[BeginStoryboard] PrepareMetadata early return: scope is null");
            return;
        }

        var storyboard = ResolveStoryboard(scope);
        if (storyboard == null)
        {
            Log.Debug("[BeginStoryboard] PrepareMetadata early return: storyboard is null after resolution");
            return;
        }

        Log.Information("[BeginStoryboard] PrepareMetadata preparing storyboard metadata");

        AnimationManager.Current.PrepareStoryboardMetadata(storyboard);

        Log.Debug("[BeginStoryboard] PrepareMetadata completed");
    }

    internal void WarmResolutionPath(TriggerActionContext context)
    {
        Log.Debug("[BeginStoryboard] WarmResolutionPath called with context target={Target}, scope={Scope}",
            context.Target, context.Scope);

        var scope = context.Scope ?? context.Target as FrameworkElement;
        if (scope == null)
        {
            Log.Debug("[BeginStoryboard] WarmResolutionPath early return: scope is null");
            return;
        }

        var storyboard = ResolveStoryboard(scope);
        if (storyboard == null)
        {
            Log.Debug("[BeginStoryboard] WarmResolutionPath early return: storyboard is null after resolution");
            return;
        }

        var resolvedTargetCache = new System.Collections.Generic.Dictionary<string, object?>(StringComparer.Ordinal);
        var preparedMetadata = AnimationManager.Current.GetOrCreatePreparedStoryboardMetadata(storyboard);

        Log.Debug("[BeginStoryboard] WarmResolutionPath iterating over {LaneCount} lanes", preparedMetadata.Lanes.Count);

        foreach (var descriptor in preparedMetadata.Lanes)
        {
            Log.Debug("[BeginStoryboard] WarmResolutionPath processing lane for targetName={TargetName}, propertyPath={PropertyPath}",
                descriptor.Animation.TargetName, descriptor.Animation.TargetProperty);

            object? target;
            if (string.IsNullOrWhiteSpace(descriptor.Animation.TargetName))
            {
                Log.Debug("[BeginStoryboard] WarmResolutionPath using scope as target (empty target name)");
                target = scope;
            }
            else if (resolvedTargetCache.TryGetValue(descriptor.Animation.TargetName, out var cached))
            {
                Log.Debug("[BeginStoryboard] WarmResolutionPath cache hit for targetName={TargetName}", descriptor.Animation.TargetName);
                target = cached;
            }
            else
            {
                Log.Debug("[BeginStoryboard] WarmResolutionPath resolving targetName={TargetName} via context.ResolveByName or NameScopeService",
                    descriptor.Animation.TargetName);

                target = context.ResolveByName?.Invoke(descriptor.Animation.TargetName) ??
                    NameScopeService.FindName(scope, descriptor.Animation.TargetName) ??
                    scope.FindName(descriptor.Animation.TargetName);

                resolvedTargetCache[descriptor.Animation.TargetName] = target;

                Log.Debug("[BeginStoryboard] WarmResolutionPath resolved targetName={TargetName} to target={Target}, cached={IsCached}",
                    descriptor.Animation.TargetName, target, true);
            }

            if (target == null)
            {
                Log.Debug("[BeginStoryboard] WarmResolutionPath skipping null target for targetName={TargetName}",
                    descriptor.Animation.TargetName);
                continue;
            }

            var sink = AnimationPropertyPathResolver.Resolve(target, descriptor.Animation.TargetProperty);
            _ = sink?.GetValue();

            Log.Debug("[BeginStoryboard] WarmResolutionPath resolved property path for target={Target}, property={Property}, sinkValid={SinkValid}",
                target, descriptor.Animation.TargetProperty, sink != null);
        }

        Log.Debug("[BeginStoryboard] WarmResolutionPath completed with {CacheSize} cached targets", resolvedTargetCache.Count);
    }


    private Storyboard? ResolveStoryboard(FrameworkElement scope)
    {
        Log.Debug("[BeginStoryboard] ResolveStoryboard called with scope={Scope}", scope);

        if (Storyboard != null)
        {
            Log.Debug("[BeginStoryboard] ResolveStoryboard returning direct Storyboard assignment");
            return Storyboard;
        }

        if (StoryboardResourceReference is not DynamicResourceReferenceExpression dynamicReference)
        {
            Log.Debug("[BeginStoryboard] ResolveStoryboard early return: StoryboardResourceReference is not DynamicResourceReferenceExpression, type={ResourceReferenceType}",
                StoryboardResourceReference?.GetType().Name ?? "null");
            return null;
        }

        if (!scope.TryFindResource(dynamicReference.Key, out var resource))
        {
            Log.Debug("[BeginStoryboard] ResolveStoryboard early return: resource not found for key={ResourceKey}",
                dynamicReference.Key);
            return null;
        }

        var result = resource as Storyboard;
        Log.Debug("[BeginStoryboard] ResolveStoryboard returning storyboard={StoryboardFound}, isStoryboard={IsStoryboard}",
            result != null, result != null);

        return result;
    }
}

public sealed class PauseStoryboard : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<PauseStoryboard>();

    public string BeginStoryboardName { get; set; } = string.Empty;

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[PauseStoryboard] Invoke called with target={Target}, beginStoryboardName={BeginStoryboardName}",
            target, BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(target);
        if (scope == null)
        {
            Log.Debug("[PauseStoryboard] Invoke early return: scope is null");
            return;
        }

        Log.Information("[PauseStoryboard] Invoking pause for storyboard={BeginStoryboardName}", BeginStoryboardName);

        InvokeByName(scope, s => s.Pause(AnimationManager.Current.CurrentTime));

        Log.Debug("[PauseStoryboard] Invoke completed");
    }

    internal override void Invoke(TriggerActionContext context)
    {
        Log.Debug("[PauseStoryboard] Invoke(TriggerActionContext) called with beginStoryboardName={BeginStoryboardName}",
            BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(context);
        if (scope == null)
        {
            Log.Debug("[PauseStoryboard] Invoke(TriggerActionContext) early return: scope is null");
            return;
        }

        Log.Information("[PauseStoryboard] Invoke(TriggerActionContext) invoking pause for storyboard={BeginStoryboardName}",
            BeginStoryboardName);

        InvokeByName(scope, s => s.Pause(AnimationManager.Current.CurrentTime));

        Log.Debug("[PauseStoryboard] Invoke(TriggerActionContext) completed");
    }

    private void InvokeByName(FrameworkElement scope, Action<StoryboardInstance> apply)
    {
        Log.Debug("[PauseStoryboard] InvokeByName called with scope={Scope}, beginStoryboardName={BeginStoryboardName}",
            scope, BeginStoryboardName);

        StoryboardActionHelper.InvokeControllableByName(scope, BeginStoryboardName, apply);

        Log.Debug("[PauseStoryboard] InvokeByName completed");
    }
}

public sealed class ResumeStoryboard : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ResumeStoryboard>();

    public string BeginStoryboardName { get; set; } = string.Empty;

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[ResumeStoryboard] Invoke called with target={Target}, beginStoryboardName={BeginStoryboardName}",
            target, BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(target);
        if (scope == null)
        {
            Log.Debug("[ResumeStoryboard] Invoke early return: scope is null");
            return;
        }

        Log.Information("[ResumeStoryboard] Invoking resume for storyboard={BeginStoryboardName}", BeginStoryboardName);

        InvokeByName(scope, s => s.Resume(AnimationManager.Current.CurrentTime));

        Log.Debug("[ResumeStoryboard] Invoke completed");
    }

    internal override void Invoke(TriggerActionContext context)
    {
        Log.Debug("[ResumeStoryboard] Invoke(TriggerActionContext) called with beginStoryboardName={BeginStoryboardName}",
            BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(context);
        if (scope == null)
        {
            Log.Debug("[ResumeStoryboard] Invoke(TriggerActionContext) early return: scope is null");
            return;
        }

        Log.Information("[ResumeStoryboard] Invoke(TriggerActionContext) invoking resume for storyboard={BeginStoryboardName}",
            BeginStoryboardName);

        InvokeByName(scope, s => s.Resume(AnimationManager.Current.CurrentTime));

        Log.Debug("[ResumeStoryboard] Invoke(TriggerActionContext) completed");
    }

    private void InvokeByName(FrameworkElement scope, Action<StoryboardInstance> apply)
    {
        Log.Debug("[ResumeStoryboard] InvokeByName called with scope={Scope}, beginStoryboardName={BeginStoryboardName}",
            scope, BeginStoryboardName);

        StoryboardActionHelper.InvokeControllableByName(scope, BeginStoryboardName, apply);

        Log.Debug("[ResumeStoryboard] InvokeByName completed");
    }
}

public sealed class StopStoryboard : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<StopStoryboard>();

    public string BeginStoryboardName { get; set; } = string.Empty;

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[StopStoryboard] Invoke called with target={Target}, beginStoryboardName={BeginStoryboardName}",
            target, BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(target);
        if (scope == null)
        {
            Log.Debug("[StopStoryboard] Invoke early return: scope is null");
            return;
        }

        Log.Information("[StopStoryboard] Invoking stop for storyboard={BeginStoryboardName}", BeginStoryboardName);

        InvokeByName(scope, s => s.Stop());

        Log.Debug("[StopStoryboard] Invoke completed");
    }

    internal override void Invoke(TriggerActionContext context)
    {
        Log.Debug("[StopStoryboard] Invoke(TriggerActionContext) called with beginStoryboardName={BeginStoryboardName}",
            BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(context);
        if (scope == null)
        {
            Log.Debug("[StopStoryboard] Invoke(TriggerActionContext) early return: scope is null");
            return;
        }

        Log.Information("[StopStoryboard] Invoke(TriggerActionContext) invoking stop for storyboard={BeginStoryboardName}",
            BeginStoryboardName);

        InvokeByName(scope, s => s.Stop());

        Log.Debug("[StopStoryboard] Invoke(TriggerActionContext) completed");
    }

    private void InvokeByName(FrameworkElement scope, Action<StoryboardInstance> apply)
    {
        Log.Debug("[StopStoryboard] InvokeByName called with scope={Scope}, beginStoryboardName={BeginStoryboardName}",
            scope, BeginStoryboardName);

        StoryboardActionHelper.InvokeControllableByName(scope, BeginStoryboardName, apply);

        Log.Debug("[StopStoryboard] InvokeByName completed");
    }
}

public sealed class RemoveStoryboard : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RemoveStoryboard>();

    public string BeginStoryboardName { get; set; } = string.Empty;

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[RemoveStoryboard] Invoke called with target={Target}, beginStoryboardName={BeginStoryboardName}",
            target, BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(target);
        if (scope == null)
        {
            Log.Debug("[RemoveStoryboard] Invoke early return: scope is null");
            return;
        }

        Log.Information("[RemoveStoryboard] Invoking remove for storyboard={BeginStoryboardName}", BeginStoryboardName);

        InvokeByName(scope, s => s.Remove());

        Log.Debug("[RemoveStoryboard] Invoke completed");
    }

    internal override void Invoke(TriggerActionContext context)
    {
        Log.Debug("[RemoveStoryboard] Invoke(TriggerActionContext) called with beginStoryboardName={BeginStoryboardName}",
            BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(context);
        if (scope == null)
        {
            Log.Debug("[RemoveStoryboard] Invoke(TriggerActionContext) early return: scope is null");
            return;
        }

        Log.Information("[RemoveStoryboard] Invoke(TriggerActionContext) invoking remove for storyboard={BeginStoryboardName}",
            BeginStoryboardName);

        InvokeByName(scope, s => s.Remove());

        Log.Debug("[RemoveStoryboard] Invoke(TriggerActionContext) completed");
    }

    private void InvokeByName(FrameworkElement scope, Action<StoryboardInstance> apply)
    {
        Log.Debug("[RemoveStoryboard] InvokeByName called with scope={Scope}, beginStoryboardName={BeginStoryboardName}",
            scope, BeginStoryboardName);

        StoryboardActionHelper.InvokeControllableByName(scope, BeginStoryboardName, apply);

        Log.Debug("[RemoveStoryboard] InvokeByName completed");
    }
}

public sealed class SeekStoryboard : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SeekStoryboard>();

    public string BeginStoryboardName { get; set; } = string.Empty;

    public TimeSpan Offset { get; set; } = TimeSpan.Zero;

    public TimeSeekOrigin Origin { get; set; } = TimeSeekOrigin.BeginTime;

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[SeekStoryboard] Invoke called with target={Target}, beginStoryboardName={BeginStoryboardName}, offset={Offset}, origin={Origin}",
            target, BeginStoryboardName, Offset, Origin);

        var scope = StoryboardActionHelper.ResolveScope(target);
        if (scope == null)
        {
            Log.Debug("[SeekStoryboard] Invoke early return: scope is null");
            return;
        }

        Log.Information("[SeekStoryboard] Invoking seek for storyboard={BeginStoryboardName}, offset={Offset}, origin={Origin}",
            BeginStoryboardName, Offset, Origin);

        InvokeByName(scope, s => s.Seek(Offset, Origin, AnimationManager.Current.CurrentTime));

        Log.Debug("[SeekStoryboard] Invoke completed");
    }

    internal override void Invoke(TriggerActionContext context)
    {
        Log.Debug("[SeekStoryboard] Invoke(TriggerActionContext) called with beginStoryboardName={BeginStoryboardName}, offset={Offset}, origin={Origin}",
            BeginStoryboardName, Offset, Origin);

        var scope = StoryboardActionHelper.ResolveScope(context);
        if (scope == null)
        {
            Log.Debug("[SeekStoryboard] Invoke(TriggerActionContext) early return: scope is null");
            return;
        }

        Log.Information("[SeekStoryboard] Invoke(TriggerActionContext) invoking seek for storyboard={BeginStoryboardName}, offset={Offset}, origin={Origin}",
            BeginStoryboardName, Offset, Origin);

        InvokeByName(scope, s => s.Seek(Offset, Origin, AnimationManager.Current.CurrentTime));

        Log.Debug("[SeekStoryboard] Invoke(TriggerActionContext) completed");
    }

    private void InvokeByName(FrameworkElement scope, Action<StoryboardInstance> apply)
    {
        Log.Debug("[SeekStoryboard] InvokeByName called with scope={Scope}, beginStoryboardName={BeginStoryboardName}",
            scope, BeginStoryboardName);

        StoryboardActionHelper.InvokeControllableByName(scope, BeginStoryboardName, apply);

        Log.Debug("[SeekStoryboard] InvokeByName completed");
    }
}

public sealed class SetStoryboardSpeedRatio : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SetStoryboardSpeedRatio>();

    public string BeginStoryboardName { get; set; } = string.Empty;

    public float SpeedRatio { get; set; } = 1f;

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[SetStoryboardSpeedRatio] Invoke called with target={Target}, beginStoryboardName={BeginStoryboardName}, speedRatio={SpeedRatio}",
            target, BeginStoryboardName, SpeedRatio);

        ValidateSpeedRatio();

        var scope = StoryboardActionHelper.ResolveScope(target);
        if (scope == null)
        {
            Log.Debug("[SetStoryboardSpeedRatio] Invoke early return: scope is null");
            return;
        }

        Log.Information("[SetStoryboardSpeedRatio] Invoking speed ratio set for storyboard={BeginStoryboardName}, speedRatio={SpeedRatio}",
            BeginStoryboardName, SpeedRatio);

        StoryboardActionHelper.InvokeControllableByName(
            scope,
            BeginStoryboardName,
            s => AnimationManager.Current.SetControllableSpeedRatio(s, SpeedRatio));

        Log.Debug("[SetStoryboardSpeedRatio] Invoke completed");
    }

    internal override void Invoke(TriggerActionContext context)
    {
        Log.Debug("[SetStoryboardSpeedRatio] Invoke(TriggerActionContext) called with beginStoryboardName={BeginStoryboardName}, speedRatio={SpeedRatio}",
            BeginStoryboardName, SpeedRatio);

        ValidateSpeedRatio();

        var scope = StoryboardActionHelper.ResolveScope(context);
        if (scope == null)
        {
            Log.Debug("[SetStoryboardSpeedRatio] Invoke(TriggerActionContext) early return: scope is null");
            return;
        }

        Log.Information("[SetStoryboardSpeedRatio] Invoke(TriggerActionContext) invoking speed ratio set for storyboard={BeginStoryboardName}, speedRatio={SpeedRatio}",
            BeginStoryboardName, SpeedRatio);

        StoryboardActionHelper.InvokeControllableByName(
            scope,
            BeginStoryboardName,
            s => AnimationManager.Current.SetControllableSpeedRatio(s, SpeedRatio));

        Log.Debug("[SetStoryboardSpeedRatio] Invoke(TriggerActionContext) completed");
    }

    private void ValidateSpeedRatio()
    {
        Log.Debug("[SetStoryboardSpeedRatio] ValidateSpeedRatio called with speedRatio={SpeedRatio}", SpeedRatio);

        if (!float.IsFinite(SpeedRatio) || SpeedRatio <= 0f)
        {
            Log.Error("[SetStoryboardSpeedRatio] ValidateSpeedRatio throwing InvalidOperationException: speedRatio={SpeedRatio} is not finite positive",
                SpeedRatio);
            throw new InvalidOperationException(
                $"SetStoryboardSpeedRatio requires a finite positive SpeedRatio. Actual value: {SpeedRatio}.");
        }

        Log.Debug("[SetStoryboardSpeedRatio] ValidateSpeedRatio passed");
    }
}

public sealed class SkipStoryboardToFill : TriggerAction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SkipStoryboardToFill>();

    public string BeginStoryboardName { get; set; } = string.Empty;

    public override void Invoke(DependencyObject target)
    {
        Log.Debug("[SkipStoryboardToFill] Invoke called with target={Target}, beginStoryboardName={BeginStoryboardName}",
            target, BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(target);
        if (scope == null)
        {
            Log.Debug("[SkipStoryboardToFill] Invoke early return: scope is null");
            return;
        }

        Log.Information("[SkipStoryboardToFill] Invoking skip to fill for storyboard={BeginStoryboardName}", BeginStoryboardName);

        StoryboardActionHelper.InvokeControllableByName(
            scope,
            BeginStoryboardName,
            s => s.SkipToFill(AnimationManager.Current.CurrentTime));

        Log.Debug("[SkipStoryboardToFill] Invoke completed");
    }

    internal override void Invoke(TriggerActionContext context)
    {
        Log.Debug("[SkipStoryboardToFill] Invoke(TriggerActionContext) called with beginStoryboardName={BeginStoryboardName}",
            BeginStoryboardName);

        var scope = StoryboardActionHelper.ResolveScope(context);
        if (scope == null)
        {
            Log.Debug("[SkipStoryboardToFill] Invoke(TriggerActionContext) early return: scope is null");
            return;
        }

        Log.Information("[SkipStoryboardToFill] Invoke(TriggerActionContext) invoking skip to fill for storyboard={BeginStoryboardName}",
            BeginStoryboardName);

        StoryboardActionHelper.InvokeControllableByName(
            scope,
            BeginStoryboardName,
            s => s.SkipToFill(AnimationManager.Current.CurrentTime));

        Log.Debug("[SkipStoryboardToFill] Invoke(TriggerActionContext) completed");
    }
}

internal static class StoryboardActionHelper
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(StoryboardActionHelper));

    public static FrameworkElement? ResolveScope(DependencyObject target)
    {
        Log.Debug("[StoryboardActionHelper] ResolveScope(DependencyObject) called with target={Target}", target);

        var result = target as FrameworkElement;

        Log.Debug("[StoryboardActionHelper] ResolveScope(DependencyObject) returning scope={Scope}, isFrameworkElement={IsFrameworkElement}",
            result, result != null);

        return result;
    }

    public static FrameworkElement? ResolveScope(TriggerActionContext context)
    {
        Log.Debug("[StoryboardActionHelper] ResolveScope(TriggerActionContext) called with context target={Target}, scope={Scope}",
            context.Target, context.Scope);

        var result = context.Scope ?? context.Target as FrameworkElement;

        Log.Debug("[StoryboardActionHelper] ResolveScope(TriggerActionContext) returning scope={Scope}, usedContextScope={UsedContextScope}",
            result, context.Scope != null);

        return result;
    }

    public static void InvokeControllableByName(
        FrameworkElement scope,
        string beginStoryboardName,
        Action<StoryboardInstance> apply)
    {
        Log.Debug("[StoryboardActionHelper] InvokeControllableByName called with scope={Scope}, beginStoryboardName={BeginStoryboardName}",
            scope, beginStoryboardName);

        if (string.IsNullOrWhiteSpace(beginStoryboardName))
        {
            Log.Debug("[StoryboardActionHelper] InvokeControllableByName early return: beginStoryboardName is null or whitespace");
            return;
        }

        if (AnimationManager.Current.TryResolveControllable(scope, beginStoryboardName, out var instance) && instance != null)
        {
            Log.Debug("[StoryboardActionHelper] InvokeControllableByName resolved instance={Instance}, invoking apply action",
                instance);

            apply(instance);

            Log.Debug("[StoryboardActionHelper] InvokeControllableByName apply action completed");
        }
        else
        {
            Log.Debug("[StoryboardActionHelper] InvokeControllableByName early return: could not resolve controllable for beginStoryboardName={BeginStoryboardName}",
                beginStoryboardName);
        }
    }
}
