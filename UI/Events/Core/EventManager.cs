using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class EventManager
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(EventManager));

    private static readonly Dictionary<(Type Owner, RoutedEvent RoutedEvent), List<ClassHandlerEntry>> ClassHandlers = new();
    private static readonly Dictionary<(Type ElementType, RoutedEvent RoutedEvent), ClassHandlerEntry[]> ClassHandlerDispatchCache = new();

    public static void RegisterClassHandler<TElement, TArgs>(RoutedEvent routedEvent, Action<TElement, TArgs> handler)
        where TElement : UIElement
        where TArgs : RoutedEventArgs
    {
        Log.Debug("[EventManager] RegisterClassHandler entry: TElement={TElement}, TArgs={TArgs}, routedEvent={RoutedEventName}", typeof(TElement).FullName, typeof(TArgs).FullName, routedEvent.Name);
        RegisterClassHandler(routedEvent, handler, handledEventsToo: false);
        Log.Debug("[EventManager] RegisterClassHandler exit: TElement={TElement}, TArgs={TArgs}, routedEvent={RoutedEventName}", typeof(TElement).FullName, typeof(TArgs).FullName, routedEvent.Name);
    }

    public static void RegisterClassHandler<TElement, TArgs>(
        RoutedEvent routedEvent,
        Action<TElement, TArgs> handler,
        bool handledEventsToo)
        where TElement : UIElement
        where TArgs : RoutedEventArgs
    {
        Log.Debug("[EventManager] RegisterClassHandler with handledEventsToo entry: TElement={TElement}, TArgs={TArgs}, routedEvent={RoutedEventName}, handledEventsToo={HandledEventsToo}", typeof(TElement).FullName, typeof(TArgs).FullName, routedEvent.Name, handledEventsToo);

        var key = (typeof(TElement), routedEvent);
        Log.Debug("[EventManager] RegisterClassHandler: created key with Owner={OwnerType}, RoutedEvent={RoutedEventName}", key.Item1.FullName, key.Item2.Name);

        if (!ClassHandlers.TryGetValue(key, out var handlers))
        {
            Log.Debug("[EventManager] RegisterClassHandler: no existing handlers found, creating new list for key Owner={OwnerType}, RoutedEvent={RoutedEventName}", key.Item1.FullName, key.Item2.Name);
            handlers = new List<ClassHandlerEntry>();
            ClassHandlers[key] = handlers;
        }
        else
        {
            Log.Debug("[EventManager] RegisterClassHandler: existing handlers found, count={HandlerCount}", handlers.Count);
        }

        handlers.Add(new ClassHandlerEntry(
            (element, args) =>
            {
                if (element is TElement typedElement && args is TArgs typedArgs)
                {
                    Log.Debug("[EventManager] ClassHandlerEntry invoke: invoking handler for element={ElementType}, args={ArgsType}", typeof(TElement).FullName, typeof(TArgs).FullName);
                    handler(typedElement, typedArgs);
                }
                else
                {
                    Log.Warning("[EventManager] ClassHandlerEntry invoke: type mismatch - element={ElementActualType}, args={ArgsActualType}, expected TElement={TElement}, TArgs={TArgs}", element?.GetType().FullName, args?.GetType().FullName, typeof(TElement).FullName, typeof(TArgs).FullName);
                }
            },
            handledEventsToo));

        Log.Information("[EventManager] RegisterClassHandler: handler registered, clearing dispatch cache for Owner={OwnerType}, RoutedEvent={RoutedEventName}, handledEventsToo={HandledEventsToo}", key.Item1.FullName, key.Item2.Name, handledEventsToo);
        ClassHandlerDispatchCache.Clear();
        Log.Debug("[EventManager] RegisterClassHandler exit: TElement={TElement}, TArgs={TArgs}, routedEvent={RoutedEventName}, handledEventsToo={HandledEventsToo}", typeof(TElement).FullName, typeof(TArgs).FullName, routedEvent.Name, handledEventsToo);
    }

    internal static void InvokeClassHandlers(UIElement element, RoutedEvent routedEvent, RoutedEventArgs args)
    {
        Log.Debug("[EventManager] InvokeClassHandlers entry: element={ElementType}, routedEvent={RoutedEventName}, args={ArgsType}, args.Handled={ArgsHandled}", element?.GetType().FullName, routedEvent.Name, args?.GetType().FullName, args?.Handled);

        var dispatchHandlers = GetDispatchHandlers(element.GetType(), routedEvent);
        Log.Debug("[EventManager] InvokeClassHandlers: retrieved {HandlerCount} dispatch handlers for element={ElementType}, routedEvent={RoutedEventName}", dispatchHandlers.Length, element.GetType().FullName, routedEvent.Name);

        for (var i = 0; i < dispatchHandlers.Length; i++)
        {
            var handler = dispatchHandlers[i];
            Log.Debug("[EventManager] InvokeClassHandlers loop: index={Index}, handler.HandledEventsToo={HandledEventsToo}", i, handler.HandledEventsToo);

            if (args.Handled && !handler.HandledEventsToo)
            {
                Log.Debug("[EventManager] InvokeClassHandlers: skipping handler at index {Index} because args.Handled={ArgsHandled} and handler.HandledEventsToo={HandledEventsToo}", i, args.Handled, handler.HandledEventsToo);
                continue;
            }

            Log.Debug("[EventManager] InvokeClassHandlers: invoking handler at index {Index}", i);
            handler.Handler(element, args);
        }

        Log.Debug("[EventManager] InvokeClassHandlers exit: element={ElementType}, routedEvent={RoutedEventName}, handlersInvoked={HandlerCount}", element?.GetType().FullName, routedEvent.Name, dispatchHandlers.Length);
    }

    internal static bool HasClassHandlers(Type elementType, RoutedEvent routedEvent)
    {
        Log.Debug("[EventManager] HasClassHandlers entry: elementType={ElementType}, routedEvent={RoutedEventName}", elementType.FullName, routedEvent.Name);

        var dispatchHandlers = GetDispatchHandlers(elementType, routedEvent);
        var hasHandlers = dispatchHandlers.Length > 0;

        Log.Debug("[EventManager] HasClassHandlers exit: elementType={ElementType}, routedEvent={RoutedEventName}, hasHandlers={HasHandlers}, handlerCount={HandlerCount}", elementType.FullName, routedEvent.Name, hasHandlers, dispatchHandlers.Length);

        return hasHandlers;
    }

    internal static int GetClassHandlerCount(Type elementType, RoutedEvent routedEvent)
    {
        Log.Debug("[EventManager] GetClassHandlerCount entry: elementType={ElementType}, routedEvent={RoutedEventName}", elementType.FullName, routedEvent.Name);

        var dispatchHandlers = GetDispatchHandlers(elementType, routedEvent);
        var count = dispatchHandlers.Length;

        Log.Debug("[EventManager] GetClassHandlerCount exit: elementType={ElementType}, routedEvent={RoutedEventName}, count={Count}", elementType.FullName, routedEvent.Name, count);

        return count;
    }

    private static ClassHandlerEntry[] GetDispatchHandlers(Type elementType, RoutedEvent routedEvent)
    {
        Log.Debug("[EventManager] GetDispatchHandlers entry: elementType={ElementType}, routedEvent={RoutedEventName}", elementType.FullName, routedEvent.Name);

        var key = (elementType, routedEvent);
        Log.Debug("[EventManager] GetDispatchHandlers: created key Owner={OwnerType}, RoutedEvent={RoutedEventName}", key.Item1.FullName, key.Item2.Name);

        if (ClassHandlerDispatchCache.TryGetValue(key, out var cached))
        {
            Log.Debug("[EventManager] GetDispatchHandlers: cache hit for key Owner={OwnerType}, RoutedEvent={RoutedEventName}, cachedCount={CachedCount}", key.Item1.FullName, key.Item2.Name, cached.Length);
            return cached;
        }

        Log.Debug("[EventManager] GetDispatchHandlers: cache miss for key Owner={OwnerType}, RoutedEvent={RoutedEventName}, building dispatch handlers", key.Item1.FullName, key.Item2.Name);

        var collected = new List<ClassHandlerEntry>();
        var type = elementType;
        var iterationCount = 0;

        while (type != null && typeof(UIElement).IsAssignableFrom(type))
        {
            iterationCount++;
            Log.Debug("[EventManager] GetDispatchHandlers type loop: iteration={Iteration}, currentType={CurrentType}", iterationCount, type.FullName);

            if (ClassHandlers.TryGetValue((type, routedEvent), out var handlers))
            {
                Log.Debug("[EventManager] GetDispatchHandlers: found {HandlerCount} handlers for type={Type}", handlers.Count, type.FullName);
                collected.AddRange(handlers);
            }
            else
            {
                Log.Debug("[EventManager] GetDispatchHandlers: no handlers found for type={Type}", type.FullName);
            }

            type = type.BaseType;
        }

        Log.Debug("[EventManager] GetDispatchHandlers: type hierarchy traversal complete, iterations={IterationCount}, collectedCount={CollectedCount}", iterationCount, collected.Count);

        var flattened = collected.Count == 0 ? Array.Empty<ClassHandlerEntry>() : collected.ToArray();
        Log.Debug("[EventManager] GetDispatchHandlers: flattened to array with {FlatCount} entries", flattened.Length);

        ClassHandlerDispatchCache[key] = flattened;
        Log.Information("[EventManager] GetDispatchHandlers: cached dispatch handlers for key Owner={OwnerType}, RoutedEvent={RoutedEventName}, flatCount={FlatCount}", key.Item1.FullName, key.Item2.Name, flattened.Length);

        return flattened;
    }

    private readonly struct ClassHandlerEntry
    {
        private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(ClassHandlerEntry));

        public ClassHandlerEntry(Action<UIElement, RoutedEventArgs> handler, bool handledEventsToo)
        {
            Log.Debug("[EventManager+ClassHandlerEntry] Constructor entry: handler={HandlerType}, handledEventsToo={HandledEventsToo}", handler?.GetType().FullName, handledEventsToo);
            Handler = handler;
            HandledEventsToo = handledEventsToo;
            Log.Debug("[EventManager+ClassHandlerEntry] Constructor exit: handledEventsToo={HandledEventsToo}", handledEventsToo);
        }

        public Action<UIElement, RoutedEventArgs> Handler { get; }

        public bool HandledEventsToo { get; }
    }
}
