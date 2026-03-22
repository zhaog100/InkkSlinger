using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public delegate object? UpdateSourceExceptionFilterCallback(object bindingExpression, Exception exception);

internal static partial class UpdateSourceExceptionFilterCallbackLogging
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(UpdateSourceExceptionFilterCallback));

    public static void LogInvocation(object bindingExpression, Exception exception)
    {
        Log.Debug("[UpdateSourceExceptionFilterCallback] Delegate invoked with bindingExpression={BindingExpression}, exception={Exception}", bindingExpression, exception);
    }

    public static void LogResult(object? result)
    {
        Log.Debug("[UpdateSourceExceptionFilterCallback] Delegate returned result={Result}", result);
    }
}
