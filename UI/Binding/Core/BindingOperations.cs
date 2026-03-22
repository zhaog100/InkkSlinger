using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class BindingOperations
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(BindingOperations));

    private static readonly Dictionary<(DependencyObject Target, DependencyProperty Property), IBindingExpression> ActiveBindings = new();

    public static BindingExpression SetBinding(
        DependencyObject target,
        DependencyProperty dependencyProperty,
        Binding binding)
    {
        Log.Debug("[BindingOperations] SetBinding(DependencyObject) called with target={Target}, property={Property}", target, dependencyProperty);
        var result = (BindingExpression)SetBinding(target, dependencyProperty, (BindingBase)binding);
        Log.Debug("[BindingOperations] SetBinding(DependencyObject) returning BindingExpression", result);
        return result;
    }

    public static IBindingExpression SetBinding(
        DependencyObject target,
        DependencyProperty dependencyProperty,
        BindingBase binding)
    {
        Log.Debug("[BindingOperations] SetBinding called with target={Target}, property={Property}, bindingType={BindingType}", target, dependencyProperty, binding?.GetType().Name ?? "<null>");

        ClearBinding(target, dependencyProperty);

        IBindingExpression expression = binding switch
        {
            Binding singleBinding => new BindingExpression(target, dependencyProperty, singleBinding),
            MultiBinding multiBinding => new MultiBindingExpression(target, dependencyProperty, multiBinding),
            PriorityBinding priorityBinding => new PriorityBindingExpression(target, dependencyProperty, priorityBinding),
            _ => throw new System.NotSupportedException($"Binding type '{binding.GetType().Name}' is not supported.")
        };

        var countBefore = ActiveBindings.Count;
        ActiveBindings[(target, dependencyProperty)] = expression;
        var countAfter = ActiveBindings.Count;
        Log.Information("[BindingOperations] Binding registered for target={Target}, property={Property}, activeBindingsDelta={ActiveBindingsDelta}", target, dependencyProperty, countAfter - countBefore);

        return expression;
    }

    public static void ClearBinding(DependencyObject target, DependencyProperty dependencyProperty)
    {
        Log.Debug("[BindingOperations] ClearBinding called with target={Target}, property={Property}", target, dependencyProperty);
        if (ActiveBindings.Remove((target, dependencyProperty), out var expression))
        {
            Log.Information("[BindingOperations] Binding cleared for target={Target}, property={Property}", target, dependencyProperty);
            expression.Dispose();
        }
        else
        {
            Log.Debug("[BindingOperations] ClearBinding found no active binding for target={Target}, property={Property}", target, dependencyProperty);
        }
    }

    public static void UpdateTarget(DependencyObject target, DependencyProperty dependencyProperty)
    {
        Log.Debug("[BindingOperations] UpdateTarget called with target={Target}, property={Property}", target, dependencyProperty);
        if (ActiveBindings.TryGetValue((target, dependencyProperty), out var expression))
        {
            Log.Debug("[BindingOperations] UpdateTarget found binding, invoking UpdateTarget on expression", expression);
            expression.UpdateTarget();
        }
        else
        {
            Log.Debug("[BindingOperations] UpdateTarget found no binding for target={Target}, property={Property}", target, dependencyProperty);
        }
    }

    public static void UpdateSource(DependencyObject target, DependencyProperty dependencyProperty)
    {
        Log.Debug("[BindingOperations] UpdateSource called with target={Target}, property={Property}", target, dependencyProperty);
        if (ActiveBindings.TryGetValue((target, dependencyProperty), out var expression))
        {
            Log.Debug("[BindingOperations] UpdateSource found binding, invoking UpdateSource on expression", expression);
            expression.UpdateSource();
        }
        else
        {
            Log.Debug("[BindingOperations] UpdateSource found no binding for target={Target}, property={Property}", target, dependencyProperty);
        }
    }

    internal static void NotifyTargetTreeChanged(DependencyObject target)
    {
        Log.Debug("[BindingOperations] NotifyTargetTreeChanged called with target={Target}", target);
        var matchingExpressions = new List<IBindingExpression>();

        foreach (var pair in ActiveBindings)
        {
            if (!ReferenceEquals(pair.Key.Target, target))
            {
                Log.Debug("[BindingOperations] NotifyTargetTreeChanged skipping non-matching target={NonMatchingTarget}", pair.Key.Target);
                continue;
            }

            Log.Debug("[BindingOperations] NotifyTargetTreeChanged adding matching expression for target={Target}", pair.Key.Target);
            matchingExpressions.Add(pair.Value);
        }

        Log.Information("[BindingOperations] NotifyTargetTreeChanged found {MatchCount} matching expressions for target={Target}", matchingExpressions.Count, target);

        foreach (var expression in matchingExpressions)
        {
            Log.Debug("[BindingOperations] Notifying expression={Expression} of target tree change", expression);
            expression.OnTargetTreeChanged();
        }
    }

    internal static void NotifyTargetTreeChangedRecursive(UIElement root)
    {
        Log.Debug("[BindingOperations] NotifyTargetTreeChangedRecursive called with root={Root}", root);
        var visited = new HashSet<UIElement>();
        Log.Information("[BindingOperations] NotifyTargetTreeChangedRecursive starting traversal from root={Root}", root);
        NotifyTargetTreeChangedRecursive(root, visited);
        Log.Information("[BindingOperations] NotifyTargetTreeChangedRecursive completed traversal from root={Root}, visitedCount={VisitedCount}", root, visited.Count);
    }

    private static void NotifyTargetTreeChangedRecursive(UIElement element, HashSet<UIElement> visited)
    {
        Log.Debug("[BindingOperations] NotifyTargetTreeChangedRecursive visiting element={Element}", element);
        if (!visited.Add(element))
        {
            Log.Debug("[BindingOperations] NotifyTargetTreeChangedRecursive skipping already-visited element={Element}", element);
            return;
        }

        NotifyTargetTreeChanged(element);

        foreach (var child in element.GetVisualChildren())
        {
            Log.Debug("[BindingOperations] NotifyTargetTreeChangedRecursive recursing into visual child={Child} of element={Element}", child, element);
            NotifyTargetTreeChangedRecursive(child, visited);
        }

        foreach (var child in element.GetLogicalChildren())
        {
            Log.Debug("[BindingOperations] NotifyTargetTreeChangedRecursive recursing into logical child={Child} of element={Element}", child, element);
            NotifyTargetTreeChangedRecursive(child, visited);
        }
    }
}
