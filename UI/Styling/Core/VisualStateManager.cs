using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class VisualStateManager
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(VisualStateManager));

    public static readonly DependencyProperty VisualStateGroupsProperty =
        DependencyProperty.RegisterAttached(
            "VisualStateGroups",
            typeof(VisualStateGroupCollection),
            typeof(VisualStateManager),
            new FrameworkPropertyMetadata(null));

    public static VisualStateGroupCollection GetVisualStateGroups(DependencyObject dependencyObject)
    {
        Log.Debug("[VisualStateManager] GetVisualStateGroups called with dependencyObject={DependencyObject}", dependencyObject);

        if (dependencyObject.GetValue(VisualStateGroupsProperty) is VisualStateGroupCollection groups)
        {
            Log.Debug("[VisualStateManager] GetVisualStateGroups returning existing group collection, count={Count}", groups.Count);
            return groups;
        }

        Log.Debug("[VisualStateManager] GetVisualStateGroups creating new VisualStateGroupCollection for dependencyObject={DependencyObject}", dependencyObject);
        groups = new VisualStateGroupCollection();
        dependencyObject.SetValue(VisualStateGroupsProperty, groups);
        Log.Information("[VisualStateManager] GetVisualStateGroups created and assigned new VisualStateGroupCollection");
        return groups;
    }

    public static void SetVisualStateGroups(DependencyObject dependencyObject, VisualStateGroupCollection? value)
    {
        Log.Debug("[VisualStateManager] SetVisualStateGroups called with dependencyObject={DependencyObject}, value={Value}", dependencyObject, value);
        dependencyObject.SetValue(VisualStateGroupsProperty, value);
        Log.Information("[VisualStateManager] SetVisualStateGroups assigned value={Value}", value);
    }

    public static bool GoToState(Control control, string stateName, bool useTransitions = true)
    {
        Log.Debug("[VisualStateManager] GoToState called with control={Control}, stateName={StateName}, useTransitions={UseTransitions}", control, stateName, useTransitions);

        if (TryGetStateHost(control, out var stateHost) && stateHost != null)
        {
            Log.Debug("[VisualStateManager] GoToState found state host={StateHost}, creating TriggerActionContext", stateHost);
            var context = new TriggerActionContext(
                control,
                stateHost,
                name => control.FindTemplateNamedObject(name));
            if (TryGoToState(stateHost, context, stateName))
            {
                Log.Information("[VisualStateManager] GoToState succeeded via state host for stateName={StateName}", stateName);
                return true;
            }
            else
            {
                Log.Debug("[VisualStateManager] GoToState TryGoToState returned false for stateName={StateName}", stateName);
            }
        }
        else
        {
            Log.Debug("[VisualStateManager] GoToState could not find state host for control={Control}", control);
        }

        if (control is FrameworkElement frameworkElement)
        {
            Log.Debug("[VisualStateManager] GoToState falling back to GoToElementState for frameworkElement={FrameworkElement}", frameworkElement);
            var result = GoToElementState(frameworkElement, stateName, useTransitions);
            Log.Information("[VisualStateManager] GoToState GoToElementState returned={Result} for stateName={StateName}", result, stateName);
            return result;
        }

        Log.Warning("[VisualStateManager] GoToState could not transition to stateName={StateName}, control is not a FrameworkElement", stateName);
        return false;
    }

    public static bool GoToElementState(FrameworkElement element, string stateName, bool useTransitions = true)
    {
        Log.Debug("[VisualStateManager] GoToElementState called with element={Element}, stateName={StateName}, useTransitions={UseTransitions}", element, stateName, useTransitions);

        var context = new TriggerActionContext(
            element,
            element,
            name => NameScopeService.FindName(element, name) ?? element.FindName(name));
        Log.Debug("[VisualStateManager] GoToElementState created TriggerActionContext, invoking TryGoToState");

        var result = TryGoToState(element, context, stateName);
        Log.Information("[VisualStateManager] GoToElementState TryGoToState returned={Result} for stateName={StateName}", result, stateName);
        return result;
    }

    internal static void ClearState(FrameworkElement? stateHost)
    {
        Log.Debug("[VisualStateManager] ClearState called with stateHost={StateHost}", stateHost);

        if (stateHost == null)
        {
            Log.Debug("[VisualStateManager] ClearState early return: stateHost is null");
            return;
        }

        if (stateHost.GetValue(VisualStateGroupsProperty) is not VisualStateGroupCollection groups)
        {
            Log.Debug("[VisualStateManager] ClearState early return: no VisualStateGroupCollection on stateHost={StateHost}", stateHost);
            return;
        }

        Log.Debug("[VisualStateManager] ClearState iterating over {Count} groups to clear state", groups.Count);
        for (var i = 0; i < groups.Count; i++)
        {
            Log.Debug("[VisualStateManager] ClearState clearing group index={Index}", i);
            groups[i].ClearState(stateHost);
        }
        Log.Information("[VisualStateManager] ClearState completed for stateHost={StateHost}, cleared {Count} groups", stateHost, groups.Count);
    }

    private static bool TryGetStateHost(Control control, out FrameworkElement? stateHost)
    {
        Log.Debug("[VisualStateManager] TryGetStateHost called with control={Control}", control);

        foreach (var child in control.GetVisualChildren())
        {
            if (child is FrameworkElement frameworkElement)
            {
                Log.Debug("[VisualStateManager] TryGetStateHost found FrameworkElement child={Child}, returning as stateHost", child);
                stateHost = frameworkElement;
                return true;
            }
        }

        Log.Debug("[VisualStateManager] TryGetStateHost found no FrameworkElement children, returning false");
        stateHost = null;
        return false;
    }

    private static bool TryGoToState(DependencyObject target, TriggerActionContext context, string stateName)
    {
        Log.Debug("[VisualStateManager] TryGoToState called with target={Target}, stateName={StateName}", target, stateName);

        if (target.GetValue(VisualStateGroupsProperty) is not VisualStateGroupCollection groups)
        {
            Log.Debug("[VisualStateManager] TryGoToState early return: no VisualStateGroupCollection on target={Target}", target);
            return false;
        }

        Log.Debug("[VisualStateManager] TryGoToState found {Count} visual state groups", groups.Count);
        var matched = false;
        for (var i = 0; i < groups.Count; i++)
        {
            var group = groups[i];
            Log.Debug("[VisualStateManager] TryGoToState checking group index={Index}, name={GroupName}", i, group.Name);

            if (!group.ContainsState(stateName))
            {
                Log.Debug("[VisualStateManager] TryGoToState group index={Index} does not contain stateName={StateName}, skipping", i, stateName);
                continue;
            }

            Log.Debug("[VisualStateManager] TryGoToState group index={Index} contains stateName={StateName}, invoking GoToState", i, stateName);
            matched = group.GoToState(context, stateName) || matched;
        }

        Log.Information("[VisualStateManager] TryGoToState returning matched={Matched} for stateName={StateName}", matched, stateName);
        return matched;
    }
}
