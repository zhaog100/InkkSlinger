using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class ValidationResult
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ValidationResult>();

    public static readonly ValidationResult ValidResult = new(isValid: true, errorContent: null);

    static ValidationResult()
    {
        Log.Debug("[ValidationResult] Static initialization started");
        Log.Information("[ValidationResult] ValidResult singleton created: IsValid={IsValid}, ErrorContent={ErrorContent}",
            ValidResult.IsValid, ValidResult.ErrorContent);
        Log.Debug("[ValidationResult] Static initialization completed");
    }

    public ValidationResult(bool isValid, object? errorContent)
    {
        Log.Debug("[ValidationResult] Constructor called with isValid={IsValid}, errorContent={ErrorContent}",
            isValid, errorContent);
        IsValid = isValid;
        ErrorContent = errorContent;
        Log.Information("[ValidationResult] ValidationResult created: IsValid={IsValid}, HasErrorContent={HasErrorContent}",
            IsValid, ErrorContent != null);
    }

    public bool IsValid { get; }

    public object? ErrorContent { get; }
}
