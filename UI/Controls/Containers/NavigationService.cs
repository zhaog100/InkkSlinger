using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class NavigationService
{
    private readonly Frame _owner;
    private static readonly Serilog.ILogger Log = Logger.GetFor<NavigationService>();

    internal NavigationService(Frame owner)
    {
        Log.Debug("[NavigationService] Constructor entry with owner={OwnerIsNull}", owner == null);
        _owner = owner ?? throw new ArgumentNullException(nameof(owner));
        Log.Information("[NavigationService] NavigationService initialized for Frame");
    }

    public bool CanGoBack
    {
        get
        {
            var canGoBack = _owner.CanGoBack;
            Log.Debug("[NavigationService] CanGoBack accessed, result={CanGoBack}", canGoBack);
            return canGoBack;
        }
    }

    public bool CanGoForward
    {
        get
        {
            var canGoForward = _owner.CanGoForward;
            Log.Debug("[NavigationService] CanGoForward accessed, result={CanGoForward}", canGoForward);
            return canGoForward;
        }
    }

    public bool Navigate(object content)
    {
        Log.Debug("[NavigationService] Navigate called with content={ContentType}", content?.GetType()?.Name ?? "null");
        var result = _owner.Navigate(content);
        Log.Information("[NavigationService] Navigate result={Result}, content={ContentType}", result, content?.GetType()?.Name ?? "null");
        return result;
    }

    public void GoBack()
    {
        Log.Debug("[NavigationService] GoBack called");
        if (!_owner.CanGoBack)
        {
            Log.Warning("[NavigationService] GoBack called but CanGoBack is false");
            return;
        }
        _owner.GoBack();
        Log.Information("[NavigationService] GoBack completed");
    }

    public void GoForward()
    {
        Log.Debug("[NavigationService] GoForward called");
        if (!_owner.CanGoForward)
        {
            Log.Warning("[NavigationService] GoForward called but CanGoForward is false");
            return;
        }
        _owner.GoForward();
        Log.Information("[NavigationService] GoForward completed");
    }
}
