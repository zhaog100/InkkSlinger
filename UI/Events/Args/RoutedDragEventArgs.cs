using System;
using System.Collections.Concurrent;
using System.IO;
using System.Diagnostics;
using System.Runtime.CompilerServices;
using Serilog;
using Serilog.Events;

using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class DragStartedEventArgs : RoutedEventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DragStartedEventArgs>();

    public DragStartedEventArgs(RoutedEvent routedEvent, float horizontalOffset, float verticalOffset)
        : base(routedEvent)
    {
        Log.Debug("[DragStartedEventArgs] Constructor entry: horizontalOffset={HorizontalOffset}, verticalOffset={VerticalOffset}", horizontalOffset, verticalOffset);
        HorizontalOffset = horizontalOffset;
        VerticalOffset = verticalOffset;
        Log.Debug("[DragStartedEventArgs] Constructor exit: HorizontalOffset={HorizontalOffset}, VerticalOffset={VerticalOffset}", HorizontalOffset, VerticalOffset);
    }

    public float HorizontalOffset { get; }

    public float VerticalOffset { get; }
}

public sealed class DragDeltaEventArgs : RoutedEventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DragDeltaEventArgs>();

    public DragDeltaEventArgs(RoutedEvent routedEvent, float horizontalChange, float verticalChange)
        : base(routedEvent)
    {
        Log.Debug("[DragDeltaEventArgs] Constructor entry: horizontalChange={HorizontalChange}, verticalChange={VerticalChange}", horizontalChange, verticalChange);
        HorizontalChange = horizontalChange;
        VerticalChange = verticalChange;
        Log.Debug("[DragDeltaEventArgs] Constructor exit: HorizontalChange={HorizontalChange}, VerticalChange={VerticalChange}", HorizontalChange, VerticalChange);
    }

    public float HorizontalChange { get; }

    public float VerticalChange { get; }
}

public sealed class DragCompletedEventArgs : RoutedEventArgs
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DragCompletedEventArgs>();

    public DragCompletedEventArgs(RoutedEvent routedEvent, float horizontalChange, float verticalChange, bool canceled)
        : base(routedEvent)
    {
        Log.Debug("[DragCompletedEventArgs] Constructor entry: horizontalChange={HorizontalChange}, verticalChange={VerticalChange}, canceled={Canceled}", horizontalChange, verticalChange, canceled);
        HorizontalChange = horizontalChange;
        VerticalChange = verticalChange;
        Canceled = canceled;
        Log.Debug("[DragCompletedEventArgs] Constructor exit: HorizontalChange={HorizontalChange}, VerticalChange={VerticalChange}, Canceled={Canceled}", HorizontalChange, VerticalChange, Canceled);
    }

    public float HorizontalChange { get; }

    public float VerticalChange { get; }

    public bool Canceled { get; }
}
