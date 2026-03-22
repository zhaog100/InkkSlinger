using InkkSlinger.Logging;

namespace InkkSlinger;

public static class FocusManager
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(FocusManager));

    private static UIElement? _focusedElement;
    private static UIElement? _capturedPointerElement;

    public static UIElement? GetFocusedElement()
    {
        Log.Debug("[FocusManager] GetFocusedElement entry");
        var result = _focusedElement;
        Log.Debug("[FocusManager] GetFocusedElement returning element={Element}", result);
        return result;
    }

    public static void SetFocus(UIElement? element)
    {
        Log.Debug("[FocusManager] SetFocus called with element={Element}", element);
        _focusedElement = element;
        Log.Information("[FocusManager] Focus set to element={Element}", element);
    }

    public static void ClearFocus()
    {
        Log.Debug("[FocusManager] ClearFocus entry");
        Log.Information("[FocusManager] Focus cleared, previous element={PreviousElement}", _focusedElement);
        _focusedElement = null;
    }

    public static UIElement? GetCapturedPointerElement()
    {
        Log.Debug("[FocusManager] GetCapturedPointerElement entry");
        var result = _capturedPointerElement;
        Log.Debug("[FocusManager] GetCapturedPointerElement returning element={Element}", result);
        return result;
    }

    public static void CapturePointer(UIElement? element)
    {
        Log.Debug("[FocusManager] CapturePointer called with element={Element}", element);
        _capturedPointerElement = element;
        Log.Information("[FocusManager] Pointer captured for element={Element}", element);
    }

    public static void ReleasePointer(UIElement? element)
    {
        Log.Debug("[FocusManager] ReleasePointer called with element={Element}", element);
        if (ReferenceEquals(_capturedPointerElement, element))
        {
            Log.Debug("[FocusManager] ReleasePointer reference match found, releasing capture");
            _capturedPointerElement = null;
            Log.Information("[FocusManager] Pointer released for element={Element}", element);
        }
        else
        {
            Log.Debug("[FocusManager] ReleasePointer reference mismatch, no release performed");
        }
    }

    public static void ClearPointerCapture()
    {
        Log.Debug("[FocusManager] ClearPointerCapture entry");
        Log.Information("[FocusManager] Pointer capture cleared, previous element={PreviousElement}", _capturedPointerElement);
        _capturedPointerElement = null;
    }
}
