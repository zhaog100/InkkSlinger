using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public interface IBindingExpression : IDisposable
{
    DependencyObject Target { get; }

    DependencyProperty TargetProperty { get; }

    BindingBase Binding { get; }

    void UpdateTarget();

    void UpdateSource();

    void OnTargetTreeChanged();

    bool TryValidateForBindingGroup(List<ValidationError> errors);

    bool TryUpdateSourceForBindingGroup(List<ValidationError> errors);
}

/// <summary>
/// Instrumentation logger for IBindingExpression interface implementations.
/// Note: Actual logging calls should be placed in implementing classes,
/// not in the interface itself. This nested class provides a logger for
/// use by implementations of IBindingExpression.
/// </summary>
internal static class IBindingExpressionLogger
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(IBindingExpressionLogger));

    public static void LogUpdateTarget(string targetName, string targetPropertyName)
    {
        Log.Debug("[IBindingExpression] UpdateTarget called - Target={TargetName}, TargetProperty={TargetPropertyName}",
            targetName, targetPropertyName);
    }

    public static void LogUpdateSource(string targetName, string targetPropertyName)
    {
        Log.Debug("[IBindingExpression] UpdateSource called - Target={TargetName}, TargetProperty={TargetPropertyName}",
            targetName, targetPropertyName);
    }

    public static void LogTargetTreeChanged(string targetName)
    {
        Log.Information("[IBindingExpression] Target tree changed - Target={TargetName}", targetName);
    }

    public static void LogValidateForBindingGroup(string targetName, int errorCount)
    {
        Log.Debug("[IBindingExpression] TryValidateForBindingGroup called - Target={TargetName}, ErrorCount={ErrorCount}",
            targetName, errorCount);
    }

    public static void LogValidateForBindingGroupResult(string targetName, bool isValid)
    {
        Log.Debug("[IBindingExpression] TryValidateForBindingGroup result - Target={TargetName}, IsValid={IsValid}",
            targetName, isValid);
    }

    public static void LogUpdateSourceForBindingGroup(string targetName, int errorCount)
    {
        Log.Debug("[IBindingExpression] TryUpdateSourceForBindingGroup called - Target={TargetName}, ErrorCount={ErrorCount}",
            targetName, errorCount);
    }

    public static void LogUpdateSourceForBindingGroupResult(string targetName, bool updated)
    {
        Log.Debug("[IBindingExpression] TryUpdateSourceForBindingGroup result - Target={TargetName}, Updated={Updated}",
            targetName, updated);
    }

    public static void LogDispose(string targetName)
    {
        Log.Information("[IBindingExpression] Disposing IBindingExpression - Target={TargetName}", targetName);
    }

    public static void LogError(string message, Exception? exception = null)
    {
        if (exception != null)
            Log.Error(exception, "[IBindingExpression] {Message}", message);
        else
            Log.Error("[IBindingExpression] {Message}", message);
    }

    public static void LogWarning(string message)
    {
        Log.Warning("[IBindingExpression] {Message}", message);
    }
}
