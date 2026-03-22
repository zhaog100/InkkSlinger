using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class UiApplication
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<UiApplication>();
    private static readonly UiApplication Instance = new();

    static UiApplication()
    {
        Log.Debug("[UiApplication] Static constructor entered");
        Log.Information("[UiApplication] Singleton instance initialized");
        Log.Debug("[UiApplication] Static constructor exiting");
    }

    private UiApplication()
    {
        Log.Debug("[UiApplication] Private constructor called");
    }

    public static UiApplication Current
    {
        get
        {
            Log.Debug("[UiApplication] Current property getter called");
            return Instance;
        }
    }

    public ResourceDictionary Resources { get; } = new();
}