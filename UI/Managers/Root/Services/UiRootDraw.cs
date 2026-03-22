using System;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed partial class UiRoot
{
    public void Draw(SpriteBatch spriteBatch, GameTime gameTime)
    {
        Log.Debug("[UiRootDraw] Draw entry: spriteBatch={SpriteBatchIsNull}, gameTime={GameTime}",
            spriteBatch == null, gameTime.TotalGameTime);
        Dispatcher.VerifyAccess();
        _ = gameTime;
        if (spriteBatch == null)
        {
            Log.Warning("[UiRootDraw] Draw spriteBatch is null, throwing ArgumentNullException");
            throw new ArgumentNullException(nameof(spriteBatch));
        }

        var drawStart = Stopwatch.GetTimestamp();
        DrawCalls = 1;
        LastDrawUsedPartialRedraw = false;
        LastDrawReasons = _scheduledDrawReasons;
        _scheduledDrawReasons = UiRedrawReason.None;
        _lastRetainedNodesVisited = 0;
        _lastRetainedNodesDrawn = 0;
        _lastRetainedClipPushCount = 0;
        _lastRetainedTraversalCount = 0;
        _lastDirtyRegionTraversalCount = 0;
        _lastSpriteBatchRestartCount = 0;
        UiDrawing.ResetFrameTelemetry();

        var graphicsDevice = spriteBatch.GraphicsDevice;
        if (!_hasLastLayoutViewport || !AreViewportsEqual(_lastLayoutViewport, graphicsDevice.Viewport))
        {
            Log.Debug("[UiRootDraw] Viewport mismatch detected, syncing dirty region viewport: Viewport={Viewport}",
                graphicsDevice.Viewport);
            SyncDirtyRegionViewport(graphicsDevice.Viewport);
        }

        var dirtyCoverage = _dirtyRegions.GetDirtyAreaCoverage();
        Log.Debug("[UiRootDraw] Dirty region analysis: RegionCount={RegionCount}, DirtyCoverage={DirtyCoverage}, IsFullFrameDirty={IsFullFrameDirty}",
            _dirtyRegions.RegionCount, dirtyCoverage, _dirtyRegions.IsFullFrameDirty);
        var usePartialClear = UseRetainedRenderList &&
                              UseDirtyRegionRendering &&
                              !_dirtyRegions.IsFullFrameDirty &&
                              ShouldUsePartialDirtyRedraw(_dirtyRegions.RegionCount, dirtyCoverage);
        if (!usePartialClear)
        {
            Log.Debug("[UiRootDraw] Using full frame clear, skipping partial clear: UseRetainedRenderList={UseRetainedRenderList}, UseDirtyRegionRendering={UseDirtyRegionRendering}, IsFullFrameDirty={IsFullFrameDirty}",
                UseRetainedRenderList, UseDirtyRegionRendering, _dirtyRegions.IsFullFrameDirty);
            graphicsDevice.Clear(_clearColor);
        }
        else
        {
            Log.Debug("[UiRootDraw] Using partial dirty redraw: RegionCount={RegionCount}, DirtyCoverage={DirtyCoverage}",
                _dirtyRegions.RegionCount, dirtyCoverage);
        }

        Log.Information("[UiRootDraw] Draw started: UseRetainedRenderList={UseRetainedRenderList}, UseDirtyRegionRendering={UseDirtyRegionRendering}",
            UseRetainedRenderList, UseDirtyRegionRendering);
        spriteBatch.Begin(
            sortMode: SpriteSortMode.Deferred,
            blendState: BlendState.AlphaBlend,
            samplerState: SamplerState.LinearClamp,
            depthStencilState: DepthStencilState.None,
            rasterizerState: UiRasterizerState);
        UiDrawing.SetActiveBatchState(graphicsDevice,
            SpriteSortMode.Deferred, BlendState.AlphaBlend, SamplerState.LinearClamp,
            DepthStencilState.None, UiRasterizerState);
        try
        {
            UiDrawing.ResetState(graphicsDevice);
            if (UseRetainedRenderList)
            {
                if (UseDirtyRegionRendering)
                {
                    Log.Debug("[UiRootDraw] Drawing with retained render list and dirty regions");
                    DrawRetainedRenderListWithDirtyRegions(spriteBatch);
                }
                else
                {
                    Log.Debug("[UiRootDraw] Drawing with retained render list (no dirty regions)");
                    LastDirtyRectCount = 1;
                    LastDirtyAreaPercentage = 1d;
                    DrawRetainedRenderList(spriteBatch);
                }
            }
            else
            {
                Log.Debug("[UiRootDraw] Drawing with immediate render (no retained list)");
                _visualRoot.Draw(spriteBatch);

                LastDirtyRectCount = 1;
                LastDirtyAreaPercentage = 1d;
            }

            if (UseSoftwareCursor)
            {
                Log.Debug("[UiRootDraw] Drawing software cursor at position={Pointer}",
                    _inputState.LastPointerPosition);
                DrawSoftwareCursor(spriteBatch, _inputState.LastPointerPosition);
            }
        }
        finally
        {
            Log.Debug("[UiRootDraw] Cleaning up after draw batch");
            UiDrawing.ClearActiveBatchState(graphicsDevice);
            spriteBatch.End();
        }

        var drawingTelemetry = UiDrawing.ConsumeFrameTelemetry();
        _lastSpriteBatchRestartCount = drawingTelemetry.SpriteBatchRestartCount;
        _lastRetainedClipPushCount = drawingTelemetry.ClipPushCount;

        Log.Debug("[UiRootDraw] Applying post-draw invalidation cleanup: UseRetainedRenderList={UseRetainedRenderList}, IsFullFrameDirty={IsFullFrameDirty}, UsedFullRebuild={UsedFullRebuild}",
            UseRetainedRenderList, _dirtyRegions.IsFullFrameDirty, _lastRetainedSyncUsedFullRebuild);
        ApplyRenderInvalidationCleanupAfterDraw();
        _hasMeasureInvalidation = false;
        _hasArrangeInvalidation = false;
        _hasRenderInvalidation = false;
        _hasCaretBlinkInvalidation = false;
        _mustDrawNextFrame = false;
        ClearDirtyRenderQueue();
        ResetRetainedSyncTrackingState();
        _dirtyRegions.Clear();
        LastDrawMs = Stopwatch.GetElapsedTime(drawStart).TotalMilliseconds;
        Log.Information("[UiRootDraw] Draw completed: DrawCalls={DrawCalls}, LastDrawMs={LastDrawMs}, DirtyRects={DirtyRectCount}, DirtyAreaPct={DirtyAreaPercentage}",
            DrawCalls, LastDrawMs, LastDirtyRectCount, LastDirtyAreaPercentage);
    }

    private void DrawSoftwareCursor(SpriteBatch spriteBatch, Vector2 pointer)
    {
        Log.Debug("[UiRootDraw] DrawSoftwareCursor entry: pointer={Pointer}, SoftwareCursorSize={SoftwareCursorSize}, SoftwareCursorColor={SoftwareCursorColor}",
            pointer, SoftwareCursorSize, SoftwareCursorColor);
        var size = MathF.Max(6f, SoftwareCursorSize);
        var half = size / 2f;
        var color = SoftwareCursorColor;
        const float thickness = 2f;

        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(pointer.X - half, pointer.Y - 1f, size, thickness), color, 1f);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(pointer.X - 1f, pointer.Y - half, thickness, size), color, 1f);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(pointer.X - 1f, pointer.Y - 1f, thickness, thickness), Color.Black, 1f);
        Log.Debug("[UiRootDraw] DrawSoftwareCursor exit");
    }

    private void ApplyRenderInvalidationCleanupAfterDraw()
    {
        Log.Debug("[UiRootDraw] ApplyRenderInvalidationCleanupAfterDraw entry: UseRetainedRenderList={UseRetainedRenderList}, IsFullFrameDirty={IsFullFrameDirty}, UsedFullRebuild={UsedFullRebuild}",
            UseRetainedRenderList, _dirtyRegions.IsFullFrameDirty, _lastRetainedSyncUsedFullRebuild);
        if (!UseRetainedRenderList || _dirtyRegions.IsFullFrameDirty || _lastRetainedSyncUsedFullRebuild)
        {
            Log.Debug("[UiRootDraw] Early exit in ApplyRenderInvalidationCleanupAfterDraw: clearing all render invalidation recursively");
            _visualRoot.ClearRenderInvalidationRecursive();
            return;
        }

        if (_lastSynchronizedDirtyRenderRoots.Count == 0)
        {
            Log.Debug("[UiRootDraw] No synchronized dirty roots, checking dirty render set: DirtyRenderSetCount={DirtyRenderSetCount}, HasRenderInvalidation={HasRenderInvalidation}",
                _dirtyRenderSet.Count, _hasRenderInvalidation);
            if (_dirtyRenderSet.Count == 0 && !_hasRenderInvalidation)
            {
                // Animation-only redraws can still occur after a previous retained draw left stale
                // render dirty flags on visuals. With no synchronized dirty roots and no newly
                // queued invalidations, those flags are stale and must be cleared here so future
                // InvalidateVisual calls are not short-circuited.
                Log.Debug("[UiRootDraw] Stale render invalidation flags detected, clearing recursively");
                _visualRoot.ClearRenderInvalidationRecursive();
            }

            Log.Debug("[UiRootDraw] Exit ApplyRenderInvalidationCleanupAfterDraw: no synchronized dirty roots");
            return;
        }

        Log.Debug("[UiRootDraw] Clearing render invalidation on {Count} synchronized dirty roots",
            _lastSynchronizedDirtyRenderRoots.Count);
        for (var i = 0; i < _lastSynchronizedDirtyRenderRoots.Count; i++)
        {
            _lastSynchronizedDirtyRenderRoots[i].ClearRenderInvalidationRecursive();
        }

        Log.Debug("[UiRootDraw] Clearing ancestor chains for {Count} synchronized dirty roots",
            _lastSynchronizedDirtyRenderRoots.Count);
        for (var i = 0; i < _lastSynchronizedDirtyRenderRoots.Count; i++)
        {
            ClearRenderInvalidationAncestorChain(
                _lastSynchronizedDirtyRenderRoots[i].GetInvalidationParent(),
                _lastSynchronizedDirtyRenderRoots[i]);
        }
        Log.Debug("[UiRootDraw] ApplyRenderInvalidationCleanupAfterDraw exit");
    }

    private void ClearRenderInvalidationAncestorChain(UIElement? visual, UIElement sourceDirtyRoot)
    {
        Log.Debug("[UiRootDraw] ClearRenderInvalidationAncestorChain entry: visual={VisualIsNull}, sourceDirtyRoot={SourceDirtyRoot}",
            visual == null, sourceDirtyRoot);
        var clearedCount = 0;
        for (var current = visual; current != null; current = current.GetInvalidationParent())
        {
            if (HasPendingDirtyVisualInSubtree(current, sourceDirtyRoot))
            {
                Log.Debug("[UiRootDraw] Skipping ancestor chain clear for visual={Visual}, subtree has pending dirty visuals",
                    current);
                continue;
            }

            current.ClearRenderInvalidationShallow();
            clearedCount++;
        }
        Log.Debug("[UiRootDraw] ClearRenderInvalidationAncestorChain exit: clearedCount={ClearedCount}",
            clearedCount);
    }

    private bool HasPendingDirtyVisualInSubtree(UIElement subtreeRoot, UIElement sourceDirtyRoot)
    {
        Log.Debug("[UiRootDraw] HasPendingDirtyVisualInSubtree entry: subtreeRoot={SubtreeRoot}, sourceDirtyRoot={SourceDirtyRoot}",
            subtreeRoot, sourceDirtyRoot);
        if (!_renderNodeIndices.TryGetValue(subtreeRoot, out var subtreeRootIndex))
        {
            Log.Debug("[UiRootDraw] HasPendingDirtyVisualInSubtree: subtreeRoot not in render node indices, returning false");
            return false;
        }

        var subtreeEnd = _retainedRenderList[subtreeRootIndex].SubtreeEndIndexExclusive;
        var excludedIndex = _renderNodeIndices.TryGetValue(sourceDirtyRoot, out var sourceDirtyRootIndex)
            ? sourceDirtyRootIndex
            : -1;
        Log.Debug("[UiRootDraw] HasPendingDirtyVisualInSubtree: subtreeRootIndex={SubtreeRootIndex}, subtreeEnd={SubtreeEnd}, excludedIndex={ExcludedIndex}",
            subtreeRootIndex, subtreeEnd, excludedIndex);
        for (var i = 0; i < _lastSynchronizedDirtyRenderSpans.Count; i++)
        {
            var span = _lastSynchronizedDirtyRenderSpans[i];
            if (span.StartIndex == excludedIndex)
            {
                Log.Debug("[UiRootDraw] Skipping span {Index}: excluded index matches StartIndex={StartIndex}",
                    i, span.StartIndex);
                continue;
            }

            if (span.StartIndex >= subtreeRootIndex && span.StartIndex < subtreeEnd)
            {
                Log.Debug("[UiRootDraw] Found pending dirty visual in subtree: span.StartIndex={StartIndex} is within [{SubtreeRootIndex}, {SubtreeEnd})",
                    span.StartIndex, subtreeRootIndex, subtreeEnd);
                return true;
            }
        }

        if (_dirtyRenderSet.Count == 0)
        {
            Log.Debug("[UiRootDraw] HasPendingDirtyVisualInSubtree: dirty render set is empty, returning false");
            return false;
        }

        Log.Debug("[UiRootDraw] Searching dirty render set for visuals in subtree [{SubtreeRootIndex}, {SubtreeEnd})",
            subtreeRootIndex, subtreeEnd);
        foreach (var dirtyVisual in _dirtyRenderSet)
        {
            if (ReferenceEquals(dirtyVisual, sourceDirtyRoot))
            {
                Log.Debug("[UiRootDraw] Skipping dirty visual: matches source dirty root");
                continue;
            }

            if (_renderNodeIndices.TryGetValue(dirtyVisual, out var dirtyRenderNodeIndex) &&
                dirtyRenderNodeIndex >= subtreeRootIndex &&
                dirtyRenderNodeIndex < subtreeEnd)
            {
                Log.Debug("[UiRootDraw] Found pending dirty visual: dirtyRenderNodeIndex={DirtyRenderNodeIndex} is within [{SubtreeRootIndex}, {SubtreeEnd})",
                    dirtyRenderNodeIndex, subtreeRootIndex, subtreeEnd);
                return true;
            }
        }

        Log.Debug("[UiRootDraw] HasPendingDirtyVisualInSubtree: no pending dirty visuals found, returning false");
        return false;
    }
}
