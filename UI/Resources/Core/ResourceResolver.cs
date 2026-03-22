using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class ResourceResolver
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(ResourceResolver));

    public static bool TryFindResource(FrameworkElement element, object key, out object? resource)
    {
        Log.Debug("[ResourceResolver] TryFindResource called with element={Element}, key={Key}", element, key);
        var result = TryFindResource(element, key, out resource, includeApplicationResources: true);
        Log.Debug("[ResourceResolver] TryFindResource returning result={Result}, resource={Resource}", result, resource);
        return result;
    }

    internal static bool TryFindResource(
        FrameworkElement element,
        object key,
        out object? resource,
        bool includeApplicationResources)
    {
        Log.Debug("[ResourceResolver] TryFindResource internal called with element={Element}, key={Key}, includeApplicationResources={IncludeAppResources}",
            element, key, includeApplicationResources);

        if (element.Resources.TryGetValue(key, out var local))
        {
            Log.Debug("[ResourceResolver] Found resource in element local Resources with key={Key}", key);
            resource = local;
            Log.Debug("[ResourceResolver] TryFindResource internal returning true from local Resources check");
            return true;
        }

        Log.Debug("[ResourceResolver] Resource not found in element local Resources, key={Key}, traversing visual parent chain", key);

        var visited = new HashSet<FrameworkElement> { element };
        Log.Debug("[ResourceResolver] Created visited set with initial element={Element}, visitedCount={VisitedCount}", element, visited.Count);

        for (var current = element.VisualParent; current != null; current = current.VisualParent)
        {
            Log.Debug("[ResourceResolver] Checking visual parent current={Current}", current);

            if (current is FrameworkElement framework && framework.Resources.TryGetValue(key, out var value))
            {
                Log.Debug("[ResourceResolver] Found resource in visual parent Resources with key={Key}", key);
                resource = value;
                Log.Debug("[ResourceResolver] TryFindResource internal returning true from visual parent check");
                return true;
            }

            if (current is FrameworkElement visitedFramework)
            {
                var added = visited.Add(visitedFramework);
                Log.Debug("[ResourceResolver] Added visual parent to visited set, current={Current}, added={Added}, visitedCount={VisitedCount}",
                    current, added, visited.Count);
            }
            else
            {
                Log.Debug("[ResourceResolver] Visual parent is not FrameworkElement, skipping visited check, current={Current}", current);
            }
        }

        Log.Debug("[ResourceResolver] Exhausted visual parent chain, now traversing logical parent chain");

        for (var current = element.LogicalParent; current != null; current = current.LogicalParent)
        {
            Log.Debug("[ResourceResolver] Checking logical parent current={Current}", current);

            if (current is not FrameworkElement framework || visited.Contains(framework))
            {
                Log.Debug("[ResourceResolver] Skipping logical parent - not FrameworkElement or already visited, current={Current}", current);
                continue;
            }

            Log.Debug("[ResourceResolver] Logical parent is new FrameworkElement, checking Resources, current={Current}", current);

            if (framework.Resources.TryGetValue(key, out var value))
            {
                Log.Debug("[ResourceResolver] Found resource in logical parent Resources with key={Key}", key);
                resource = value;
                Log.Debug("[ResourceResolver] TryFindResource internal returning true from logical parent check");
                return true;
            }

            visited.Add(framework);
            Log.Debug("[ResourceResolver] Added logical parent to visited set, current={Current}, visitedCount={VisitedCount}", current, visited.Count);
        }

        Log.Debug("[ResourceResolver] Resource not found in visual or logical parent chain, key={Key}, includeApplicationResources={IncludeAppResources}", key, includeApplicationResources);

        if (includeApplicationResources)
        {
            Log.Debug("[ResourceResolver] Checking application-level resources");

            if (UiApplication.Current.Resources.TryGetValue(key, out var applicationResource))
            {
                Log.Debug("[ResourceResolver] Found resource in application Resources with key={Key}", key);
                resource = applicationResource;
                Log.Debug("[ResourceResolver] TryFindResource internal returning true from application Resources check");
                return true;
            }

            Log.Debug("[ResourceResolver] Resource not found in application Resources, key={Key}", key);
        }
        else
        {
            Log.Debug("[ResourceResolver] Skipping application-level resources check, includeApplicationResources={IncludeAppResources}", includeApplicationResources);
        }

        resource = null;
        Log.Debug("[ResourceResolver] TryFindResource internal returning false, resource=null");
        return false;
    }
}