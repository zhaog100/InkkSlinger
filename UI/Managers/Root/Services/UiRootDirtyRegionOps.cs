using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed partial class UiRoot
{
    private const double DirtyRegionCoverageFallbackThreshold = 0.20d;
    private const int DirtyRegionCountFallbackThreshold = 4;

    private void DrawRetainedRenderListWithDirtyRegions(SpriteBatch spriteBatch)
    {
        Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListWithDirtyRegions entry: spriteBatch={SpriteBatch}", spriteBatch);

        var dirtyCoverage = _dirtyRegions.GetDirtyAreaCoverage();
        LastDirtyRectCount = _dirtyRegions.IsFullFrameDirty ? 1 : _dirtyRegions.RegionCount;
        LastDirtyAreaPercentage = dirtyCoverage;

        Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListWithDirtyRegions: dirtyCoverage={DirtyCoverage}, RegionCount={RegionCount}, IsFullFrameDirty={IsFullFrameDirty}",
            dirtyCoverage, _dirtyRegions.RegionCount, _dirtyRegions.IsFullFrameDirty);

        if (_dirtyRegions.IsFullFrameDirty || _dirtyRegions.RegionCount == 0)
        {
            Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListWithDirtyRegions: short-circuit full-frame dirty or zero regions, calling DrawRetainedRenderList");
            DrawRetainedRenderList(spriteBatch);
            Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListWithDirtyRegions exit (full-frame path)");
            return;
        }

        if (!ShouldUsePartialDirtyRedraw(_dirtyRegions.RegionCount, LastDirtyAreaPercentage))
        {
            _dirtyRegionThresholdFallbackCount++;
            Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListWithDirtyRegions: falling back to full redraw, threshold count={FallbackCount}", _dirtyRegionThresholdFallbackCount);
            DrawRetainedRenderList(spriteBatch);
            Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListWithDirtyRegions exit (fallback path)");
            return;
        }

        Log.Information("[UiRootDirtyRegionOps] DrawRetainedRenderListWithDirtyRegions: using partial redraw with {RegionCount} regions, coverage={Coverage}",
            _dirtyRegions.RegionCount, dirtyCoverage);
        DrawRetainedRenderListForDirtyRegions(spriteBatch, _dirtyRegions.Regions);
        LastDrawUsedPartialRedraw = true;
        Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListWithDirtyRegions exit (partial redraw path)");
    }

    private void DrawRetainedRenderList(SpriteBatch spriteBatch)
    {
        Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderList entry: spriteBatch={SpriteBatch}", spriteBatch);

        var metrics = TraverseRetainedNodesWithinClip(
            spriteBatch,
            ToLayoutRect(spriteBatch.GraphicsDevice.ScissorRectangle));
        _lastRetainedTraversalCount++;
        _lastRetainedNodesVisited += metrics.NodesVisited;
        _lastRetainedNodesDrawn += metrics.NodesDrawn;

        Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderList: nodesVisited={NodesVisited}, nodesDrawn={NodesDrawn}",
            metrics.NodesVisited, metrics.NodesDrawn);
    }

    private void DrawRetainedRenderListForDirtyRegions(SpriteBatch spriteBatch, IReadOnlyList<LayoutRect> regions)
    {
        Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListForDirtyRegions entry: regions.Count={RegionCount}", regions.Count);

        for (var regionIndex = 0; regionIndex < regions.Count; regionIndex++)
        {
            var dirtyRegion = regions[regionIndex];
            Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListForDirtyRegions: processing region index={RegionIndex}, dirtyRegion={DirtyRegion}",
                regionIndex, dirtyRegion);

            UiDrawing.PushAbsoluteClip(spriteBatch, dirtyRegion);
            try
            {
                UiDrawing.DrawFilledRect(spriteBatch, dirtyRegion, _clearColor);

                var metrics = TraverseRetainedNodesWithinClip(spriteBatch, dirtyRegion);
                _lastRetainedTraversalCount++;
                _lastRetainedNodesVisited += metrics.NodesVisited;
                _lastRetainedNodesDrawn += metrics.NodesDrawn;
                _lastDirtyRegionTraversalCount++;

                Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListForDirtyRegions: region {RegionIndex} traversal complete: nodesVisited={NodesVisited}, nodesDrawn={NodesDrawn}",
                    regionIndex, metrics.NodesVisited, metrics.NodesDrawn);
            }
            finally
            {
                UiDrawing.PopClip(spriteBatch);
                Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListForDirtyRegions: popped clip for region {RegionIndex}", regionIndex);
            }
        }

        Log.Debug("[UiRootDirtyRegionOps] DrawRetainedRenderListForDirtyRegions exit: processed {RegionCount} regions", regions.Count);
    }

    private RenderTraversalMetrics TraverseRetainedNodesWithinClip(SpriteBatch? spriteBatch, LayoutRect clipRect, List<UIElement>? visuals = null)
    {
        Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip entry: spriteBatch={SpriteBatch}, clipRect={ClipRect}, visuals={Visuals}",
            spriteBatch, clipRect, visuals != null);

        var visited = 0;
        var drawn = 0;
        var clipPushCount = 0;
        _activeRetainedDrawPath.Clear();

        Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip: starting traversal of {NodeCount} nodes with clip={ClipRect}",
            _retainedRenderList.Count, clipRect);

        try
        {
            for (var nodeIndex = 0; nodeIndex < _retainedRenderList.Count; nodeIndex++)
            {
                visited++;
                var node = _retainedRenderList[nodeIndex];

                if (!node.IsEffectivelyVisible)
                {
                    Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip: node index={NodeIndex} not visible, skipping to {SubtreeEndIndex}",
                        nodeIndex, node.SubtreeEndIndexExclusive);
                    nodeIndex = Math.Max(nodeIndex, node.SubtreeEndIndexExclusive - 1);
                    continue;
                }

                if (node.HasSubtreeBoundsSnapshot && !Intersects(node.SubtreeBoundsSnapshot, clipRect))
                {
                    Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip: node index={NodeIndex} bounds do not intersect clip, skipping to {SubtreeEndIndex}",
                        nodeIndex, node.SubtreeEndIndexExclusive);
                    nodeIndex = Math.Max(nodeIndex, node.SubtreeEndIndexExclusive - 1);
                    continue;
                }

                if (spriteBatch != null)
                {
                    SyncRetainedDrawState(spriteBatch, node, ref clipPushCount);
                    node.Visual.DrawSelf(spriteBatch);
                    Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip: drew node index={NodeIndex}, depth={Depth}",
                        nodeIndex, node.Depth);
                }
                else if (node.HasLocalClip)
                {
                    clipPushCount++;
                    Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip: node index={NodeIndex} has local clip, clipPushCount={ClipPushCount}",
                        nodeIndex, clipPushCount);
                }

                visuals?.Add(node.Visual);
                drawn++;
            }

            Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip: traversal complete: visited={Visited}, drawn={Drawn}, clipPushCount={ClipPushCount}",
                visited, drawn, clipPushCount);
        }
        finally
        {
            if (spriteBatch != null)
            {
                ResetRetainedDrawState(spriteBatch);
                Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip: reset retained draw state");
            }
        }

        var result = new RenderTraversalMetrics(visited, drawn, clipPushCount);
        Log.Debug("[UiRootDirtyRegionOps] TraverseRetainedNodesWithinClip exit: result={Result}", result);
        return result;
    }

    private void AppendRetainedDrawOrderForClip(LayoutRect clipRect, List<UIElement> visuals)
    {
        Log.Debug("[UiRootDirtyRegionOps] AppendRetainedDrawOrderForClip entry: clipRect={ClipRect}, visuals={Visuals}", clipRect, visuals != null);
        _ = TraverseRetainedNodesWithinClip(spriteBatch: null, clipRect, visuals);
        Log.Debug("[UiRootDirtyRegionOps] AppendRetainedDrawOrderForClip exit");
    }

    private void SyncRetainedDrawState(SpriteBatch spriteBatch, RenderNode node, ref int clipPushCount)
    {
        Log.Debug("[UiRootDirtyRegionOps] SyncRetainedDrawState entry: node.Depth={NodeDepth}, activePathCount={ActivePathCount}",
            node.Depth, _activeRetainedDrawPath.Count);

        while (_activeRetainedDrawPath.Count > node.Depth)
        {
            var poppedNode = _activeRetainedDrawPath[^1];
            PopRetainedDrawNodeState(spriteBatch, poppedNode);
            _activeRetainedDrawPath.RemoveAt(_activeRetainedDrawPath.Count - 1);
            Log.Debug("[UiRootDirtyRegionOps] SyncRetainedDrawState: popped node at depth={Depth}, remainingPathCount={RemainingCount}",
                poppedNode.Depth, _activeRetainedDrawPath.Count);
        }

        ApplyRetainedDrawNodeState(spriteBatch, node, ref clipPushCount);
        _activeRetainedDrawPath.Add(node);
        Log.Debug("[UiRootDirtyRegionOps] SyncRetainedDrawState exit: pathCount={PathCount}", _activeRetainedDrawPath.Count);
    }

    private void ResetRetainedDrawState(SpriteBatch spriteBatch)
    {
        Log.Debug("[UiRootDirtyRegionOps] ResetRetainedDrawState entry: activePathCount={ActivePathCount}", _activeRetainedDrawPath.Count);

        for (var i = _activeRetainedDrawPath.Count - 1; i >= 0; i--)
        {
            PopRetainedDrawNodeState(spriteBatch, _activeRetainedDrawPath[i]);
        }

        _activeRetainedDrawPath.Clear();
        Log.Debug("[UiRootDirtyRegionOps] ResetRetainedDrawState exit: path cleared");
    }

    private static void ApplyRetainedDrawNodeState(SpriteBatch spriteBatch, RenderNode node, ref int clipPushCount)
    {
        Log.Debug("[UiRootDirtyRegionOps] ApplyRetainedDrawNodeState entry: node.Depth={NodeDepth}, hasLocalClip={HasLocalClip}",
            node.Depth, node.HasLocalClip);

        UiDrawing.PushLocalState(
            spriteBatch,
            node.HasLocalTransform,
            node.LocalTransform,
            node.HasLocalClip,
            node.LocalClipRect);

        if (node.HasLocalClip)
        {
            clipPushCount++;
            Log.Debug("[UiRootDirtyRegionOps] ApplyRetainedDrawNodeState: incremented clipPushCount to {ClipPushCount}", clipPushCount);
        }

        Log.Debug("[UiRootDirtyRegionOps] ApplyRetainedDrawNodeState exit");
    }

    private static void PopRetainedDrawNodeState(SpriteBatch spriteBatch, RenderNode node)
    {
        Log.Debug("[UiRootDirtyRegionOps] PopRetainedDrawNodeState entry: node.Depth={NodeDepth}, hasLocalTransform={HasLocalTransform}, hasLocalClip={HasLocalClip}",
            node.Depth, node.HasLocalTransform, node.HasLocalClip);

        UiDrawing.PopLocalState(spriteBatch, node.HasLocalTransform, node.HasLocalClip);

        Log.Debug("[UiRootDirtyRegionOps] PopRetainedDrawNodeState exit");
    }

    private static bool ShouldUsePartialDirtyRedraw(int regionCount, double coverage)
    {
        Log.Debug("[UiRootDirtyRegionOps] ShouldUsePartialDirtyRedraw entry: regionCount={RegionCount}, coverage={Coverage}", regionCount, coverage);

        var result = regionCount > 0 &&
               regionCount <= DirtyRegionCountFallbackThreshold &&
               coverage <= DirtyRegionCoverageFallbackThreshold;

        Log.Debug("[UiRootDirtyRegionOps] ShouldUsePartialDirtyRedraw: result={Result} (thresholdCount={ThresholdCount}, thresholdCoverage={ThresholdCoverage})",
            result, DirtyRegionCountFallbackThreshold, DirtyRegionCoverageFallbackThreshold);

        return result;
    }

    private void TrackDirtyBoundsForVisual(UIElement? visual)
    {
        Log.Debug("[UiRootDirtyRegionOps] TrackDirtyBoundsForVisual entry: visual={Visual}", visual);

        // Short-circuit before entering the full tracking cascade when the frame is
        // already fully dirty. This avoids the AddDirtyRegion(2.5M+) call overhead
        // when IsFullFrameDirty=true since the short-circuit return is only reached
        // after entering the method body.
        if (_dirtyRegions.IsFullFrameDirty)
        {
            Log.Debug("[UiRootDirtyRegionOps] TrackDirtyBoundsForVisual: short-circuit exit, frame already fully dirty");
            return;
        }

        if (visual == null || !IsPartOfVisualTree(visual))
        {
            Log.Warning("[UiRootDirtyRegionOps] TrackDirtyBoundsForVisual: marking full frame dirty due to null or non-tree visual");
            _dirtyRegions.MarkFullFrameDirty(dueToFragmentation: false);
            return;
        }

        if (visual is IRenderDirtyBoundsHintProvider dirtyHintProvider &&
            dirtyHintProvider.TryConsumeRenderDirtyBoundsHint(out var hintedBounds))
        {
            _dirtyRegions.AddDirtyRegion(hintedBounds);
            Log.Debug("[UiRootDirtyRegionOps] TrackDirtyBoundsForVisual: added hinted dirty region={HintedBounds}", hintedBounds);
            return;
        }

        var hasOldBounds = false;
        var oldBounds = default(LayoutRect);
        if (_renderNodeIndices.TryGetValue(visual, out var renderNodeIndex))
        {
            var existingNode = _retainedRenderList[renderNodeIndex];
            hasOldBounds = existingNode.HasBoundsSnapshot;
            oldBounds = existingNode.BoundsSnapshot;
            Log.Debug("[UiRootDirtyRegionOps] TrackDirtyBoundsForVisual: found existing render node index={RenderNodeIndex}, hasOldBounds={HasOldBounds}",
                renderNodeIndex, hasOldBounds);
        }
        else
        {
            Log.Debug("[UiRootDirtyRegionOps] TrackDirtyBoundsForVisual: no existing render node found for visual");
        }

        var hasNewBounds = visual.TryGetRenderBoundsInRootSpace(out var newBounds);
        Log.Debug("[UiRootDirtyRegionOps] TrackDirtyBoundsForVisual: hasNewBounds={HasNewBounds}, newBounds={NewBounds}",
            hasNewBounds, newBounds);

        AddDirtyBounds(hasOldBounds, oldBounds, hasNewBounds, newBounds);

        Log.Debug("[UiRootDirtyRegionOps] TrackDirtyBoundsForVisual exit");
    }

    private void RecordBoundsDelta(RenderNode previous, RenderNode updated)
    {
        Log.Debug("[UiRootDirtyRegionOps] RecordBoundsDelta entry: previous.HasBoundsSnapshot={HasPrev}, updated.HasBoundsSnapshot={HasUpdated}",
            previous.HasBoundsSnapshot, updated.HasBoundsSnapshot);

        if (previous.HasBoundsSnapshot &&
            updated.HasBoundsSnapshot &&
            AreRectsEqual(previous.BoundsSnapshot, updated.BoundsSnapshot))
        {
            Log.Debug("[UiRootDirtyRegionOps] RecordBoundsDelta: bounds unchanged, early exit");
            return;
        }

        Log.Debug("[UiRootDirtyRegionOps] RecordBoundsDelta: bounds changed, adding dirty bounds");
        AddDirtyBounds(
            previous.HasBoundsSnapshot,
            previous.BoundsSnapshot,
            updated.HasBoundsSnapshot,
            updated.BoundsSnapshot);

        Log.Debug("[UiRootDirtyRegionOps] RecordBoundsDelta exit");
    }

    private void AddDirtyBounds(bool hasOldBounds, LayoutRect oldBounds, bool hasNewBounds, LayoutRect newBounds)
    {
        Log.Debug("[UiRootDirtyRegionOps] AddDirtyBounds entry: hasOldBounds={HasOldBounds}, oldBounds={OldBounds}, hasNewBounds={HasNewBounds}, newBounds={NewBounds}",
            hasOldBounds, oldBounds, hasNewBounds, newBounds);

        if (hasOldBounds && hasNewBounds)
        {
            Log.Debug("[UiRootDirtyRegionOps] AddDirtyBounds: both old and new bounds present");

            if (AreRectsEqual(oldBounds, newBounds))
            {
                _dirtyRegions.AddDirtyRegion(oldBounds);
                Log.Debug("[UiRootDirtyRegionOps] AddDirtyBounds: bounds equal, added old bounds={OldBounds}", oldBounds);
                return;
            }

            if (IntersectsOrTouches(oldBounds, newBounds))
            {
                var union = Union(oldBounds, newBounds);
                _dirtyRegions.AddDirtyRegion(union);
                Log.Debug("[UiRootDirtyRegionOps] AddDirtyBounds: bounds intersect/touch, added union={Union}", union);
                return;
            }

            _dirtyRegions.AddDirtyRegion(oldBounds);
            _dirtyRegions.AddDirtyRegion(newBounds);
            Log.Debug("[UiRootDirtyRegionOps] AddDirtyBounds: bounds separate, added both old={OldBounds} and new={NewBounds}", oldBounds, newBounds);
            return;
        }

        if (hasOldBounds)
        {
            _dirtyRegions.AddDirtyRegion(oldBounds);
            Log.Debug("[UiRootDirtyRegionOps] AddDirtyBounds: only old bounds present, added={OldBounds}", oldBounds);
            return;
        }

        if (hasNewBounds)
        {
            _dirtyRegions.AddDirtyRegion(newBounds);
            Log.Debug("[UiRootDirtyRegionOps] AddDirtyBounds: only new bounds present, added={NewBounds}", newBounds);
            return;
        }

        Log.Debug("[UiRootDirtyRegionOps] AddDirtyBounds: no bounds present, nothing added");
    }


    private static bool Intersects(LayoutRect left, LayoutRect right)
    {
        Log.Debug("[UiRootDirtyRegionOps] Intersects entry: left={Left}, right={Right}", left, right);

        var result = left.X < right.X + right.Width &&
               left.X + left.Width > right.X &&
               left.Y < right.Y + right.Height &&
               left.Y + left.Height > right.Y;

        Log.Debug("[UiRootDirtyRegionOps] Intersects exit: result={Result}", result);
        return result;
    }

    private static bool IntersectsOrTouches(LayoutRect left, LayoutRect right)
    {
        Log.Debug("[UiRootDirtyRegionOps] IntersectsOrTouches entry: left={Left}, right={Right}", left, right);

        var result = left.X <= right.X + right.Width &&
               left.X + left.Width >= right.X &&
               left.Y <= right.Y + right.Height &&
               left.Y + left.Height >= right.Y;

        Log.Debug("[UiRootDirtyRegionOps] IntersectsOrTouches exit: result={Result}", result);
        return result;
    }

    private static LayoutRect Union(LayoutRect left, LayoutRect right)
    {
        Log.Debug("[UiRootDirtyRegionOps] Union entry: left={Left}, right={Right}", left, right);

        var x = MathF.Min(left.X, right.X);
        var y = MathF.Min(left.Y, right.Y);
        var rightEdge = MathF.Max(left.X + left.Width, right.X + right.Width);
        var bottomEdge = MathF.Max(left.Y + left.Height, right.Y + right.Height);
        var result = new LayoutRect(x, y, MathF.Max(0f, rightEdge - x), MathF.Max(0f, bottomEdge - y));

        Log.Debug("[UiRootDirtyRegionOps] Union exit: result={Result}", result);
        return result;
    }

    private static bool AreRectsEqual(LayoutRect left, LayoutRect right)
    {
        const float epsilon = 0.0001f;
        var result = MathF.Abs(left.X - right.X) <= epsilon &&
               MathF.Abs(left.Y - right.Y) <= epsilon &&
               MathF.Abs(left.Width - right.Width) <= epsilon &&
               MathF.Abs(left.Height - right.Height) <= epsilon;

        Log.Debug("[UiRootDirtyRegionOps] AreRectsEqual: left={Left}, right={Right}, result={Result}", left, right, result);
        return result;
    }

    private static LayoutRect ToLayoutRect(Rectangle rectangle)
    {
        Log.Debug("[UiRootDirtyRegionOps] ToLayoutRect entry: rectangle={Rectangle}", rectangle);
        var result = new LayoutRect(rectangle.X, rectangle.Y, rectangle.Width, rectangle.Height);
        Log.Debug("[UiRootDirtyRegionOps] ToLayoutRect exit: result={Result}", result);
        return result;
    }

    private readonly record struct RenderTraversalMetrics(
        int NodesVisited,
        int NodesDrawn,
        int ClipPushCount);
}
