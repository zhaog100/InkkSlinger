using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class Storyboard : Timeline
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Storyboard>();

    private readonly List<Timeline> _children = new();

    public IList<Timeline> Children => _children;

    public void Begin(
        FrameworkElement containingObject,
        bool isControllable = false,
        HandoffBehavior handoff = HandoffBehavior.SnapshotAndReplace)
    {
        Log.Debug("[Storyboard] Begin called with containingObject={ContainingObject}, isControllable={IsControllable}, handoff={HandoffBehavior}", containingObject, isControllable, handoff);
        try
        {
            AnimationManager.Current.BeginStoryboard(this, containingObject, null, null, isControllable, handoff);
            Log.Information("[Storyboard] Begin completed for containingObject={ContainingObject}", containingObject);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Storyboard] Begin failed for containingObject={ContainingObject}", containingObject);
            throw;
        }
    }

    public void Pause(FrameworkElement containingObject)
    {
        Log.Debug("[Storyboard] Pause called with containingObject={ContainingObject}", containingObject);
        try
        {
            AnimationManager.Current.PauseStoryboard(this, containingObject);
            Log.Information("[Storyboard] Pause completed for containingObject={ContainingObject}", containingObject);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Storyboard] Pause failed for containingObject={ContainingObject}", containingObject);
            throw;
        }
    }

    public void Resume(FrameworkElement containingObject)
    {
        Log.Debug("[Storyboard] Resume called with containingObject={ContainingObject}", containingObject);
        try
        {
            AnimationManager.Current.ResumeStoryboard(this, containingObject);
            Log.Information("[Storyboard] Resume completed for containingObject={ContainingObject}", containingObject);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Storyboard] Resume failed for containingObject={ContainingObject}", containingObject);
            throw;
        }
    }

    public void Stop(FrameworkElement containingObject)
    {
        Log.Debug("[Storyboard] Stop called with containingObject={ContainingObject}", containingObject);
        try
        {
            AnimationManager.Current.StopStoryboard(this, containingObject);
            Log.Information("[Storyboard] Stop completed for containingObject={ContainingObject}", containingObject);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Storyboard] Stop failed for containingObject={ContainingObject}", containingObject);
            throw;
        }
    }

    public void Remove(FrameworkElement containingObject)
    {
        Log.Debug("[Storyboard] Remove called with containingObject={ContainingObject}", containingObject);
        try
        {
            AnimationManager.Current.RemoveStoryboard(this, containingObject);
            Log.Information("[Storyboard] Remove completed for containingObject={ContainingObject}", containingObject);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Storyboard] Remove failed for containingObject={ContainingObject}", containingObject);
            throw;
        }
    }

    public void Seek(FrameworkElement containingObject, TimeSpan offset)
    {
        Log.Debug("[Storyboard] Seek called with containingObject={ContainingObject}, offset={Offset}", containingObject, offset);
        try
        {
            AnimationManager.Current.SeekStoryboard(this, containingObject, offset);
            Log.Information("[Storyboard] Seek completed for containingObject={ContainingObject}, offset={Offset}", containingObject, offset);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Storyboard] Seek failed for containingObject={ContainingObject}, offset={Offset}", containingObject, offset);
            throw;
        }
    }

    public void SetSpeedRatio(FrameworkElement containingObject, float speedRatio)
    {
        Log.Debug("[Storyboard] SetSpeedRatio called with containingObject={ContainingObject}, speedRatio={SpeedRatio}", containingObject, speedRatio);
        try
        {
            AnimationManager.Current.SetStoryboardSpeedRatio(this, containingObject, speedRatio);
            Log.Information("[Storyboard] SetSpeedRatio completed for containingObject={ContainingObject}, speedRatio={SpeedRatio}", containingObject, speedRatio);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Storyboard] SetSpeedRatio failed for containingObject={ContainingObject}, speedRatio={SpeedRatio}", containingObject, speedRatio);
            throw;
        }
    }

    public void SkipToFill(FrameworkElement containingObject)
    {
        Log.Debug("[Storyboard] SkipToFill called with containingObject={ContainingObject}", containingObject);
        try
        {
            AnimationManager.Current.SkipStoryboardToFill(this, containingObject);
            Log.Information("[Storyboard] SkipToFill completed for containingObject={ContainingObject}", containingObject);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[Storyboard] SkipToFill failed for containingObject={ContainingObject}", containingObject);
            throw;
        }
    }

    public static void SetTargetName(object timeline, string value)
    {
        Log.Debug("[Storyboard] SetTargetName called with timeline={Timeline}, value={Value}", timeline, value);
        if (timeline is AnimationTimeline animation)
        {
            animation.TargetName = value ?? string.Empty;
            Log.Debug("[Storyboard] SetTargetName applied TargetName={TargetName} to AnimationTimeline", animation.TargetName);
        }
        else
        {
            Log.Warning("[Storyboard] SetTargetName - timeline is not AnimationTimeline, type={TimelineType}", timeline?.GetType().Name ?? "null");
        }
    }

    public static string GetTargetName(object timeline)
    {
        Log.Debug("[Storyboard] GetTargetName called with timeline={Timeline}", timeline);
        string result;
        if (timeline is AnimationTimeline animation)
        {
            result = animation.TargetName;
            Log.Debug("[Storyboard] GetTargetName returning TargetName={TargetName}", result);
        }
        else
        {
            result = string.Empty;
            Log.Warning("[Storyboard] GetTargetName - timeline is not AnimationTimeline, returning empty string");
        }
        return result;
    }

    public static void SetTargetProperty(object timeline, string value)
    {
        Log.Debug("[Storyboard] SetTargetProperty called with timeline={Timeline}, value={Value}", timeline, value);
        if (timeline is AnimationTimeline animation)
        {
            animation.TargetProperty = value ?? string.Empty;
            Log.Debug("[Storyboard] SetTargetProperty applied TargetProperty={TargetProperty} to AnimationTimeline", animation.TargetProperty);
        }
        else
        {
            Log.Warning("[Storyboard] SetTargetProperty - timeline is not AnimationTimeline, type={TimelineType}", timeline?.GetType().Name ?? "null");
        }
    }

    public static string GetTargetProperty(object timeline)
    {
        Log.Debug("[Storyboard] GetTargetProperty called with timeline={Timeline}", timeline);
        string result;
        if (timeline is AnimationTimeline animation)
        {
            result = animation.TargetProperty;
            Log.Debug("[Storyboard] GetTargetProperty returning TargetProperty={TargetProperty}", result);
        }
        else
        {
            result = string.Empty;
            Log.Warning("[Storyboard] GetTargetProperty - timeline is not AnimationTimeline, returning empty string");
        }
        return result;
    }
}
