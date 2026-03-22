using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class FocusChangedRoutedEventArgs : RoutedEventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<FocusChangedRoutedEventArgs>();

    public FocusChangedRoutedEventArgs(RoutedEvent routedEvent, UIElement? oldFocus, UIElement? newFocus)
        : base(routedEvent)
    {
        Log.Debug("[FocusChangedRoutedEventArgs] Constructor entry: routedEvent={RoutedEvent}, oldFocus={OldFocus}, newFocus={NewFocus}",
            routedEvent, oldFocus, newFocus);
        try
        {
            OldFocus = oldFocus;
            NewFocus = newFocus;
            Log.Debug("[FocusChangedRoutedEventArgs] Constructor exit: OldFocus={OldFocus}, NewFocus={NewFocus}", OldFocus, NewFocus);
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[FocusChangedRoutedEventArgs] Constructor failed");
            throw;
        }
    }

    public UIElement? OldFocus { get; }

    public UIElement? NewFocus { get; }
}
