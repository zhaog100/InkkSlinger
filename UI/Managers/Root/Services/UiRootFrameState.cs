using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed partial class UiRoot
{
    public bool ShouldDrawThisFrame(GameTime gameTime, Viewport viewport, GraphicsDevice? graphicsDevice = null)
    {
        Log.Debug("[UiRoot] ShouldDrawThisFrame entered with gameTime={GameTime}, viewport={Viewport}, graphicsDevice={GraphicsDevice}", gameTime.TotalGameTime, viewport, graphicsDevice != null);
        _ = gameTime;
        var reasons = UiRedrawReason.None;

        if (!_hasLastScheduledViewport ||
            _lastScheduledViewport.Width != viewport.Width ||
            _lastScheduledViewport.Height != viewport.Height ||
            _lastScheduledViewport.X != viewport.X ||
            _lastScheduledViewport.Y != viewport.Y)
        {
            Log.Debug("[UiRoot] Viewport changed: lastScheduledViewport={LastViewport}, newViewport={NewViewport}", _lastScheduledViewport, viewport);
            reasons |= UiRedrawReason.Resize;
            _lastScheduledViewport = viewport;
            _hasLastScheduledViewport = true;
        }

        if (!ReferenceEquals(_lastGraphicsDevice, graphicsDevice))
        {
            Log.Debug("[UiRoot] GraphicsDevice changed: lastDevice={LastDevice}, newDevice={NewDevice}", _lastGraphicsDevice != null, graphicsDevice != null);
            if (_lastGraphicsDevice != null)
            {
                Log.Debug("[UiRoot] Releasing device resources for previous graphics device");
                UiDrawing.ReleaseDeviceResources(_lastGraphicsDevice);
            }

            reasons |= UiRedrawReason.Resize;
            _lastGraphicsDevice = graphicsDevice;
        }

        if (_mustDrawNextFrame)
        {
            Log.Debug("[UiRoot] _mustDrawNextFrame is set, adding LayoutInvalidated reason");
            reasons |= UiRedrawReason.LayoutInvalidated;
        }

        if (_hasMeasureInvalidation || _hasArrangeInvalidation)
        {
            Log.Debug("[UiRoot] Layout invalidations present: measure={Measure}, arrange={Arrange}", _hasMeasureInvalidation, _hasArrangeInvalidation);
            reasons |= UiRedrawReason.LayoutInvalidated;
        }

        if (_hasRenderInvalidation || _dirtyRegions.IsFullFrameDirty || _dirtyRegions.RegionCount > 0)
        {
            Log.Debug("[UiRoot] Render invalidations present: render={Render}, fullFrameDirty={FullFrameDirty}, regionCount={RegionCount}", _hasRenderInvalidation, _dirtyRegions.IsFullFrameDirty, _dirtyRegions.RegionCount);
            reasons |= UiRedrawReason.RenderInvalidated;
        }

        if (AnimationManager.Current.HasRunningAnimations || _forceAnimationActiveForTests)
        {
            Log.Debug("[UiRoot] Animations active: hasRunning={HasRunning}, forceForTests={ForceForTests}", AnimationManager.Current.HasRunningAnimations, _forceAnimationActiveForTests);
            reasons |= UiRedrawReason.AnimationActive;
        }

        if (_hasCaretBlinkInvalidation)
        {
            Log.Debug("[UiRoot] Caret blink invalidation present");
            reasons |= UiRedrawReason.CaretBlinkActive;
        }

        if (AlwaysDrawCompatibilityMode)
        {
            Log.Debug("[UiRoot] AlwaysDrawCompatibilityMode enabled, adding RenderInvalidated reason");
            reasons |= UiRedrawReason.RenderInvalidated;
        }

        if (!UseConditionalDrawScheduling)
        {
            Log.Debug("[UiRoot] UseConditionalDrawScheduling is false, adding RenderInvalidated reason");
            reasons |= UiRedrawReason.RenderInvalidated;
        }

        var shouldDraw = !UseConditionalDrawScheduling || AlwaysDrawCompatibilityMode || reasons != UiRedrawReason.None;
        Log.Debug("[UiRoot] Final shouldDraw decision: {ShouldDraw}, UseConditionalDrawScheduling={UseConditional}, AlwaysDrawCompat={AlwaysDrawCompat}, reasons={Reasons}", shouldDraw, UseConditionalDrawScheduling, AlwaysDrawCompatibilityMode, reasons);
        LastShouldDrawReasons = reasons;
        _scheduledDrawReasons = shouldDraw ? reasons : UiRedrawReason.None;
        if (shouldDraw)
        {
            Log.Debug("[UiRoot] Frame will be drawn, incrementing DrawExecutedFrameCount");
            DrawExecutedFrameCount++;
        }
        else
        {
            Log.Debug("[UiRoot] Frame will be skipped, incrementing DrawSkippedFrameCount");
            DrawSkippedFrameCount++;
        }
        Log.Debug("[UiRoot] ShouldDrawThisFrame exiting with result={Result}", shouldDraw);
        return shouldDraw;
    }

    public void Shutdown()
    {
        Log.Information("[UiRoot] Shutdown called");
        Automation.Shutdown();
        if (ReferenceEquals(Current, this))
        {
            Log.Debug("[UiRoot] Current instance is this, clearing Current reference");
            Current = null;
        }
        Log.Information("[UiRoot] Shutdown completed");
    }

    internal void EnsureRenderInvalidationTracked(UIElement visual)
    {
        Log.Debug("[UiRoot] EnsureRenderInvalidationTracked entered with visual={Visual}", visual);
        if (_dirtyRenderSet.Contains(visual))
        {
            Log.Debug("[UiRoot] Visual already in _dirtyRenderSet, calling TrackQueuedRenderMutation");
            TrackQueuedRenderMutation(visual);
            Log.Debug("[UiRoot] EnsureRenderInvalidationTracked early return (already tracked)");
            return;
        }

        Log.Debug("[UiRoot] Visual not in _dirtyRenderSet, calling NotifyInvalidation");
        NotifyInvalidation(UiInvalidationType.Render, visual);
        Log.Debug("[UiRoot] EnsureRenderInvalidationTracked exiting");
    }

    internal void NotifyInvalidation(UiInvalidationType invalidationType, UIElement? source = null)
    {
        Log.Debug("[UiRoot] NotifyInvalidation entered with invalidationType={InvalidationType}, source={Source}", invalidationType, source);
        var effectiveSource = source;
        if (source != null &&
            !TryResolveInvalidationSource(source, invalidationType == UiInvalidationType.Render, out effectiveSource))
        {
            Log.Debug("[UiRoot] NotifyInvalidation early return: source could not be resolved");
            return;
        }

        Log.Debug("[UiRoot] Resolved effectiveSource={EffectiveSource}, processing invalidationType={InvalidationType}", effectiveSource, invalidationType);
        switch (invalidationType)
        {
            case UiInvalidationType.Measure:
                Log.Debug("[UiRoot] Processing Measure invalidation");
                _hasMeasureInvalidation = true;
                _mustDrawNextFrame = true;
                MeasureInvalidationCount++;
                _renderStateVersion++;
                BumpPointerResolveStateVersion();
                Log.Information("[UiRoot] Measure invalidation processed: MeasureInvalidationCount={Count}", MeasureInvalidationCount);
                break;
            case UiInvalidationType.Arrange:
                Log.Debug("[UiRoot] Processing Arrange invalidation");
                _hasArrangeInvalidation = true;
                _mustDrawNextFrame = true;
                ArrangeInvalidationCount++;
                _renderStateVersion++;
                BumpPointerResolveStateVersion();
                Log.Information("[UiRoot] Arrange invalidation processed: ArrangeInvalidationCount={Count}", ArrangeInvalidationCount);
                break;
            case UiInvalidationType.Render:
                Log.Debug("[UiRoot] Processing Render invalidation");
                _hasRenderInvalidation = true;
                _mustDrawNextFrame = true;
                RenderInvalidationCount++;
                _renderStateVersion++;
                if (RenderInvalidationAffectsPointerTargets(source, effectiveSource))
                {
                    Log.Debug("[UiRoot] Render invalidation affects pointer targets, incrementing _pointerResolveStateVersion");
                    _pointerResolveStateVersion++;
                }
                if (source is TextBox textBox && textBox.IsFocused)
                {
                    Log.Debug("[UiRoot] Source is focused TextBox, setting _hasCaretBlinkInvalidation");
                    _hasCaretBlinkInvalidation = true;
                }

                if (UseDirtyRegionRendering && effectiveSource != null)
                {
                    Log.Debug("[UiRoot] UseDirtyRegionRendering enabled, calling TrackDirtyBoundsForVisual");
                    TrackDirtyBoundsForVisual(effectiveSource);
                }

                if (effectiveSource != null)
                {
                    Log.Debug("[UiRoot] Enqueueing dirty render node for effectiveSource");
                    EnqueueDirtyRenderNode(effectiveSource);
                }

                Log.Information("[UiRoot] Render invalidation processed: RenderInvalidationCount={Count}", RenderInvalidationCount);
                break;
            default:
                Log.Error("[UiRoot] NotifyInvalidation threw ArgumentOutOfRangeException for invalidationType={InvalidationType}", invalidationType);
                throw new ArgumentOutOfRangeException(nameof(invalidationType), invalidationType, null);
        }

        if (source is IUiRootUpdateParticipant || effectiveSource is IUiRootUpdateParticipant)
        {
            Log.Debug("[UiRoot] Source/effectiveSource is IUiRootUpdateParticipant, invalidating active update participants");
            InvalidateActiveUpdateParticipants();
        }
        Log.Debug("[UiRoot] NotifyInvalidation exiting");
    }

    private void TrackQueuedRenderMutation(UIElement source)
    {
        Log.Debug("[UiRoot] TrackQueuedRenderMutation entered with source={Source}", source);
        if (!TryResolveInvalidationSource(source, allowRetainedAncestorFallback: true, out var effectiveSource) ||
            effectiveSource == null)
        {
            Log.Debug("[UiRoot] TrackQueuedRenderMutation early return: could not resolve effective source");
            return;
        }

        Log.Debug("[UiRoot] Resolved effectiveSource={EffectiveSource}, updating render state", effectiveSource);
        _hasRenderInvalidation = true;
        _mustDrawNextFrame = true;
        _renderStateVersion++;
        if (RenderInvalidationAffectsPointerTargets(source, effectiveSource))
        {
            Log.Debug("[UiRoot] Render invalidation affects pointer targets, incrementing _pointerResolveStateVersion");
            _pointerResolveStateVersion++;
        }

        if (source is TextBox textBox && textBox.IsFocused)
        {
            Log.Debug("[UiRoot] Source is focused TextBox, setting _hasCaretBlinkInvalidation");
            _hasCaretBlinkInvalidation = true;
        }

        if (UseDirtyRegionRendering)
        {
            Log.Debug("[UiRoot] UseDirtyRegionRendering enabled, calling TrackDirtyBoundsForVisual");
            TrackDirtyBoundsForVisual(effectiveSource);
        }

        if (source is IUiRootUpdateParticipant || effectiveSource is IUiRootUpdateParticipant)
        {
            Log.Debug("[UiRoot] Source/effectiveSource is IUiRootUpdateParticipant, invalidating active update participants");
            InvalidateActiveUpdateParticipants();
        }
        Log.Debug("[UiRoot] TrackQueuedRenderMutation exiting");
    }

    private bool TryResolveInvalidationSource(UIElement source, bool allowRetainedAncestorFallback, out UIElement? effectiveSource)
    {
        Log.Debug("[UiRoot] TryResolveInvalidationSource entered with source={Source}, allowRetainedAncestorFallback={AllowFallback}", source, allowRetainedAncestorFallback);
        effectiveSource = null;
        UIElement? connectedFallback = null;
        var iteration = 0;
        for (var current = source; current != null; current = current.GetInvalidationParent())
        {
            iteration++;
            Log.Debug("[UiRoot] TryResolveInvalidationSource loop iteration {Iteration}: current={Current}", iteration, current);
            if (allowRetainedAncestorFallback)
            {
                if (TryGetIndexedVisualNodeCore(current, out _))
                {
                    Log.Debug("[UiRoot] Found indexed visual node, setting effectiveSource={EffectiveSource}", current);
                    effectiveSource = current;
                    Log.Debug("[UiRoot] TryResolveInvalidationSource returning true (found indexed node)");
                    return true;
                }

                if (IsElementConnectedToVisualRootCore(current))
                {
                    Log.Debug("[UiRoot] Element is connected to visual root, storing connectedFallback={ConnectedFallback}", current);
                    connectedFallback = current;
                }

                continue;
            }

            if (!TryGetIndexedVisualNodeCore(current, out _))
            {
                Log.Debug("[UiRoot] No indexed visual node found, continuing loop");
                continue;
            }

            if (!allowRetainedAncestorFallback && !ReferenceEquals(current, source))
            {
                Log.Debug("[UiRoot] Not allowing retained ancestor fallback and current != source, returning false");
                Log.Debug("[UiRoot] TryResolveInvalidationSource returning false");
                return false;
            }

            Log.Debug("[UiRoot] Setting effectiveSource={EffectiveSource}, returning true", current);
            effectiveSource = current;
            Log.Debug("[UiRoot] TryResolveInvalidationSource returning true");
            return true;
        }

        if (allowRetainedAncestorFallback && connectedFallback != null)
        {
            Log.Debug("[UiRoot] Using connectedFallback={ConnectedFallback} as effectiveSource", connectedFallback);
            effectiveSource = connectedFallback;
            Log.Debug("[UiRoot] TryResolveInvalidationSource returning true (via connectedFallback)");
            return true;
        }

        Log.Debug("[UiRoot] TryResolveInvalidationSource returning false (no valid source found)");
        return false;
    }

    private static bool RenderInvalidationAffectsPointerTargets(UIElement? source, UIElement? effectiveSource)
    {
        Log.Debug("[UiRoot] RenderInvalidationAffectsPointerTargets entered with source={Source}, effectiveSource={EffectiveSource}", source, effectiveSource);
        if (source == null || effectiveSource == null)
        {
            Log.Debug("[UiRoot] RenderInvalidationAffectsPointerTargets early return: true (null source or effectiveSource)");
            return true;
        }

        var iteration = 0;
        for (var current = source; current != null; current = current.GetInvalidationParent())
        {
            iteration++;
            Log.Debug("[UiRoot] RenderInvalidationAffectsPointerTargets loop iteration {Iteration}: current={Current}", iteration, current);
            if (current.TryGetLocalRenderTransformSnapshot(out _) ||
                current.TryGetLocalClipSnapshot(out _))
            {
                Log.Debug("[UiRoot] Found local render transform or clip, returning true");
                return true;
            }

            if (ReferenceEquals(current, effectiveSource))
            {
                Log.Debug("[UiRoot] Reached effectiveSource, returning false");
                return false;
            }
        }

        Log.Debug("[UiRoot] RenderInvalidationAffectsPointerTargets returning true (traversed entire parent chain)");
        return true;
    }

    internal void NotifyVisualStructureChanged(UIElement element, UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[UiRoot] NotifyVisualStructureChanged entered with element={Element}, oldParent={OldParent}, newParent={NewParent}", element, oldParent, newParent);
        if (!ReferenceEquals(element, _visualRoot) &&
            !IsElementConnectedToVisualRootCore(element) &&
            !IsElementConnectedToVisualRootCore(oldParent) &&
            !IsElementConnectedToVisualRootCore(newParent))
        {
            Log.Debug("[UiRoot] NotifyVisualStructureChanged early return: element not connected to visual root");
            return;
        }

        Log.Information("[UiRoot] Visual structure changed: element={Element}, oldParent={OldParent}, newParent={NewParent}", element, oldParent, newParent);
        _visualStructureChangeCount++;
        _visualStructureVersion++;
        MarkVisualIndexDirty();
        InvalidateOverlayCandidateCache();
        BumpPointerResolveStateVersion();
        _renderListNeedsFullRebuild = true;
        _mustDrawNextFrame = true;
        _dirtyRegions.MarkFullFrameDirty(dueToFragmentation: false);
        EnqueueDirtyRenderNode(element);
        Automation.NotifyVisualStructureChanged(element, oldParent, newParent);
        Log.Information("[UiRoot] NotifyVisualStructureChanged completed: _visualStructureChangeCount={ChangeCount}, _visualStructureVersion={Version}", _visualStructureChangeCount, _visualStructureVersion);
    }

}
