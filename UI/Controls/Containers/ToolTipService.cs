using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class ToolTipService
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(ToolTipService));

    public const int DefaultInitialShowDelayMs = 500;
    public const int DefaultBetweenShowDelayMs = 100;
    public const int DefaultShowDurationMs = 5000;

    public static readonly DependencyProperty ToolTipProperty =
        DependencyProperty.RegisterAttached(
            "ToolTip",
            typeof(object),
            typeof(ToolTipService),
            new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.RegisterAttached(
            "IsEnabled",
            typeof(bool),
            typeof(ToolTipService),
            new FrameworkPropertyMetadata(true));

    public static readonly DependencyProperty InitialShowDelayProperty =
        DependencyProperty.RegisterAttached(
            "InitialShowDelay",
            typeof(int),
            typeof(ToolTipService),
            new FrameworkPropertyMetadata(
                DefaultInitialShowDelayMs,
                coerceValueCallback: static (_, value) => value is int delay && delay >= 0
                    ? delay
                    : DefaultInitialShowDelayMs));

    public static readonly DependencyProperty BetweenShowDelayProperty =
        DependencyProperty.RegisterAttached(
            "BetweenShowDelay",
            typeof(int),
            typeof(ToolTipService),
            new FrameworkPropertyMetadata(
                DefaultBetweenShowDelayMs,
                coerceValueCallback: static (_, value) => value is int delay && delay >= 0
                    ? delay
                    : DefaultBetweenShowDelayMs));

    public static readonly DependencyProperty ShowDurationProperty =
        DependencyProperty.RegisterAttached(
            "ShowDuration",
            typeof(int),
            typeof(ToolTipService),
            new FrameworkPropertyMetadata(
                DefaultShowDurationMs,
                coerceValueCallback: static (_, value) => value is int duration && duration > 0
                    ? duration
                    : DefaultShowDurationMs));

    public static object? GetToolTip(UIElement element)
    {
        Log.Debug("[ToolTipService] GetToolTip called for element={Element}", element);
        var result = element.GetValue<object>(ToolTipProperty);
        Log.Debug("[ToolTipService] GetToolTip returning value={Value}", result);
        return result;
    }

    public static void SetToolTip(UIElement element, object? value)
    {
        Log.Debug("[ToolTipService] SetToolTip called for element={Element} with value={Value}", element, value);
        element.SetValue(ToolTipProperty, value);
        Log.Debug("[ToolTipService] SetToolTip completed for element={Element}", element);
    }

    public static bool GetIsEnabled(UIElement element)
    {
        Log.Debug("[ToolTipService] GetIsEnabled called for element={Element}", element);
        var result = element.GetValue<bool>(IsEnabledProperty);
        Log.Debug("[ToolTipService] GetIsEnabled returning value={Value}", result);
        return result;
    }

    public static void SetIsEnabled(UIElement element, bool value)
    {
        Log.Debug("[ToolTipService] SetIsEnabled called for element={Element} with value={Value}", element, value);
        element.SetValue(IsEnabledProperty, value);
        Log.Debug("[ToolTipService] SetIsEnabled completed for element={Element}", element);
    }

    public static int GetInitialShowDelay(UIElement element)
    {
        Log.Debug("[ToolTipService] GetInitialShowDelay called for element={Element}", element);
        var result = element.GetValue<int>(InitialShowDelayProperty);
        Log.Debug("[ToolTipService] GetInitialShowDelay returning value={Value}", result);
        return result;
    }

    public static void SetInitialShowDelay(UIElement element, int value)
    {
        Log.Debug("[ToolTipService] SetInitialShowDelay called for element={Element} with value={Value}", element, value);
        if (value < 0)
        {
            Log.Warning("[ToolTipService] SetInitialShowDelay clamped negative value={Value} to DefaultInitialShowDelayMs={Default}", value, DefaultInitialShowDelayMs);
            value = DefaultInitialShowDelayMs;
        }
        element.SetValue(InitialShowDelayProperty, value);
        Log.Debug("[ToolTipService] SetInitialShowDelay completed for element={Element}", element);
    }

    public static int GetBetweenShowDelay(UIElement element)
    {
        Log.Debug("[ToolTipService] GetBetweenShowDelay called for element={Element}", element);
        var result = element.GetValue<int>(BetweenShowDelayProperty);
        Log.Debug("[ToolTipService] GetBetweenShowDelay returning value={Value}", result);
        return result;
    }

    public static void SetBetweenShowDelay(UIElement element, int value)
    {
        Log.Debug("[ToolTipService] SetBetweenShowDelay called for element={Element} with value={Value}", element, value);
        if (value < 0)
        {
            Log.Warning("[ToolTipService] SetBetweenShowDelay clamped negative value={Value} to DefaultBetweenShowDelayMs={Default}", value, DefaultBetweenShowDelayMs);
            value = DefaultBetweenShowDelayMs;
        }
        element.SetValue(BetweenShowDelayProperty, value);
        Log.Debug("[ToolTipService] SetBetweenShowDelay completed for element={Element}", element);
    }

    public static int GetShowDuration(UIElement element)
    {
        Log.Debug("[ToolTipService] GetShowDuration called for element={Element}", element);
        var result = element.GetValue<int>(ShowDurationProperty);
        Log.Debug("[ToolTipService] GetShowDuration returning value={Value}", result);
        return result;
    }

    public static void SetShowDuration(UIElement element, int value)
    {
        Log.Debug("[ToolTipService] SetShowDuration called for element={Element} with value={Value}", element, value);
        if (value <= 0)
        {
            Log.Warning("[ToolTipService] SetShowDuration clamped non-positive value={Value} to DefaultShowDurationMs={Default}", value, DefaultShowDurationMs);
            value = DefaultShowDurationMs;
        }
        element.SetValue(ShowDurationProperty, value);
        Log.Debug("[ToolTipService] SetShowDuration completed for element={Element}", element);
    }
}
