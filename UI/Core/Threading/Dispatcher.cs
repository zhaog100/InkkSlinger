using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static class Dispatcher
{
    private const int DefaultDrainLimit = 4096;
    private static readonly object DeferredLock = new();
    private static readonly Queue<Action> DeferredOperations = new();
    private static int? _uiThreadId;
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(Dispatcher));

    public static void InitializeForCurrentThread()
    {
        var threadId = Environment.CurrentManagedThreadId;
        Log.Debug("[Dispatcher] InitializeForCurrentThread called from threadId={ThreadId}", threadId);
        if (_uiThreadId == null)
        {
            _uiThreadId = threadId;
            Log.Information("[Dispatcher] UI thread initialized with threadId={ThreadId}", threadId);
            return;
        }

        if (_uiThreadId != threadId)
        {
            Log.Error("[Dispatcher] Cross-thread initialization attempted. Existing threadId={ExistingThreadId}, attempted threadId={AttemptedThreadId}", _uiThreadId.Value, threadId);
            throw new InvalidOperationException("UI dispatcher is already bound to a different thread.");
        }

        Log.Debug("[Dispatcher] InitializeForCurrentThread called again from same threadId={ThreadId}, no-op", threadId);
    }

    public static bool CheckAccess()
    {
        Log.Debug("[Dispatcher] CheckAccess called from threadId={ThreadId}", Environment.CurrentManagedThreadId);
        EnsureInitialized();
        var isAccess = _uiThreadId == Environment.CurrentManagedThreadId;
        Log.Debug("[Dispatcher] CheckAccess result: {IsAccess} for threadId={ThreadId}", isAccess, Environment.CurrentManagedThreadId);
        return isAccess;
    }

    public static void VerifyAccess()
    {
        Log.Debug("[Dispatcher] VerifyAccess called from threadId={ThreadId}", Environment.CurrentManagedThreadId);
        if (!CheckAccess())
        {
            Log.Error("[Dispatcher] Cross-thread UI access denied from threadId={ThreadId}, expected threadId={ExpectedThreadId}", Environment.CurrentManagedThreadId, _uiThreadId);
            throw new InvalidOperationException("Cross-thread UI access is not allowed.");
        }

        Log.Debug("[Dispatcher] VerifyAccess passed for threadId={ThreadId}", Environment.CurrentManagedThreadId);
    }

    public static int PendingDeferredOperationCount
    {
        get
        {
            Log.Debug("[Dispatcher] PendingDeferredOperationCount getter accessed from threadId={ThreadId}", Environment.CurrentManagedThreadId);
            lock (DeferredLock)
            {
                var count = DeferredOperations.Count;
                Log.Debug("[Dispatcher] PendingDeferredOperationCount returned count={Count}", count);
                return count;
            }
        }
    }

    public static void EnqueueDeferred(Action operation)
    {
        Log.Debug("[Dispatcher] EnqueueDeferred called with operation={OperationNotNull}", operation != null);
        if (operation == null)
        {
            Log.Warning("[Dispatcher] EnqueueDeferred received null operation, throwing ArgumentNullException");
            throw new ArgumentNullException(nameof(operation));
        }

        lock (DeferredLock)
        {
            var countBefore = DeferredOperations.Count;
            DeferredOperations.Enqueue(operation);
            var countAfter = DeferredOperations.Count;
            Log.Information("[Dispatcher] Enqueued deferred operation, countBefore={CountBefore}, countAfter={CountAfter}", countBefore, countAfter);
        }
    }

    internal static int DrainDeferredOperations(int maxOperations = DefaultDrainLimit)
    {
        Log.Debug("[Dispatcher] DrainDeferredOperations called with maxOperations={MaxOperations} from threadId={ThreadId}", maxOperations, Environment.CurrentManagedThreadId);
        VerifyAccess();
        if (maxOperations <= 0)
        {
            Log.Debug("[Dispatcher] DrainDeferredOperations early return: maxOperations={MaxOperations} <= 0", maxOperations);
            return 0;
        }

        var executed = 0;
        while (executed < maxOperations)
        {
            Action? operation;
            lock (DeferredLock)
            {
                if (DeferredOperations.Count == 0)
                {
                    Log.Debug("[Dispatcher] DrainDeferredOperations loop exit: no more operations. Executed={Executed}", executed);
                    break;
                }

                operation = DeferredOperations.Dequeue();
                Log.Debug("[Dispatcher] Dequeued operation, remainingCount={RemainingCount}", DeferredOperations.Count);
            }

            if (operation != null)
            {
                Log.Debug("[Dispatcher] Executing deferred operation {OperationIndex} of {MaxOperations}", executed + 1, maxOperations);
                operation();
                Log.Debug("[Dispatcher] Executed deferred operation {OperationIndex}", executed + 1);
            }
            executed++;
        }

        Log.Information("[Dispatcher] DrainDeferredOperations completed. Executed={Executed}, maxOperations={MaxOperations}", executed, maxOperations);
        return executed;
    }

    public static void ResetForTests()
    {
        Log.Debug("[Dispatcher] ResetForTests called from threadId={ThreadId}", Environment.CurrentManagedThreadId);
        _uiThreadId = null;
        Log.Debug("[Dispatcher] ResetForTests: _uiThreadId set to null");
        lock (DeferredLock)
        {
            var countBefore = DeferredOperations.Count;
            DeferredOperations.Clear();
            Log.Information("[Dispatcher] ResetForTests: cleared {Count} deferred operations", countBefore);
        }
    }

    private static void EnsureInitialized()
    {
        Log.Debug("[Dispatcher] EnsureInitialized called, current _uiThreadId={UiThreadId}", _uiThreadId);
        _uiThreadId ??= Environment.CurrentManagedThreadId;
        Log.Debug("[Dispatcher] EnsureInitialized: _uiThreadId now={UiThreadId}", _uiThreadId);
    }
}
