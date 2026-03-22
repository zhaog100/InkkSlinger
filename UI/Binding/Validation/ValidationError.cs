using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class ValidationError
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ValidationError>();

    public ValidationError(ValidationRule? ruleInError, object? bindingInError, object? errorContent)
    {
        Log.Debug("[ValidationError] Constructor entry: ruleInError={RuleInError}, bindingInError={BindingInError}, errorContent={ErrorContent}",
            ruleInError, bindingInError, errorContent);

        RuleInError = ruleInError;
        BindingInError = bindingInError;
        ErrorContent = errorContent;

        Log.Information("[ValidationError] ValidationError created: RuleInError={RuleInError}, BindingInError={BindingInError}, ErrorContent={ErrorContent}",
            ruleInError, bindingInError, errorContent);
    }

    public ValidationRule? RuleInError { get; }

    public object? BindingInError { get; }

    public object? ErrorContent { get; }
}
