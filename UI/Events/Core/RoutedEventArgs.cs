using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class RoutedEventArgs : EventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RoutedEventArgs>();

    protected RoutedEventArgs(RoutedEvent routedEvent)
    {
        Log.Debug("[RoutedEventArgs] Constructor called with routedEvent={RoutedEvent}", routedEvent?.Name);
        RoutedEvent = routedEvent;
        Log.Debug("[RoutedEventArgs] Constructor completed, RoutedEvent={RoutedEventName}", routedEvent?.Name);
    }

    public RoutedEvent RoutedEvent { get; }

    public bool Handled
    {
        get
        {
            Log.Debug("[RoutedEventArgs] Handled getter returning {Handled}", _handled);
            return _handled;
        }
        set
        {
            Log.Debug("[RoutedEventArgs] Handled setter changing from {OldHandled} to {NewHandled}", _handled, value);
            _handled = value;
        }
    }

    private bool _handled;

    public UIElement? Source
    {
        get => _source;
        internal set
        {
            Log.Debug("[RoutedEventArgs] Source changing from {OldSource} to {NewSource}", _source?.GetType().Name, value?.GetType().Name);
            _source = value;
        }
    }

    private UIElement? _source;

    public UIElement? OriginalSource
    {
        get => _originalSource;
        internal set
        {
            Log.Debug("[RoutedEventArgs] OriginalSource changing from {OldOriginalSource} to {NewOriginalSource}", _originalSource?.GetType().Name, value?.GetType().Name);
            _originalSource = value;
        }
    }

    private UIElement? _originalSource;
}
