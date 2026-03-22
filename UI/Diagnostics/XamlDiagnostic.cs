using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed record XamlDiagnostic(
    XamlDiagnosticCode Code,
    string Message,
    string? ElementName,
    string? PropertyName,
    int? Line,
    int? Position,
    string? Hint)
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<XamlDiagnostic>();

    public string Format()
    {
        Log.Debug("[XamlDiagnostic] Format called for element={ElementName} property={PropertyName}",
            ElementName, PropertyName);
        var result = $"[{Code}] {Message}";
        if (!string.IsNullOrEmpty(ElementName))
            result += $" (Element: {ElementName})";
        if (!string.IsNullOrEmpty(PropertyName))
            result += $" (Property: {PropertyName})";
        if (Line.HasValue)
            result += $" (Line: {Line}, Position: {Position})";
        if (!string.IsNullOrEmpty(Hint))
            result += $" Hint: {Hint}";
        Log.Debug("[XamlDiagnostic] Format result={Result}", result);
        return result;
    }

    public override string ToString()
    {
        Log.Debug("[XamlDiagnostic] ToString called");
        var result = $"[{Code}] {Message}";
        if (!string.IsNullOrEmpty(ElementName))
            result += $" (Element: {ElementName})";
        Log.Information("[XamlDiagnostic] ToString returning result={Result}", result);
        return result;
    }

}
