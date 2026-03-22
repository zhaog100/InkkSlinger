using System;
using System.Collections.Generic;
using System.Globalization;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class BindingGroup
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<BindingGroup>();

    private readonly List<IBindingExpression> _members = new();
    private readonly List<ValidationError> _validationErrors = new();

    public string? Name { get; set; }

    public IList<ValidationRule> ValidationRules { get; } = new List<ValidationRule>();

    public CultureInfo? Culture { get; set; }

    public IReadOnlyList<ValidationError> ValidationErrors => _validationErrors.AsReadOnly();

    public bool ValidateWithoutUpdate()
    {
        Log.Debug("[BindingGroup] ValidateWithoutUpdate entered for BindingGroup Name={Name}", Name);
        var result = EvaluateMembers(applySourceUpdates: false);
        Log.Debug("[BindingGroup] ValidateWithoutUpdate exited with result={Result}, ValidationErrorCount={ErrorCount}", result, _validationErrors.Count);
        return result;
    }

    public bool CommitEdit()
    {
        Log.Debug("[BindingGroup] CommitEdit entered for BindingGroup Name={Name}", Name);
        var result = EvaluateMembers(applySourceUpdates: true);
        Log.Debug("[BindingGroup] CommitEdit exited with result={Result}, ValidationErrorCount={ErrorCount}", result, _validationErrors.Count);
        return result;
    }

    public void CancelEdit()
    {
        Log.Debug("[BindingGroup] CancelEdit entered for BindingGroup Name={Name}", Name);
        Log.Debug("[BindingGroup] CancelEdit clearing ValidationErrors, count before clear={Count}", _validationErrors.Count);
        _validationErrors.Clear();

        var visitedTargets = new HashSet<DependencyObject>();
        foreach (var member in _members)
        {
            if (visitedTargets.Add(member.Target))
            {
                Log.Debug("[BindingGroup] CancelEdit clearing errors for target={Target}", member.Target);
                Validation.ClearErrors(member.Target, this);
            }
        }

        Log.Debug("[BindingGroup] CancelEdit exited");
    }

    internal void RegisterExpression(IBindingExpression expression)
    {
        Log.Debug("[BindingGroup] RegisterExpression entered for expression={Expression}", expression);
        if (_members.Contains(expression))
        {
            Log.Debug("[BindingGroup] RegisterExpression early exit - expression already registered");
            return;
        }

        _members.Add(expression);
        Log.Information("[BindingGroup] RegisterExpression completed - member count now={Count}", _members.Count);
    }

    internal void UnregisterExpression(IBindingExpression expression)
    {
        Log.Debug("[BindingGroup] UnregisterExpression entered for expression={Expression}", expression);
        var removed = _members.Remove(expression);
        Log.Debug("[BindingGroup] UnregisterExpression exited, removed={Removed}, member count now={Count}", removed, _members.Count);
    }

    private bool EvaluateMembers(bool applySourceUpdates)
    {
        Log.Debug("[BindingGroup] EvaluateMembers entered with applySourceUpdates={ApplySourceUpdates}", applySourceUpdates);

        Log.Debug("[BindingGroup] EvaluateMembers clearing ValidationErrors");
        _validationErrors.Clear();

        var culture = Culture ?? CultureInfo.CurrentCulture;
        Log.Debug("[BindingGroup] EvaluateMembers using culture={Culture}", culture.Name);

        foreach (var rule in ValidationRules)
        {
            var result = rule.Validate(this, culture);
            if (!result.IsValid)
            {
                Log.Debug("[BindingGroup] EvaluateMembers adding validation error for rule={Rule}, errorContent={ErrorContent}", rule, result.ErrorContent);
                _validationErrors.Add(new ValidationError(rule, this, result.ErrorContent));
            }
        }

        Log.Debug("[BindingGroup] EvaluateMembers after rule validation, error count={ErrorCount}", _validationErrors.Count);

        var errorsByTarget = new Dictionary<DependencyObject, List<ValidationError>>();
        var memberTargets = new HashSet<DependencyObject>();
        var validationPhaseFailed = false;
        foreach (var member in _members)
        {
            _ = memberTargets.Add(member.Target);
            var memberErrors = new List<ValidationError>();
            var success = member.TryValidateForBindingGroup(memberErrors);

            Log.Debug("[BindingGroup] EvaluateMembers validating member target={Target}, success={Success}, errorCount={ErrorCount}", member.Target, success, memberErrors.Count);

            if (!success && !errorsByTarget.TryGetValue(member.Target, out _))
            {
                Log.Debug("[BindingGroup] EvaluateMembers adding new error list for target={Target}", member.Target);
                errorsByTarget[member.Target] = memberErrors;
            }
            else if (!success)
            {
                Log.Debug("[BindingGroup] EvaluateMembers appending errors to existing list for target={Target}", member.Target);
                errorsByTarget[member.Target].AddRange(memberErrors);
            }

            _validationErrors.AddRange(memberErrors);
            if (!success)
            {
                Log.Debug("[BindingGroup] EvaluateMembers marking validationPhaseFailed=true for target={Target}", member.Target);
                validationPhaseFailed = true;
            }
        }

        if (validationPhaseFailed || !applySourceUpdates)
        {
            Log.Debug("[BindingGroup] EvaluateMembers early exit path - validationPhaseFailed={ValidationPhaseFailed}, applySourceUpdates={ApplySourceUpdates}", validationPhaseFailed, applySourceUpdates);
            PublishValidationErrors(memberTargets, errorsByTarget);
            var result = _validationErrors.Count == 0;
            Log.Debug("[BindingGroup] EvaluateMembers exited with result={Result}, ValidationErrorCount={ErrorCount}", result, _validationErrors.Count);
            return result;
        }

        var appliedRollbacks = new List<List<PathSnapshot>>();
        foreach (var member in _members)
        {
            var memberErrors = new List<ValidationError>();
            var snapshots = CaptureSnapshots(member);
            Log.Debug("[BindingGroup] EvaluateMembers capturing snapshots for member target={Target}, snapshotCount={SnapshotCount}", member.Target, snapshots.Count);

            var success = member.TryUpdateSourceForBindingGroup(memberErrors);
            if (success)
            {
                Log.Debug("[BindingGroup] EvaluateMembers source update succeeded for target={Target}", member.Target);
                appliedRollbacks.Add(snapshots);
                continue;
            }

            Log.Warning("[BindingGroup] EvaluateMembers source update failed for target={Target}, rolling back", member.Target);
            RestoreSnapshots(snapshots);
            for (var i = appliedRollbacks.Count - 1; i >= 0; i--)
            {
                Log.Debug("[BindingGroup] EvaluateMembers rolling back applied snapshot i={Index}", i);
                RestoreSnapshots(appliedRollbacks[i]);
            }

            if (!errorsByTarget.TryGetValue(member.Target, out var existing))
            {
                existing = new List<ValidationError>();
                errorsByTarget[member.Target] = existing;
            }

            existing.AddRange(memberErrors);
            _validationErrors.AddRange(memberErrors);
            PublishValidationErrors(memberTargets, errorsByTarget);
            Log.Debug("[BindingGroup] EvaluateMembers exited early with result=false due to update failure");
            return false;
        }

        PublishValidationErrors(memberTargets, errorsByTarget);
        var finalResult = _validationErrors.Count == 0;
        Log.Debug("[BindingGroup] EvaluateMembers exited with finalResult={Result}, ValidationErrorCount={ErrorCount}", finalResult, _validationErrors.Count);
        return finalResult;
    }

    private void PublishValidationErrors(
        HashSet<DependencyObject> memberTargets,
        Dictionary<DependencyObject, List<ValidationError>> errorsByTarget)
    {
        Log.Debug("[BindingGroup] PublishValidationErrors entered with memberTargetCount={MemberTargetCount}, errorsByTargetCount={ErrorsByTargetCount}", memberTargets.Count, errorsByTarget.Count);

        foreach (var target in memberTargets)
        {
            var targetErrors = errorsByTarget.TryGetValue(target, out var targetSpecificErrors)
                ? new List<ValidationError>(targetSpecificErrors)
                : new List<ValidationError>();
            targetErrors.AddRange(_validationErrors.FindAll(error => ReferenceEquals(error.BindingInError, this)));

            Log.Debug("[BindingGroup] PublishValidationErrors processing target={Target}, targetErrorCount={TargetErrorCount}", target, targetErrors.Count);

            if (targetErrors.Count == 0)
            {
                Log.Debug("[BindingGroup] PublishValidationErrors clearing errors for target={Target}", target);
                Validation.ClearErrors(target, this);
                continue;
            }

            Log.Debug("[BindingGroup] PublishValidationErrors setting errors for target={Target}, count={Count}", target, targetErrors.Count);
            Validation.SetErrors(target, this, targetErrors);
        }

        if (_validationErrors.Count == 0)
        {
            Log.Debug("[BindingGroup] PublishValidationErrors - no validation errors, clearing all targets");
            var visitedTargets = new HashSet<DependencyObject>();
            foreach (var member in _members)
            {
                if (visitedTargets.Add(member.Target))
                {
                    Log.Debug("[BindingGroup] PublishValidationErrors clearing errors for target={Target}", member.Target);
                    Validation.ClearErrors(member.Target, this);
                }
            }
        }

        Log.Debug("[BindingGroup] PublishValidationErrors exited");
    }

    private static List<PathSnapshot> CaptureSnapshots(IBindingExpression member)
    {
        Log.Debug("[BindingGroup] CaptureSnapshots entered for member target={Target}", member.Target);

        var snapshots = new List<PathSnapshot>();
        switch (member.Binding)
        {
            case Binding binding:
                Log.Debug("[BindingGroup] CaptureSnapshots processing Binding case");
                AddSnapshot(member.Target, binding, snapshots);
                break;
            case MultiBinding multiBinding:
                Log.Debug("[BindingGroup] CaptureSnapshots processing MultiBinding case with childBindingCount={ChildCount}", multiBinding.Bindings.Count);
                foreach (var childBinding in multiBinding.Bindings)
                {
                    AddSnapshot(member.Target, childBinding, snapshots);
                }

                break;
            case PriorityBinding priorityBinding:
                Log.Debug("[BindingGroup] CaptureSnapshots processing PriorityBinding case with childBindingCount={ChildCount}", priorityBinding.Bindings.Count);
                foreach (var childBinding in priorityBinding.Bindings)
                {
                    AddSnapshot(member.Target, childBinding, snapshots);
                }

                break;
            default:
                Log.Warning("[BindingGroup] CaptureSnapshots unexpected binding type={BindingType}", member.Binding?.GetType().Name ?? "null");
                break;
        }

        Log.Debug("[BindingGroup] CaptureSnapshots exited with snapshotCount={SnapshotCount}", snapshots.Count);
        return snapshots;
    }

    private static void AddSnapshot(DependencyObject target, Binding binding, List<PathSnapshot> snapshots)
    {
        Log.Debug("[BindingGroup] AddSnapshot entered for target={Target}, path={Path}", target, binding.Path);
        if (string.IsNullOrWhiteSpace(binding.Path))
        {
            Log.Debug("[BindingGroup] AddSnapshot early exit - path is null or whitespace");
            return;
        }

        var source = BindingExpressionUtilities.ResolveSource(target, binding);
        if (source == null)
        {
            Log.Debug("[BindingGroup] AddSnapshot early exit - source resolved to null");
            return;
        }

        var value = BindingExpressionUtilities.ResolvePathValue(source, binding.Path);
        snapshots.Add(new PathSnapshot(source, binding.Path, value));
        Log.Debug("[BindingGroup] AddSnapshot added snapshot for source={Source}, path={Path}", source, binding.Path);
    }

    private static void RestoreSnapshots(List<PathSnapshot> snapshots)
    {
        Log.Debug("[BindingGroup] RestoreSnapshots entered with snapshotCount={SnapshotCount}", snapshots.Count);
        for (var i = snapshots.Count - 1; i >= 0; i--)
        {
            var snapshot = snapshots[i];
            Log.Debug("[BindingGroup] RestoreSnapshots restoring snapshot i={Index}, source={Source}, path={Path}", i, snapshot.Source, snapshot.Path);
            _ = BindingExpressionUtilities.TrySetPathValue(snapshot.Source, snapshot.Path, snapshot.Value);
        }

        Log.Debug("[BindingGroup] RestoreSnapshots exited");
    }

    private sealed record PathSnapshot(object Source, string Path, object? Value);
}
