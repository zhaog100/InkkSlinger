using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class AccessKeyService
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(AccessKeyService));

    internal static bool TryExecute(char accessKey, UIElement visualRoot, UIElement? focusedElement)
    {
        var expectedKey = char.ToUpperInvariant(accessKey);
        Log.Debug("[AccessKeyService] TryExecute called with accessKey={AccessKey}, expectedKey={ExpectedKey}, focusedElement={FocusedElement}",
            accessKey, expectedKey, focusedElement?.GetType().Name);

        if (focusedElement != null &&
            TryExecuteMatchingCandidate(expectedKey, visualRoot, focusedElement, requireFocusedRoute: true))
        {
            Log.Information("[AccessKeyService] TryExecute found matching candidate via focused route, returning true");
            return true;
        }

        var result = TryExecuteMatchingCandidate(expectedKey, visualRoot, focusedElement, requireFocusedRoute: false);
        Log.Debug("[AccessKeyService] TryExecute falling back to non-focused route, result={Result}", result);
        return result;
    }

    private static bool TryExecuteMatchingCandidate(
        char expectedKey,
        UIElement visualRoot,
        UIElement? focusedElement,
        bool requireFocusedRoute)
    {
        Log.Debug("[AccessKeyService] TryExecuteMatchingCandidate called with expectedKey={ExpectedKey}, requireFocusedRoute={RequireFocusedRoute}",
            expectedKey, requireFocusedRoute);

        var candidateCount = 0;
        foreach (var accessText in EnumerateAccessTextCandidates(visualRoot))
        {
            candidateCount++;
            if (accessText.AccessKey is not char candidateKey ||
                char.ToUpperInvariant(candidateKey) != expectedKey)
            {
                Log.Debug("[AccessKeyService] TryExecuteMatchingCandidate skipping candidate {CandidateCount} - key mismatch or no access key",
                    candidateCount);
                continue;
            }

            var target = ResolveTarget(accessText);
            Log.Debug("[AccessKeyService] TryExecuteMatchingCandidate candidate {CandidateCount} resolved target={TargetType}",
                candidateCount, target?.GetType().Name ?? "null");

            if (target == null || !target.IsEnabled || !target.IsVisible)
            {
                Log.Debug("[AccessKeyService] TryExecuteMatchingCandidate skipping candidate {CandidateCount} - target is null, disabled, or invisible (IsEnabled={IsEnabled}, IsVisible={IsVisible})",
                    candidateCount, target?.IsEnabled ?? false, target?.IsVisible ?? false);
                continue;
            }

            if (requireFocusedRoute && !IsOnFocusedAncestorRoute(target, focusedElement))
            {
                Log.Debug("[AccessKeyService] TryExecuteMatchingCandidate skipping candidate {CandidateCount} - not on focused ancestor route", candidateCount);
                continue;
            }

            if (TryActivateTarget(target))
            {
                Log.Information("[AccessKeyService] TryExecuteMatchingCandidate successfully activated target, returning true");
                return true;
            }
        }

        Log.Debug("[AccessKeyService] TryExecuteMatchingCandidate exhausted {CandidateCount} candidates, returning false", candidateCount);
        return false;
    }

    private static IEnumerable<AccessText> EnumerateAccessTextCandidates(UIElement root)
    {
        Log.Debug("[AccessKeyService] EnumerateAccessTextCandidates started with root={RootType}", root.GetType().Name);

        var pending = new Stack<UIElement>();
        pending.Push(root);
        var yieldCount = 0;
        var visitedCount = 0;

        while (pending.Count > 0)
        {
            var current = pending.Pop();
            visitedCount++;

            if (current is AccessText accessText && accessText.IsVisible && accessText.IsEnabled)
            {
                yieldCount++;
                Log.Debug("[AccessKeyService] EnumerateAccessTextCandidates yielding AccessText {YieldCount} from {ElementType}",
                    yieldCount, current.GetType().Name);
                yield return accessText;
            }

            var children = new List<UIElement>();
            foreach (var child in current.GetVisualChildren())
            {
                children.Add(child);
            }

            for (var i = children.Count - 1; i >= 0; i--)
            {
                pending.Push(children[i]);
            }
        }

        Log.Debug("[AccessKeyService] EnumerateAccessTextCandidates completed - visited {VisitedCount} elements, yielded {YieldCount} AccessTexts",
            visitedCount, yieldCount);
    }

    private static UIElement? ResolveTarget(AccessText accessText)
    {
        Log.Debug("[AccessKeyService] ResolveTarget called with accessText TargetName={TargetName}",
            accessText.TargetName ?? "null");

        if (!string.IsNullOrWhiteSpace(accessText.TargetName))
        {
            var result = ResolveTargetByName(accessText, accessText.TargetName);
            Log.Debug("[AccessKeyService] ResolveTarget resolved by name to {ResultType}", result?.GetType().Name ?? "null");
            return result;
        }

        var traverseCount = 0;
        for (var current = accessText.VisualParent ?? accessText.LogicalParent;
             current != null;
             current = current.VisualParent ?? current.LogicalParent)
        {
            traverseCount++;

            if (current is ContentPresenter presenter &&
                presenter.RecognizesAccessKey)
            {
                var result = presenter.ResolveAccessKeyTarget();
                Log.Debug("[AccessKeyService] ResolveTarget traversed {TraverseCount} elements, found ContentPresenter with RecognizesAccessKey, resolved to {ResultType}",
                    traverseCount, result?.GetType().Name ?? "null");
                return result;
            }

            if (current is Label label)
            {
                var result = label.ResolveAccessKeyTarget();
                Log.Debug("[AccessKeyService] ResolveTarget traversed {TraverseCount} elements, found Label, resolved to {ResultType}",
                    traverseCount, result?.GetType().Name ?? "null");
                return result;
            }

            if (current is FrameworkElement frameworkElement &&
                frameworkElement.RecognizesAccessKey)
            {
                Log.Debug("[AccessKeyService] ResolveTarget traversed {TraverseCount} elements, found FrameworkElement with RecognizesAccessKey, returning {ElementType}",
                    traverseCount, frameworkElement.GetType().Name);
                return frameworkElement;
            }
        }

        Log.Debug("[AccessKeyService] ResolveTarget traversed {TraverseCount} elements, no target found, returning null", traverseCount);
        return null;
    }

    private static UIElement? ResolveTargetByName(AccessText accessText, string targetName)
    {
        Log.Debug("[AccessKeyService] ResolveTargetByName called with targetName={TargetName}", targetName);

        var traverseCount = 0;
        for (var current = accessText as FrameworkElement;
             current != null;
             current = current.VisualParent as FrameworkElement ?? current.LogicalParent as FrameworkElement)
        {
            traverseCount++;

            var resolved = NameScopeService.FindName(current, targetName);
            if (resolved is UIElement namedElement)
            {
                Log.Debug("[AccessKeyService] ResolveTargetByName traversed {TraverseCount} elements, found via FindName, returning {ElementType}",
                    traverseCount, namedElement.GetType().Name);
                return namedElement;
            }

            if (current.FindName(targetName) is UIElement inTree)
            {
                Log.Debug("[AccessKeyService] ResolveTargetByName traversed {TraverseCount} elements, found via in-tree FindName, returning {ElementType}",
                    traverseCount, inTree.GetType().Name);
                return inTree;
            }
        }

        Log.Debug("[AccessKeyService] ResolveTargetByName traversed {TraverseCount} elements, target not found, returning null", traverseCount);
        return null;
    }

    private static bool TryActivateTarget(UIElement target)
    {
        Log.Debug("[AccessKeyService] TryActivateTarget called with target={TargetType}", target.GetType().Name);

        if (target is Button button)
        {
            Log.Information("[AccessKeyService] TryActivateTarget invoking Button, returning true");
            button.InvokeFromInput();
            return true;
        }

        if (target is FrameworkElement frameworkElement &&
            frameworkElement.Focusable)
        {
            Log.Information("[AccessKeyService] TryActivateTarget setting focus on Focusable FrameworkElement, returning true");
            FocusManager.SetFocus(target);
            return true;
        }

        if (target is ITextInputControl)
        {
            Log.Information("[AccessKeyService] TryActivateTarget setting focus on ITextInputControl, returning true");
            FocusManager.SetFocus(target);
            return true;
        }

        Log.Debug("[AccessKeyService] TryActivateTarget target type {TargetType} is not activatable, returning false", target.GetType().Name);
        return false;
    }

    private static bool IsOnFocusedAncestorRoute(UIElement target, UIElement? focusedElement)
    {
        Log.Debug("[AccessKeyService] IsOnFocusedAncestorRoute called with target={TargetType}, focusedElement={FocusedElementType}",
            target.GetType().Name, focusedElement?.GetType().Name ?? "null");

        if (focusedElement == null)
        {
            Log.Debug("[AccessKeyService] IsOnFocusedAncestorRoute focusedElement is null, returning false");
            return false;
        }

        var traverseCount = 0;
        for (var current = focusedElement;
             current != null;
             current = current.VisualParent ?? current.LogicalParent)
        {
            traverseCount++;

            if (ReferenceEquals(current, target))
            {
                Log.Debug("[AccessKeyService] IsOnFocusedAncestorRoute found target at depth {TraverseCount}, returning true", traverseCount);
                return true;
            }
        }

        Log.Debug("[AccessKeyService] IsOnFocusedAncestorRoute traversed {TraverseCount} elements, target not on route, returning false", traverseCount);
        return false;
    }
}
