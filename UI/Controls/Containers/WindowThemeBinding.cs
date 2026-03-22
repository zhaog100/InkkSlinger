using System;
using System.Reflection;
using InkkSlinger.Logging;
using Microsoft.Xna.Framework;

namespace InkkSlinger;

internal sealed class WindowThemeBinding : IDisposable
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<WindowThemeBinding>();

    private readonly Window _window;
    private readonly FrameworkElement _root;
    private bool _disposed;

    public WindowThemeBinding(Window window, FrameworkElement root)
    {
        Log.Debug("[WindowThemeBinding] Constructor entry with window={Window}, root={Root}", window, root);
        _window = window ?? throw new ArgumentNullException(nameof(window));
        _root = root ?? throw new ArgumentNullException(nameof(root));
        _window.DependencyPropertyChanged += OnWindowDependencyPropertyChanged;
        ApplyWindowThemeToRoot();
        Log.Information("[WindowThemeBinding] WindowThemeBinding initialized successfully");
    }

    public void Dispose()
    {
        Log.Debug("[WindowThemeBinding] Dispose called");
        if (_disposed)
        {
            Log.Debug("[WindowThemeBinding] Dispose early return - already disposed");
            return;
        }

        _disposed = true;
        Log.Information("[WindowThemeBinding] Disposing - unsubscribing from DependencyPropertyChanged");
        _window.DependencyPropertyChanged -= OnWindowDependencyPropertyChanged;
        Log.Information("[WindowThemeBinding] Dispose completed");
    }

    private void OnWindowDependencyPropertyChanged(object? sender, DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[WindowThemeBinding] OnWindowDependencyPropertyChanged entry with sender={Sender}, args.Property={Property}", sender, args.Property);
        _ = sender;
        if (args.Property == Window.BackgroundProperty ||
            args.Property == Window.ForegroundProperty ||
            args.Property == Window.FontFamilyProperty ||
            args.Property == Window.FontSizeProperty ||
            args.Property == Window.FontWeightProperty ||
            args.Property == Window.FontStyleProperty)
        {
            Log.Information("[WindowThemeBinding] Relevant theme property changed: {Property}, reapplying theme", args.Property);
            ApplyWindowThemeToRoot();
        }
        else
        {
            Log.Debug("[WindowThemeBinding] Irrelevant property changed: {Property}, ignoring", args.Property);
        }
        Log.Debug("[WindowThemeBinding] OnWindowDependencyPropertyChanged exit");
    }

    private void ApplyWindowThemeToRoot()
    {
        Log.Debug("[WindowThemeBinding] ApplyWindowThemeToRoot entry");
        if (_root is Panel panel)
        {
            Log.Debug("[WindowThemeBinding] Root is Panel, setting Background={Background}", _window.Background);
            panel.Background = _window.Background;
        }
        else
        {
            Log.Debug("[WindowThemeBinding] Root is not a Panel, skipping Background assignment");
        }

        Log.Debug("[WindowThemeBinding] Applying foreground to root");
        ApplyForegroundIfSupported(_root, _window.Foreground);

        Log.Debug("[WindowThemeBinding] Applying font properties: FontFamily={FontFamily}, FontSize={FontSize}, FontWeight={FontWeight}, FontStyle={FontStyle}",
            _window.FontFamily, _window.FontSize, _window.FontWeight, _window.FontStyle);
        _root.FontFamily = _window.FontFamily;
        _root.FontSize = _window.FontSize;
        _root.FontWeight = _window.FontWeight;
        _root.FontStyle = _window.FontStyle;
        Log.Information("[WindowThemeBinding] ApplyWindowThemeToRoot completed");
    }

    private static void ApplyForegroundIfSupported(FrameworkElement target, Color value)
    {
        Log.Debug("[WindowThemeBinding] ApplyForegroundIfSupported entry with target={TargetType}, value={Value}", target.GetType().Name, value);
        var property = target.GetType().GetProperty(
            "Foreground",
            BindingFlags.Public | BindingFlags.Instance);
        if (property is { CanWrite: true } &&
            property.PropertyType == typeof(Color))
        {
            Log.Debug("[WindowThemeBinding] Foreground property is writable Color, setting value={Value}", value);
            property.SetValue(target, value);
        }
        else
        {
            Log.Debug("[WindowThemeBinding] Foreground property is not writable Color (type={PropertyType}, canWrite={CanWrite}), skipping",
                property?.PropertyType?.Name, property?.CanWrite);
        }
        Log.Debug("[WindowThemeBinding] ApplyForegroundIfSupported exit");
    }
}
