using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class Validation
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(Validation));

    public static readonly DependencyProperty HasErrorProperty =
        DependencyProperty.RegisterAttached(
            "HasError",
            typeof(bool),
            typeof(Validation),
            new FrameworkPropertyMetadata(false));

    public static readonly DependencyProperty ErrorsProperty =
        DependencyProperty.RegisterAttached(
            "Errors",
            typeof(List<ValidationError>),
            typeof(Validation),
            new FrameworkPropertyMetadata(null));

    private static readonly DependencyProperty ErrorsByOwnerProperty =
        DependencyProperty.RegisterAttached(
            "ErrorsByOwner",
            typeof(Dictionary<object, List<ValidationError>>),
            typeof(Validation),
            new FrameworkPropertyMetadata(null));

    public static bool GetHasError(DependencyObject dependencyObject)
    {
        Log.Debug("[Validation] GetHasError called for dependencyObject={DependencyObject}", dependencyObject);
        var result = dependencyObject.GetValue<bool>(HasErrorProperty);
        Log.Debug("[Validation] GetHasError returning {HasError} for dependencyObject={DependencyObject}", result, dependencyObject);
        return result;
    }

    public static IReadOnlyList<ValidationError> GetErrors(DependencyObject dependencyObject)
    {
        Log.Debug("[Validation] GetErrors called for dependencyObject={DependencyObject}", dependencyObject);

        if (dependencyObject.GetValue(ErrorsProperty) is List<ValidationError> errors)
        {
            Log.Debug("[Validation] GetErrors found {ErrorCount} errors for dependencyObject={DependencyObject}", errors.Count, dependencyObject);
            return errors.AsReadOnly();
        }

        Log.Debug("[Validation] GetErrors returning empty list for dependencyObject={DependencyObject}", dependencyObject);
        return [];
    }

    internal static void SetErrors(DependencyObject dependencyObject, object owner, List<ValidationError> errors)
    {
        Log.Debug("[Validation] SetErrors called for dependencyObject={DependencyObject}, owner={Owner}, errorCount={ErrorCount}", dependencyObject, owner, errors.Count);

        var errorsByOwner = GetOrCreateErrorsByOwner(dependencyObject);
        Log.Debug("[Validation] SetErrors errorsByOwner retrieved/created with {OwnerCount} owners", errorsByOwner.Count);

        errorsByOwner[owner] = new List<ValidationError>(errors);
        Log.Debug("[Validation] SetErrors added owner={Owner} with {ErrorCount} errors, total owners={OwnerCount}", owner, errors.Count, errorsByOwner.Count);

        PublishAggregateErrors(dependencyObject, errorsByOwner);
        Log.Information("[Validation] SetErrors completed for dependencyObject={DependencyObject}, owner={Owner}", dependencyObject, owner);
    }

    internal static void ClearErrors(DependencyObject dependencyObject, object owner)
    {
        Log.Debug("[Validation] ClearErrors called for dependencyObject={DependencyObject}, owner={Owner}", dependencyObject, owner);

        if (dependencyObject.GetValue(ErrorsByOwnerProperty) is not Dictionary<object, List<ValidationError>> errorsByOwner)
        {
            Log.Debug("[Validation] ClearErrors early return - no errorsByOwner dictionary exists");
            return;
        }

        Log.Debug("[Validation] ClearErrors found errorsByOwner with {OwnerCount} owners", errorsByOwner.Count);

        var removed = errorsByOwner.Remove(owner);
        Log.Debug("[Validation] ClearErrors remove result={Removed} for owner={Owner}", removed, owner);

        PublishAggregateErrors(dependencyObject, errorsByOwner);
        Log.Information("[Validation] ClearErrors completed for dependencyObject={DependencyObject}, owner={Owner}", dependencyObject, owner);
    }

    private static Dictionary<object, List<ValidationError>> GetOrCreateErrorsByOwner(DependencyObject dependencyObject)
    {
        Log.Debug("[Validation] GetOrCreateErrorsByOwner called for dependencyObject={DependencyObject}", dependencyObject);

        if (dependencyObject.GetValue(ErrorsByOwnerProperty) is Dictionary<object, List<ValidationError>> errorsByOwner)
        {
            Log.Debug("[Validation] GetOrCreateErrorsByOwner returning existing dictionary with {OwnerCount} owners", errorsByOwner.Count);
            return errorsByOwner;
        }

        Log.Debug("[Validation] GetOrCreateErrorsByOwner creating new dictionary");
        errorsByOwner = new Dictionary<object, List<ValidationError>>();
        dependencyObject.SetValue(ErrorsByOwnerProperty, errorsByOwner);
        Log.Information("[Validation] GetOrCreateErrorsByOwner created and set new errorsByOwner dictionary");
        return errorsByOwner;
    }

    private static void PublishAggregateErrors(
        DependencyObject dependencyObject,
        Dictionary<object, List<ValidationError>> errorsByOwner)
    {
        Log.Debug("[Validation] PublishAggregateErrors called for dependencyObject={DependencyObject}, ownerCount={OwnerCount}", dependencyObject, errorsByOwner.Count);

        var aggregatedErrors = new List<ValidationError>();
        Log.Debug("[Validation] PublishAggregateErrors created empty aggregatedErrors list");

        foreach (var pair in errorsByOwner)
        {
            Log.Debug("[Validation] PublishAggregateErrors iterating owner={Owner}, errorCount={ErrorCount}", pair.Key, pair.Value.Count);
            aggregatedErrors.AddRange(pair.Value);
        }

        Log.Debug("[Validation] PublishAggregateErrors aggregated {TotalErrorCount} total errors from {OwnerCount} owners", aggregatedErrors.Count, errorsByOwner.Count);

        var hasError = aggregatedErrors.Count > 0;
        Log.Debug("[Validation] PublishAggregateErrors setting HasError={HasError}", hasError);
        dependencyObject.SetValue(HasErrorProperty, hasError);

        Log.Debug("[Validation] PublishAggregateErrors setting Errors with {ErrorCount} errors", aggregatedErrors.Count);
        dependencyObject.SetValue(ErrorsProperty, aggregatedErrors);

        Log.Information("[Validation] PublishAggregateErrors completed with {ErrorCount} errors, HasError={HasError}", aggregatedErrors.Count, hasError);
    }
}
