using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed partial class UiRoot
{
    private void ResetUpdatePhaseState()
    {
        Log.Debug("[UiRoot] ResetUpdatePhaseState entered");
        _lastUpdatePhaseOrder.Clear();
        Log.Debug("[UiRoot] _lastUpdatePhaseOrder cleared, Count={Count}", _lastUpdatePhaseOrder.Count);
        LastInputPhaseMs = 0d;
        Log.Debug("[UiRoot] LastInputPhaseMs reset to {Value}", LastInputPhaseMs);
        LastBindingPhaseMs = 0d;
        Log.Debug("[UiRoot] LastBindingPhaseMs reset to {Value}", LastBindingPhaseMs);
        LastLayoutPhaseMs = 0d;
        Log.Debug("[UiRoot] LastLayoutPhaseMs reset to {Value}", LastLayoutPhaseMs);
        LastAnimationPhaseMs = 0d;
        Log.Debug("[UiRoot] LastAnimationPhaseMs reset to {Value}", LastAnimationPhaseMs);
        LastRenderSchedulingPhaseMs = 0d;
        Log.Debug("[UiRoot] LastRenderSchedulingPhaseMs reset to {Value}", LastRenderSchedulingPhaseMs);
        LastDeferredOperationCount = 0;
        Log.Debug("[UiRoot] LastDeferredOperationCount reset to {Value}", LastDeferredOperationCount);
        LayoutPasses = 0;
        Log.Debug("[UiRoot] LayoutPasses reset to {Value}", LayoutPasses);
        _lastFrameUpdateParticipantCount = 0;
        Log.Debug("[UiRoot] _lastFrameUpdateParticipantCount reset to {Value}", _lastFrameUpdateParticipantCount);
        _lastFrameUpdateParticipantRefreshCount = 0;
        Log.Debug("[UiRoot] _lastFrameUpdateParticipantRefreshCount reset to {Value}", _lastFrameUpdateParticipantRefreshCount);
        _lastDirtyRootCountAfterCoalescing = 0;
        Log.Debug("[UiRoot] _lastDirtyRootCountAfterCoalescing reset to {Value}", _lastDirtyRootCountAfterCoalescing);
        _lastRetainedTraversalCount = 0;
        Log.Debug("[UiRoot] _lastRetainedTraversalCount reset to {Value}", _lastRetainedTraversalCount);
        _lastDirtyRegionTraversalCount = 0;
        Log.Debug("[UiRoot] _lastDirtyRegionTraversalCount reset to {Value}", _lastDirtyRegionTraversalCount);
        _lastAncestorMetadataRefreshNodeCount = 0;
        Log.Debug("[UiRoot] _lastAncestorMetadataRefreshNodeCount reset to {Value}", _lastAncestorMetadataRefreshNodeCount);
        _lastMenuScopeBuildCount = 0;
        Log.Debug("[UiRoot] _lastMenuScopeBuildCount reset to {Value}", _lastMenuScopeBuildCount);
        _lastOverlayRegistryScanCount = 0;
        Log.Debug("[UiRoot] _lastOverlayRegistryScanCount reset to {Value}", _lastOverlayRegistryScanCount);
        _lastOverlayRegistryHitCount = 0;
        Log.Debug("[UiRoot] _lastOverlayRegistryHitCount reset to {Value}", _lastOverlayRegistryHitCount);
        Log.Debug("[UiRoot] ResetUpdatePhaseState exiting");
    }

    private double ExecuteUpdatePhase(UiUpdatePhase phase, Action action)
    {
        Log.Debug("[UiRoot] ExecuteUpdatePhase entered with phase={Phase}", phase);
        var phaseStart = Stopwatch.GetTimestamp();
        _lastUpdatePhaseOrder.Add(phase);
        Log.Debug("[UiRoot] Added phase {Phase} to _lastUpdatePhaseOrder, new Count={Count}", phase, _lastUpdatePhaseOrder.Count);
        action();
        var elapsedMs = Stopwatch.GetElapsedTime(phaseStart).TotalMilliseconds;
        Log.Debug("[UiRoot] ExecuteUpdatePhase action completed in {ElapsedMs}ms, phase={Phase}", elapsedMs, phase);
        Log.Debug("[UiRoot] ExecuteUpdatePhase exiting with result={Result}ms", elapsedMs);
        return elapsedMs;
    }

    private void RunBindingAndDeferredPhase()
    {
        Log.Debug("[UiRoot] RunBindingAndDeferredPhase entered");
        LastDeferredOperationCount = Dispatcher.DrainDeferredOperations();
        Log.Debug("[UiRoot] RunBindingAndDeferredPhase exiting, LastDeferredOperationCount={Count}", LastDeferredOperationCount);
    }

    private void RunLayoutPhase(Viewport viewport)
    {
        Log.Debug("[UiRoot] RunLayoutPhase entered with viewport=Width:{Width},Height:{Height}", viewport.Width, viewport.Height);
        if (_layoutRoot == null)
        {
            Log.Debug("[UiRoot] RunLayoutPhase: _layoutRoot is null, incrementing LayoutSkippedFrameCount and returning early");
            LayoutSkippedFrameCount++;
            Log.Debug("[UiRoot] RunLayoutPhase early exit: LayoutSkippedFrameCount={Count}", LayoutSkippedFrameCount);
            return;
        }

        var viewportChanged = !_hasLastLayoutViewport || !AreViewportsEqual(_lastLayoutViewport, viewport);
        Log.Debug("[UiRoot] RunLayoutPhase: viewportChanged={ViewportChanged}, _hasLastLayoutViewport={HasLast}", viewportChanged, _hasLastLayoutViewport);
        if (viewportChanged)
        {
            Log.Debug("[UiRoot] RunLayoutPhase: viewport changed, updating viewport state");
            _lastLayoutViewport = viewport;
            _hasLastLayoutViewport = true;
            _hasMeasureInvalidation = true;
            _hasArrangeInvalidation = true;
            _mustDrawNextFrame = true;
            Log.Debug("[UiRoot] RunLayoutPhase: set _hasLastLayoutViewport=true, _hasMeasureInvalidation=true, _hasArrangeInvalidation=true, _mustDrawNextFrame=true");
        }

        var shouldRunLayout = !_hasCompletedInitialLayout ||
                              viewportChanged ||
                              _hasMeasureInvalidation ||
                              _hasArrangeInvalidation ||
                              _layoutRoot.NeedsMeasure ||
                              _layoutRoot.NeedsArrange;
        Log.Debug("[UiRoot] RunLayoutPhase: shouldRunLayout={ShouldRun}, _hasCompletedInitialLayout={HasInitial}, viewportChanged={Changed}, _hasMeasureInvalidation={Measure}, _hasArrangeInvalidation={Arrange}, _layoutRoot.NeedsMeasure={NeedsMeasure}, _layoutRoot.NeedsArrange={NeedsArrange}",
            shouldRunLayout, _hasCompletedInitialLayout, viewportChanged, _hasMeasureInvalidation, _hasArrangeInvalidation, _layoutRoot.NeedsMeasure, _layoutRoot.NeedsArrange);
        if (!shouldRunLayout)
        {
            Log.Debug("[UiRoot] RunLayoutPhase: layout not needed, incrementing LayoutSkippedFrameCount and returning early");
            LayoutSkippedFrameCount++;
            Log.Debug("[UiRoot] RunLayoutPhase early exit: LayoutSkippedFrameCount={Count}", LayoutSkippedFrameCount);
            return;
        }

        Log.Debug("[UiRoot] RunLayoutPhase: running Measure and Arrange");
        var measureStart = Stopwatch.GetTimestamp();
        _layoutRoot.Measure(new Vector2(viewport.Width, viewport.Height));
        var arrangeStart = Stopwatch.GetTimestamp();
        _layoutRoot.Arrange(new LayoutRect(0f, 0f, viewport.Width, viewport.Height));
        LayoutPasses = 1;
        _layoutGeneration++;
        Log.Debug("[UiRoot] RunLayoutPhase: Measure and Arrange completed, LayoutPasses={LayoutPasses}, _layoutGeneration={Generation}", LayoutPasses, _layoutGeneration);
        RefreshPointerTargetsAfterLayoutMutation();
        _hasCompletedInitialLayout = true;
        LayoutExecutedFrameCount++;
        Log.Debug("[UiRoot] RunLayoutPhase: set _hasCompletedInitialLayout=true, LayoutExecutedFrameCount={Count}", LayoutExecutedFrameCount);
        Log.Debug("[UiRoot] RunLayoutPhase exiting");
    }

    private static void RunAnimationPhase(GameTime gameTime)
    {
        Log.Debug("[UiRoot] RunAnimationPhase entered with gameTime=TotalGameTime:{TotalGameTime}", gameTime.TotalGameTime);
        AnimationManager.Current.Update(gameTime);
        Log.Debug("[UiRoot] RunAnimationPhase exiting");
    }

    private void RunRenderSchedulingPhase(Viewport viewport)
    {
        Log.Debug("[UiRoot] RunRenderSchedulingPhase entered with viewport=Width:{Width},Height:{Height}", viewport.Width, viewport.Height);
        SyncDirtyRegionViewport(viewport);
        Log.Debug("[UiRoot] RunRenderSchedulingPhase: SyncDirtyRegionViewport completed");
        if (!UseRetainedRenderList)
        {
            Log.Debug("[UiRoot] RunRenderSchedulingPhase early exit: UseRetainedRenderList={UseRetained}", UseRetainedRenderList);
            return;
        }

        Log.Debug("[UiRoot] RunRenderSchedulingPhase: UseRetainedRenderList=true, proceeding with retained render list sync");
        EnsureVisualIndexCurrent();
        Log.Debug("[UiRoot] RunRenderSchedulingPhase: EnsureVisualIndexCurrent completed");
        SynchronizeRetainedRenderList();
        Log.Debug("[UiRoot] RunRenderSchedulingPhase: SynchronizeRetainedRenderList completed");
        Log.Debug("[UiRoot] RunRenderSchedulingPhase exiting");
    }
}
