using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class EventSetter : SetterBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<EventSetter>();

    public EventSetter(string routedEvent, Delegate handler, bool handledEventsToo = false)
    {
        Log.Debug("[EventSetter] Constructor entry: routedEvent={RoutedEvent}, handledEventsToo={HandledEventsToo}", routedEvent, handledEventsToo);

        if (string.IsNullOrWhiteSpace(routedEvent))
        {
            Log.Warning("[EventSetter] ArgumentException: routedEvent is null or whitespace");
            throw new ArgumentException("EventSetter requires a non-empty routed event name.", nameof(routedEvent));
        }

        if (handler == null)
        {
            Log.Warning("[EventSetter] ArgumentNullException: handler is null");
            throw new ArgumentNullException(nameof(handler));
        }

        Handler = handler;
        Event = routedEvent.Trim();
        HandledEventsToo = handledEventsToo;

        Log.Information("[EventSetter] EventSetter created: Event={Event}, HandledEventsToo={HandledEventsToo}", Event, HandledEventsToo);
    }

    public string Event { get; }

    public Delegate Handler { get; }

    public bool HandledEventsToo { get; }
}
