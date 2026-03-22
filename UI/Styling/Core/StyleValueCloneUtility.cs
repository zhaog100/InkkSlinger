using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class StyleValueCloneUtility
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(StyleValueCloneUtility));

    public static object? CloneForAssignment(object? value)
    {
        Log.Debug("[StyleValueCloneUtility] CloneForAssignment called with value={Value}, valueType={ValueType}", value, value?.GetType().Name ?? "null");

        var result = value switch
        {
            null => null,
            Freezable freezable => freezable.IsFrozen ? freezable : freezable.Clone(),
            _ => value
        };

        Log.Debug("[StyleValueCloneUtility] CloneForAssignment returning result={Result}, resultType={ResultType}", result, result?.GetType().Name ?? "null");
        return result;
    }
}
