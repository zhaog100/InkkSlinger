using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed partial class UiRoot
{
    private void SyncDirtyRegionViewport(Viewport viewport)
    {
        Log.Debug("[UiRoot] SyncDirtyRegionViewport called with viewport={ViewportX},{ViewportY} {ViewportWidth}x{ViewportHeight}",
            viewport.X, viewport.Y, viewport.Width, viewport.Height);
        var viewportBounds = new LayoutRect(viewport.X, viewport.Y, viewport.Width, viewport.Height);
        var viewportChanged = !_hasViewportBounds || !AreRectsEqual(_lastViewportBounds, viewportBounds);
        _hasViewportBounds = true;
        _lastViewportBounds = viewportBounds;
        _dirtyRegions.SetViewport(viewportBounds);
        if (viewportChanged)
        {
            Log.Information("[UiRoot] Viewport changed, marking full frame dirty");
            _mustDrawNextFrame = true;
            _dirtyRegions.MarkFullFrameDirty(dueToFragmentation: false);
        }
    }

    private bool IsPartOfVisualTree(UIElement? element)
    {
        Log.Debug("[UiRoot] IsPartOfVisualTree called with element={Element}", element?.GetType().Name ?? "null");
        EnsureVisualIndexCurrent();
        var result = TryGetIndexedVisualNodeCore(element, out _);
        Log.Debug("[UiRoot] IsPartOfVisualTree returning={Result} for element={Element}", result, element?.GetType().Name ?? "null");
        return result;
    }

    private bool TryGetIndexedVisualNodeCore(UIElement? element, out UiIndexedVisualNode node)
    {
        Log.Debug("[UiRoot] TryGetIndexedVisualNodeCore called with element={Element}", element?.GetType().Name ?? "null");
        if (element == null || !ReferenceEquals(element.GetVisualRoot(), _visualRoot))
        {
            Log.Debug("[UiRoot] TryGetIndexedVisualNodeCore early exit: element is null or visual root mismatch");
            node = default;
            return false;
        }

        var result = _visualIndex.TryGetNode(element, out node);
        Log.Debug("[UiRoot] TryGetIndexedVisualNodeCore returning={Result}", result);
        return result;
    }

    private void EnqueueDirtyRenderNode(UIElement visual)
    {
        Log.Debug("[UiRoot] EnqueueDirtyRenderNode called with visual={VisualType}", visual.GetType().Name);
        if (!ReferenceEquals(visual, _visualRoot) &&
            !ReferenceEquals(visual.GetVisualRoot(), _visualRoot))
        {
            Log.Debug("[UiRoot] EnqueueDirtyRenderNode early exit: visual root mismatch");
            return;
        }

        if (!_dirtyRenderSet.Add(visual))
        {
            Log.Debug("[UiRoot] EnqueueDirtyRenderNode early exit: visual already in dirty set");
            return;
        }

        _dirtyRenderQueue.Enqueue(visual);
        Log.Debug("[UiRoot] EnqueueDirtyRenderNode enqueued visual, queue count now={Count}", _dirtyRenderQueue.Count);
    }

    private void CompactDirtyRenderQueueForSync()
    {
        Log.Debug("[UiRoot] CompactDirtyRenderQueueForSync entered");
        _dirtyRenderRootsRequireDeepSync.Clear();
        _dirtyRenderWorkItems.Clear();
        _dirtyRenderCompactionBuffer.Clear();
        while (_dirtyRenderQueue.TryDequeue(out var visual))
        {
            _dirtyRenderCompactionBuffer.Add(visual);
        }

        _dirtyRenderSet.Clear();
        Log.Debug("[UiRoot] CompactDirtyRenderQueueForSync moved {Count} items to compaction buffer", _dirtyRenderCompactionBuffer.Count);
        if (_dirtyRenderCompactionBuffer.Count == 0)
        {
            Log.Debug("[UiRoot] CompactDirtyRenderQueueForSync early exit: compaction buffer empty");
            _lastDirtyRootCountAfterCoalescing = 0;
            return;
        }

        EnsureVisualIndexCurrent();
        var requiresFullRebuild = _renderListNeedsFullRebuild || _retainedRenderList.Count == 0;
        Log.Debug("[UiRoot] CompactDirtyRenderQueueForSync requiresFullRebuild={RequiresFullRebuild}, buffer count={Count}",
            requiresFullRebuild, _dirtyRenderCompactionBuffer.Count);
        for (var i = 0; i < _dirtyRenderCompactionBuffer.Count; i++)
        {
            var candidate = _dirtyRenderCompactionBuffer[i];
            if (!TryGetIndexedVisualNodeCore(candidate, out _))
            {
                Log.Debug("[UiRoot] CompactDirtyRenderQueueForSync skipping candidate not in visual index: {CandidateType}", candidate.GetType().Name);
                continue;
            }

            if (requiresFullRebuild)
            {
                Log.Debug("[UiRoot] CompactDirtyRenderQueueForSync adding full rebuild work item for {CandidateType}", candidate.GetType().Name);
                _dirtyRenderWorkItems.Add(new DirtyRenderWorkItem(candidate, -1, -1, true));
                continue;
            }

            if (!_renderNodeIndices.TryGetValue(candidate, out var renderNodeIndex))
            {
                Log.Information("[UiRoot] CompactDirtyRenderQueueForSync missing render node index, triggering full rebuild for {CandidateType}", candidate.GetType().Name);
                _renderListNeedsFullRebuild = true;
                requiresFullRebuild = true;
                _dirtyRenderWorkItems.Add(new DirtyRenderWorkItem(candidate, -1, -1, true));
                continue;
            }

            var node = _retainedRenderList[renderNodeIndex];
            AddDirtyRenderWorkItemCoalesced(candidate, renderNodeIndex, node.SubtreeEndIndexExclusive);
        }

        if (_renderListNeedsFullRebuild || _dirtyRenderWorkItems.Count <= 1)
        {
            Log.Debug("[UiRoot] CompactDirtyRenderQueueForSync final work items count={Count}, needsFullRebuild={NeedsFullRebuild}",
                _dirtyRenderWorkItems.Count, _renderListNeedsFullRebuild);
            _lastDirtyRootCountAfterCoalescing = _dirtyRenderWorkItems.Count;
            return;
        }

        _dirtyRenderWorkItems.Sort(static (left, right) => left.RenderNodeIndex.CompareTo(right.RenderNodeIndex));

        _lastDirtyRootCountAfterCoalescing = _dirtyRenderWorkItems.Count;
        Log.Debug("[UiRoot] CompactDirtyRenderQueueForSync completed with {Count} work items", _lastDirtyRootCountAfterCoalescing);
    }

    private void AddDirtyRenderWorkItemCoalesced(UIElement visual, int renderNodeIndex, int subtreeEndIndexExclusive)
    {
        Log.Debug("[UiRoot] AddDirtyRenderWorkItemCoalesced visual={VisualType} renderNodeIndex={RenderNodeIndex} subtreeEnd={SubtreeEnd}",
            visual.GetType().Name, renderNodeIndex, subtreeEndIndexExclusive);
        var requiresDeepSync = false;
        for (var i = _dirtyRenderWorkItems.Count - 1; i >= 0; i--)
        {
            var existing = _dirtyRenderWorkItems[i];
            if (renderNodeIndex >= existing.RenderNodeIndex &&
                renderNodeIndex < existing.SubtreeEndIndexExclusive)
            {
                Log.Debug("[UiRoot] AddDirtyRenderWorkItemCoalesced coalescing into existing work item at index={Index}", i);
                _dirtyRenderWorkItems[i] = existing with { RequiresDeepSync = true };
                return;
            }

            if (existing.RenderNodeIndex >= renderNodeIndex &&
                existing.RenderNodeIndex < subtreeEndIndexExclusive)
            {
                Log.Debug("[UiRoot] AddDirtyRenderWorkItemCoalesced removing overlapping work item at index={Index}", i);
                requiresDeepSync = true;
                _dirtyRenderWorkItems.RemoveAt(i);
            }
        }

        _dirtyRenderWorkItems.Add(new DirtyRenderWorkItem(
            visual,
            renderNodeIndex,
            subtreeEndIndexExclusive,
            requiresDeepSync));
        Log.Debug("[UiRoot] AddDirtyRenderWorkItemCoalesced added new work item, total count={Count}, requiresDeepSync={RequiresDeepSync}",
            _dirtyRenderWorkItems.Count, requiresDeepSync);
    }

    private void ClearDirtyRenderQueue()
    {
        Log.Debug("[UiRoot] ClearDirtyRenderQueue clearing all queues and sets");
        _dirtyRenderQueue.Clear();
        _dirtyRenderSet.Clear();
        _dirtyRenderRootsRequireDeepSync.Clear();
        _dirtyRenderWorkItems.Clear();
        _pendingAncestorMetadataRefreshRoots.Clear();
    }

    private void ResetRetainedSyncTrackingState()
    {
        Log.Debug("[UiRoot] ResetRetainedSyncTrackingState resetting sync tracking state");
        _lastSynchronizedDirtyRenderRoots.Clear();
        _lastSynchronizedDirtyRenderSpans.Clear();
        _lastRetainedSyncUsedFullRebuild = false;
    }

    private void SynchronizeRetainedRenderList()
    {
        Log.Information("[UiRoot] SynchronizeRetainedRenderList started");
        ResetRetainedSyncTrackingState();
        _lastAncestorMetadataRefreshNodeCount = 0;
        _pendingAncestorMetadataRefreshRoots.Clear();
        CompactDirtyRenderQueueForSync();
        _lastRetainedDirtyVisualCount = _dirtyRenderWorkItems.Count;

        if (_renderListNeedsFullRebuild || _retainedRenderList.Count == 0)
        {
            Log.Information("[UiRoot] SynchronizeRetainedRenderList triggering full rebuild, count={Count}", _retainedRenderList.Count);
            _lastRetainedSyncUsedFullRebuild = true;
            RebuildRetainedRenderList();
            return;
        }

        if (_dirtyRenderWorkItems.Count == 0)
        {
            Log.Debug("[UiRoot] SynchronizeRetainedRenderList no dirty work items, exiting early");
            return;
        }

        Log.Debug("[UiRoot] SynchronizeRetainedRenderList processing {Count} dirty work items", _dirtyRenderWorkItems.Count);
        for (var i = 0; i < _dirtyRenderWorkItems.Count; i++)
        {
            var dirtyItem = _dirtyRenderWorkItems[i];
            var dirtyVisual = dirtyItem.Visual;
            var forceDeepSync = dirtyItem.RequiresDeepSync;
            UpdateRenderNodeSubtree(dirtyVisual, forceDeepSync, out var ancestorRefreshRoot);
            _retainedSubtreeSyncCount++;
            if (_renderListNeedsFullRebuild)
            {
                Log.Information("[UiRoot] SynchronizeRetainedRenderList hit rebuild during item {Index}, triggering full rebuild", i);
                _lastRetainedSyncUsedFullRebuild = true;
                _lastSynchronizedDirtyRenderRoots.Clear();
                _lastSynchronizedDirtyRenderSpans.Clear();
                RebuildRetainedRenderList();
                return;
            }

            if (ancestorRefreshRoot != null)
            {
                Log.Debug("[UiRoot] SynchronizeRetainedRenderList queuing ancestor refresh root={RootType}", ancestorRefreshRoot.GetType().Name);
                _pendingAncestorMetadataRefreshRoots.Add(ancestorRefreshRoot);
            }

            _lastSynchronizedDirtyRenderRoots.Add(dirtyVisual);
            if (_renderNodeIndices.TryGetValue(dirtyVisual, out var renderNodeIndex))
            {
                var node = _retainedRenderList[renderNodeIndex];
                _lastSynchronizedDirtyRenderSpans.Add(new DirtyRenderSpan(renderNodeIndex, node.SubtreeEndIndexExclusive));
            }
        }

        RefreshQueuedAncestorNodeSubtreeMetadata();
        if (_renderListNeedsFullRebuild)
        {
            Log.Information("[UiRoot] SynchronizeRetainedRenderList rebuild after ancestor refresh, triggering full rebuild");
            _lastRetainedSyncUsedFullRebuild = true;
            _lastSynchronizedDirtyRenderRoots.Clear();
            _lastSynchronizedDirtyRenderSpans.Clear();
            RebuildRetainedRenderList();
            return;
        }

        _dirtyRenderWorkItems.Clear();
        _dirtyRenderSet.Clear();
        Log.Information("[UiRoot] SynchronizeRetainedRenderList completed, sync count={SyncCount}", _retainedSubtreeSyncCount);
    }

    private static bool IsDescendantOfAny(UIElement element, IReadOnlyList<UIElement> roots)
    {
        Log.Debug("[UiRoot] IsDescendantOfAny element={ElementType} roots count={RootCount}", element.GetType().Name, roots.Count);
        for (var i = 0; i < roots.Count; i++)
        {
            if (IsDescendantOf(element, roots[i]))
            {
                Log.Debug("[UiRoot] IsDescendantOfAny returning true for element={ElementType}", element.GetType().Name);
                return true;
            }
        }

        return false;
    }

    private static UIElement? FindAncestorIn(UIElement element, IReadOnlyList<UIElement> roots)
    {
        Log.Debug("[UiRoot] FindAncestorIn element={ElementType} roots count={RootCount}", element.GetType().Name, roots.Count);
        for (var i = 0; i < roots.Count; i++)
        {
            if (IsDescendantOf(element, roots[i]))
            {
                Log.Debug("[UiRoot] FindAncestorIn found ancestor at index={Index}", i);
                return roots[i];
            }
        }

        Log.Debug("[UiRoot] FindAncestorIn no ancestor found");
        return null;
    }

    private static bool IsDescendantOf(UIElement element, UIElement potentialAncestor)
    {
        Log.Debug("[UiRoot] IsDescendantOf element={ElementType} ancestor={AncestorType}", element.GetType().Name, potentialAncestor.GetType().Name);
        for (var current = element.VisualParent; current != null; current = current.VisualParent)
        {
            if (ReferenceEquals(current, potentialAncestor))
            {
                Log.Debug("[UiRoot] IsDescendantOf returning true");
                return true;
            }
        }

        Log.Debug("[UiRoot] IsDescendantOf returning false");
        return false;
    }

    private enum ShallowSyncRejectReason
    {
        None,
        RenderStateChanged,
        EffectiveVisibilityChanged,
        StructureMismatch
    }

    private void RebuildRetainedRenderList()
    {
        Log.Information("[UiRoot] RebuildRetainedRenderList started, previous count={PreviousCount}", _retainedRenderList.Count);
        _retainedFullRebuildCount++;
        var previousCount = _retainedRenderList.Count;
        _retainedRenderList.Clear();
        if (previousCount > 0 && _retainedRenderList.Capacity < previousCount)
        {
            _retainedRenderList.Capacity = previousCount;
        }

        _renderNodeIndices.Clear();
        if (previousCount > 0)
        {
            _renderNodeIndices.EnsureCapacity(previousCount);
        }

        _ = BuildRenderSubtree(_visualRoot, traversalOrder: 0, depth: 0, parentNode: null);
        _renderListNeedsFullRebuild = false;
        _dirtyRegions.MarkFullFrameDirty(dueToFragmentation: false);
        ClearDirtyRenderQueue();
        Log.Information("[UiRoot] RebuildRetainedRenderList completed, new count={NewCount}", _retainedRenderList.Count);
    }

    private (int TraversalOrder, SubtreeMetadata Metadata) BuildRenderSubtree(UIElement visual, int traversalOrder, int depth, RenderNode? parentNode)
    {
        Log.Debug("[UiRoot] BuildRenderSubtree visual={VisualType} traversalOrder={TraversalOrder} depth={Depth}",
            visual.GetType().Name, traversalOrder, depth);
        var nodeIndex = _retainedRenderList.Count;
        var node = CreateRenderNode(visual, traversalOrder, depth, subtreeEndIndexExclusive: nodeIndex + 1, parentNode);
        _renderNodeIndices[visual] = nodeIndex;
        _retainedRenderList.Add(node);
        traversalOrder += 1;

        var metadata = CreateSubtreeMetadataForNode(node);
        var childCount = 0;
        foreach (var child in visual.GetRetainedRenderChildren())
        {
            childCount++;
            var childResult = BuildRenderSubtree(child, traversalOrder, depth + 1, node);
            traversalOrder = childResult.TraversalOrder;
            metadata = MergeSubtreeMetadata(metadata, childResult.Metadata);
        }

        Log.Debug("[UiRoot] BuildRenderSubtree processed {ChildCount} children for visual={VisualType}", childCount, visual.GetType().Name);
        var subtreeEndIndexExclusive = _retainedRenderList.Count;
        var finalized = node.WithSubtreeMetadata(
            subtreeEndIndexExclusive,
            metadata.HasBoundsSnapshot,
            metadata.BoundsSnapshot,
            metadata.VisualCount,
            metadata.HighCostVisualCount,
            metadata.RenderVersionStamp,
            metadata.LayoutVersionStamp);
        _retainedRenderList[nodeIndex] = finalized;
        return (traversalOrder, metadata);
    }

    private void UpdateRenderNodeSubtree(UIElement dirtySubtreeRoot, bool forceDeepSync, out UIElement? ancestorRefreshRoot)
    {
        Log.Debug("[UiRoot] UpdateRenderNodeSubtree visual={VisualType} forceDeepSync={ForceDeepSync}", dirtySubtreeRoot.GetType().Name, forceDeepSync);
        ancestorRefreshRoot = null;
        var shallowRejectReason = ShallowSyncRejectReason.None;
        if (!IsPartOfVisualTree(dirtySubtreeRoot))
        {
            Log.Warning("[UiRoot] UpdateRenderNodeSubtree visual not part of tree, triggering full rebuild");
            _renderListNeedsFullRebuild = true;
            return;
        }

        if (!_renderNodeIndices.TryGetValue(dirtySubtreeRoot, out var dirtySubtreeRootIndex))
        {
            Log.Warning("[UiRoot] UpdateRenderNodeSubtree no render node index, triggering full rebuild");
            _renderListNeedsFullRebuild = true;
            return;
        }

        var previousRootNode = _retainedRenderList[dirtySubtreeRootIndex];

        if (!forceDeepSync && TryUpdateRenderNodeSubtreeShallow(dirtySubtreeRoot, out shallowRejectReason, out var shallowMetadataChanged))
        {
            Log.Debug("[UiRoot] UpdateRenderNodeSubtree shallow sync succeeded, metadataChanged={MetadataChanged}", shallowMetadataChanged);
            if (shallowMetadataChanged)
            {
                ancestorRefreshRoot = dirtySubtreeRoot.VisualParent;
            }

            return;
        }

        if (forceDeepSync)
        {
            var canDowngradeForcedDeep = CanSafelyDowngradeForcedDeepSync(dirtySubtreeRoot);
            Log.Debug("[UiRoot] UpdateRenderNodeSubtree canDowngradeForcedDeep={CanDowngrade}", canDowngradeForcedDeep);
            if (canDowngradeForcedDeep && TryUpdateRenderNodeSubtreeShallow(dirtySubtreeRoot, out shallowRejectReason, out shallowMetadataChanged))
            {
                Log.Debug("[UiRoot] UpdateRenderNodeSubtree deep sync downgraded to shallow, metadataChanged={MetadataChanged}", shallowMetadataChanged);
                if (shallowMetadataChanged)
                {
                    ancestorRefreshRoot = dirtySubtreeRoot.VisualParent;
                }

                return;
            }
        }

        RenderNode? parentNode = null;
        if (dirtySubtreeRoot.VisualParent != null &&
            _renderNodeIndices.TryGetValue(dirtySubtreeRoot.VisualParent, out var parentNodeIndex))
        {
            parentNode = _retainedRenderList[parentNodeIndex];
        }

        _ = UpdateRenderNodeSubtreeRecursive(dirtySubtreeRoot, parentNode);
        if (_renderListNeedsFullRebuild)
        {
            Log.Debug("[UiRoot] UpdateRenderNodeSubtree recursive triggered rebuild");
            return;
        }

        var updatedRootNode = _retainedRenderList[dirtySubtreeRootIndex];
        if (!HasEquivalentSubtreeMetadata(previousRootNode, updatedRootNode))
        {
            Log.Debug("[UiRoot] UpdateRenderNodeSubtree metadata changed, queuing ancestor refresh");
            ancestorRefreshRoot = dirtySubtreeRoot.VisualParent;
        }
    }

    private bool TryUpdateRenderNodeSubtreeShallow(UIElement visual, out ShallowSyncRejectReason rejectReason, out bool subtreeMetadataChanged)
    {
        Log.Debug("[UiRoot] TryUpdateRenderNodeSubtreeShallow visual={VisualType}", visual.GetType().Name);
        rejectReason = ShallowSyncRejectReason.None;
        subtreeMetadataChanged = false;
        if (!_renderNodeIndices.TryGetValue(visual, out var renderNodeIndex))
        {
            Log.Warning("[UiRoot] TryUpdateRenderNodeSubtreeShallow no index for visual, triggering full rebuild");
            _renderListNeedsFullRebuild = true;
            rejectReason = ShallowSyncRejectReason.StructureMismatch;
            return false;
        }

        var previous = _retainedRenderList[renderNodeIndex];
        RenderNode? parentNode = null;
        if (visual.VisualParent != null &&
            _renderNodeIndices.TryGetValue(visual.VisualParent, out var parentNodeIndex))
        {
            parentNode = _retainedRenderList[parentNodeIndex];
        }

        if (!TryBuildUpdatedNodeWithCurrentChildren(visual, previous, parentNode, out var updated))
        {
            Log.Warning("[UiRoot] TryUpdateRenderNodeSubtreeShallow build updated node failed");
            rejectReason = ShallowSyncRejectReason.StructureMismatch;
            return false;
        }

        if (previous.RenderStateSignature != updated.RenderStateSignature ||
            previous.IsEffectivelyVisible != updated.IsEffectivelyVisible)
        {
            rejectReason = previous.IsEffectivelyVisible != updated.IsEffectivelyVisible
                ? ShallowSyncRejectReason.EffectiveVisibilityChanged
                : ShallowSyncRejectReason.RenderStateChanged;
            Log.Debug("[UiRoot] TryUpdateRenderNodeSubtreeShallow rejected due to {RejectReason}", rejectReason);
            return false;
        }

        subtreeMetadataChanged = !HasEquivalentSubtreeMetadata(previous, updated);
        RecordBoundsDelta(previous, updated);
        _retainedRenderList[renderNodeIndex] = updated;
        Log.Debug("[UiRoot] TryUpdateRenderNodeSubtreeShallow succeeded, metadataChanged={MetadataChanged}", subtreeMetadataChanged);
        return true;
    }

    private bool CanSafelyDowngradeForcedDeepSync(UIElement root)
    {
        Log.Debug("[UiRoot] CanSafelyDowngradeForcedDeepSync root={RootType}", root.GetType().Name);
        foreach (var child in root.GetRetainedRenderChildren())
        {
            if (child.SubtreeDirty)
            {
                Log.Debug("[UiRoot] CanSafelyDowngradeForcedDeepSync returning false, child={ChildType} is dirty", child.GetType().Name);
                return false;
            }
        }

        Log.Debug("[UiRoot] CanSafelyDowngradeForcedDeepSync returning true");
        return true;
    }

    private SubtreeMetadata UpdateRenderNodeSubtreeRecursive(UIElement visual, RenderNode? parentNode)
    {
        Log.Debug("[UiRoot] UpdateRenderNodeSubtreeRecursive visual={VisualType}", visual.GetType().Name);
        if (!_renderNodeIndices.TryGetValue(visual, out var renderNodeIndex))
        {
            Log.Warning("[UiRoot] UpdateRenderNodeSubtreeRecursive no index for visual, triggering full rebuild");
            _renderListNeedsFullRebuild = true;
            return default;
        }

        var previous = _retainedRenderList[renderNodeIndex];
        var updated = CreateRenderNode(
            visual,
            previous.TraversalOrder,
            previous.Depth,
            previous.SubtreeEndIndexExclusive,
            parentNode);
        var metadata = CreateSubtreeMetadataForNode(updated);

        var childCount = 0;
        foreach (var child in visual.GetRetainedRenderChildren())
        {
            childCount++;
            var childMetadata = UpdateRenderNodeSubtreeRecursive(child, updated);
            if (_renderListNeedsFullRebuild)
            {
                Log.Debug("[UiRoot] UpdateRenderNodeSubtreeRecursive child {ChildCount} triggered rebuild", childCount);
                return default;
            }

            metadata = MergeSubtreeMetadata(metadata, childMetadata);
        }

        Log.Debug("[UiRoot] UpdateRenderNodeSubtreeRecursive processed {ChildCount} children", childCount);
        updated = updated.WithSubtreeMetadata(
            previous.SubtreeEndIndexExclusive,
            metadata.HasBoundsSnapshot,
            metadata.BoundsSnapshot,
            metadata.VisualCount,
            metadata.HighCostVisualCount,
            metadata.RenderVersionStamp,
            metadata.LayoutVersionStamp);
        RecordBoundsDelta(previous, updated);
        _retainedRenderList[renderNodeIndex] = updated;
        return metadata;
    }

    private void RefreshQueuedAncestorNodeSubtreeMetadata()
    {
        Log.Debug("[UiRoot] RefreshQueuedAncestorNodeSubtreeMetadata pending roots={Count}", _pendingAncestorMetadataRefreshRoots.Count);
        if (_pendingAncestorMetadataRefreshRoots.Count == 0)
        {
            Log.Debug("[UiRoot] RefreshQueuedAncestorNodeSubtreeMetadata early exit, no pending roots");
            return;
        }

        _ancestorMetadataRefreshBuffer.Clear();
        _ancestorMetadataRefreshSet.Clear();
        for (var i = 0; i < _pendingAncestorMetadataRefreshRoots.Count; i++)
        {
            for (var current = _pendingAncestorMetadataRefreshRoots[i]; current != null; current = current.VisualParent)
            {
                if (!_ancestorMetadataRefreshSet.Add(current))
                {
                    break;
                }

                _ancestorMetadataRefreshBuffer.Add(current);
            }
        }

        Log.Debug("[UiRoot] RefreshQueuedAncestorNodeSubtreeMetadata collected {Count} ancestors to refresh", _ancestorMetadataRefreshBuffer.Count);
        _pendingAncestorMetadataRefreshRoots.Clear();
        _ancestorMetadataRefreshBuffer.Sort(CompareAncestorRefreshVisuals);
        for (var i = 0; i < _ancestorMetadataRefreshBuffer.Count; i++)
        {
            if (!TryRefreshAncestorNodeMetadata(_ancestorMetadataRefreshBuffer[i]))
            {
                Log.Debug("[UiRoot] RefreshQueuedAncestorNodeSubtreeMetadata failed at index={Index}", i);
                return;
            }
        }

        Log.Debug("[UiRoot] RefreshQueuedAncestorNodeSubtreeMetadata completed, refreshed {Count} ancestors", _ancestorMetadataRefreshBuffer.Count);
    }

    private int CompareAncestorRefreshVisuals(UIElement left, UIElement right)
    {
        Log.Debug("[UiRoot] CompareAncestorRefreshVisuals left={LeftType} right={RightType}", left.GetType().Name, right.GetType().Name);
        if (!_renderNodeIndices.TryGetValue(left, out var leftIndex) ||
            !_renderNodeIndices.TryGetValue(right, out var rightIndex))
        {
            Log.Debug("[UiRoot] CompareAncestorRefreshVisuals missing indices, returning 0");
            return 0;
        }

        var depthCompare = _retainedRenderList[rightIndex].Depth.CompareTo(_retainedRenderList[leftIndex].Depth);
        if (depthCompare != 0)
        {
            Log.Debug("[UiRoot] CompareAncestorRefreshVisuals depth compare result={Result}", depthCompare);
            return depthCompare;
        }

        var result = rightIndex.CompareTo(leftIndex);
        Log.Debug("[UiRoot] CompareAncestorRefreshVisuals index compare result={Result}", result);
        return result;
    }

    private bool TryRefreshAncestorNodeMetadata(UIElement visual)
    {
        Log.Debug("[UiRoot] TryRefreshAncestorNodeMetadata visual={VisualType}", visual.GetType().Name);
        if (!_renderNodeIndices.TryGetValue(visual, out var renderNodeIndex))
        {
            Log.Warning("[UiRoot] TryRefreshAncestorNodeMetadata no index, triggering rebuild");
            _renderListNeedsFullRebuild = true;
            return false;
        }

        var previous = _retainedRenderList[renderNodeIndex];
        RenderNode? parentNode = null;
        if (visual.VisualParent != null &&
            _renderNodeIndices.TryGetValue(visual.VisualParent, out var parentNodeIndex))
        {
            parentNode = _retainedRenderList[parentNodeIndex];
        }

        if (!TryBuildUpdatedNodeWithCurrentChildren(visual, previous, parentNode, out var updated))
        {
            Log.Debug("[UiRoot] TryRefreshAncestorNodeMetadata TryBuildUpdatedNodeWithCurrentChildren failed");
            return false;
        }

        _retainedRenderList[renderNodeIndex] = updated;
        _lastAncestorMetadataRefreshNodeCount++;
        Log.Debug("[UiRoot] TryRefreshAncestorNodeMetadata refreshed node, total refresh count={Count}", _lastAncestorMetadataRefreshNodeCount);
        return true;
    }

    private bool TryBuildUpdatedNodeWithCurrentChildren(UIElement visual, RenderNode previous, RenderNode? parentNode, out RenderNode updated)
    {
        Log.Debug("[UiRoot] TryBuildUpdatedNodeWithCurrentChildren visual={VisualType}", visual.GetType().Name);
        updated = CreateRenderNode(
            visual,
            previous.TraversalOrder,
            previous.Depth,
            previous.SubtreeEndIndexExclusive,
            parentNode);

        var metadata = CreateSubtreeMetadataForNode(updated);
        var childCount = 0;
        foreach (var child in visual.GetRetainedRenderChildren())
        {
            childCount++;
            if (!_renderNodeIndices.TryGetValue(child, out var childNodeIndex))
            {
                Log.Warning("[UiRoot] TryBuildUpdatedNodeWithCurrentChildren missing child index for {ChildType}, triggering rebuild", child.GetType().Name);
                _renderListNeedsFullRebuild = true;
                updated = default;
                return false;
            }

            metadata = MergeSubtreeMetadata(
                metadata,
                CreateSubtreeMetadataFromSubtreeNode(_retainedRenderList[childNodeIndex]));
        }

        Log.Debug("[UiRoot] TryBuildUpdatedNodeWithCurrentChildren processed {ChildCount} children", childCount);
        updated = updated.WithSubtreeMetadata(
            previous.SubtreeEndIndexExclusive,
            metadata.HasBoundsSnapshot,
            metadata.BoundsSnapshot,
            metadata.VisualCount,
            metadata.HighCostVisualCount,
            metadata.RenderVersionStamp,
            metadata.LayoutVersionStamp);
        return true;
    }

    private static bool HasEquivalentSubtreeMetadata(RenderNode previous, RenderNode updated)
    {
        var result = previous.SubtreeRenderVersionStamp == updated.SubtreeRenderVersionStamp &&
               previous.SubtreeLayoutVersionStamp == updated.SubtreeLayoutVersionStamp &&
               previous.SubtreeVisualCount == updated.SubtreeVisualCount &&
               previous.SubtreeHighCostVisualCount == updated.SubtreeHighCostVisualCount &&
               previous.SubtreeEndIndexExclusive == updated.SubtreeEndIndexExclusive &&
               previous.HasSubtreeBoundsSnapshot == updated.HasSubtreeBoundsSnapshot &&
               (!previous.HasSubtreeBoundsSnapshot || AreRectsEqual(previous.SubtreeBoundsSnapshot, updated.SubtreeBoundsSnapshot));
        Log.Debug("[UiRoot] HasEquivalentSubtreeMetadata returning={Result}", result);
        return result;
    }

    private RenderNode CreateRenderNode(
        UIElement visual,
        int traversalOrder,
        int depth,
        int subtreeEndIndexExclusive,
        RenderNode? parentNode)
    {
        Log.Debug("[UiRoot] CreateRenderNode visual={VisualType} traversalOrder={TraversalOrder} depth={Depth}",
            visual.GetType().Name, traversalOrder, depth);
        var localRenderState = CaptureLocalRenderState(visual);
        var hasBounds = TryComputeBoundsFromParentState(
            visual,
            parentNode,
            localRenderState.HasLocalTransform,
            localRenderState.LocalTransform,
            out var bounds,
            out var hasTransformFromThisToRoot,
            out var transformFromThisToRoot);
        var parentRenderSignature = parentNode?.RenderStateSignature ?? 17;
        var renderStateSignature = MixHash(parentRenderSignature, localRenderState.LocalRenderStateSignature);
        var isEffectivelyVisible = parentNode.HasValue
            ? parentNode.Value.IsEffectivelyVisible && visual.IsVisible
            : IsEffectivelyVisible(visual);

        Log.Debug("[UiRoot] CreateRenderNode hasBounds={HasBounds} isEffectivelyVisible={IsEffectivelyVisible}",
            hasBounds, isEffectivelyVisible);
        return new RenderNode(
            visual,
            traversalOrder,
            depth,
            bounds,
            hasBounds,
            localRenderState.HasLocalClip,
            localRenderState.LocalClipRect,
            localRenderState.HasLocalTransform,
            localRenderState.LocalTransform,
            renderStateSignature,
            localRenderState.LocalRenderStateSignature,
            hasTransformFromThisToRoot,
            transformFromThisToRoot,
            isEffectivelyVisible,
            subtreeEndIndexExclusive,
            hasBounds,
            bounds,
            1,
            IsHighCostVisual(visual) ? 1 : 0,
            MixHash(17, visual.RenderVersionStamp),
            MixHash(17, visual.LayoutVersionStamp));
    }

    private static bool TryComputeBoundsFromParentState(
        UIElement visual,
        RenderNode? parentNode,
        bool hasLocalTransform,
        Matrix localTransform,
        out LayoutRect bounds,
        out bool hasTransformFromThisToRoot,
        out Matrix transformFromThisToRoot)
    {
        Log.Debug("[UiRoot] TryComputeBoundsFromParentState visual={VisualType} hasLocalTransform={HasLocalTransform}",
            visual.GetType().Name, hasLocalTransform);
        if (!visual.TryGetLocalRenderBoundsSnapshot(out var localBounds))
        {
            Log.Debug("[UiRoot] TryComputeBoundsFromParentState no local bounds snapshot, returning false");
            bounds = localBounds;
            hasTransformFromThisToRoot = false;
            transformFromThisToRoot = Matrix.Identity;
            return false;
        }

        if (parentNode.HasValue)
        {
            var parent = parentNode.Value;
            if (hasLocalTransform && parent.HasTransformFromThisToRoot)
            {
                transformFromThisToRoot = localTransform * parent.TransformFromThisToRoot;
                hasTransformFromThisToRoot = true;
            }
            else if (hasLocalTransform)
            {
                transformFromThisToRoot = localTransform;
                hasTransformFromThisToRoot = true;
            }
            else if (parent.HasTransformFromThisToRoot)
            {
                transformFromThisToRoot = parent.TransformFromThisToRoot;
                hasTransformFromThisToRoot = true;
            }
            else
            {
                transformFromThisToRoot = Matrix.Identity;
                hasTransformFromThisToRoot = false;
            }
        }
        else if (hasLocalTransform)
        {
            transformFromThisToRoot = localTransform;
            hasTransformFromThisToRoot = true;
        }
        else
        {
            transformFromThisToRoot = Matrix.Identity;
            hasTransformFromThisToRoot = false;
        }

        if (!hasTransformFromThisToRoot)
        {
            bounds = localBounds;
            Log.Debug("[UiRoot] TryComputeBoundsFromParentState no transform, returning bounds without transform");
            return true;
        }

        var topLeft = Vector2.Transform(new Vector2(localBounds.X, localBounds.Y), transformFromThisToRoot);
        var topRight = Vector2.Transform(new Vector2(localBounds.X + localBounds.Width, localBounds.Y), transformFromThisToRoot);
        var bottomLeft = Vector2.Transform(new Vector2(localBounds.X, localBounds.Y + localBounds.Height), transformFromThisToRoot);
        var bottomRight = Vector2.Transform(new Vector2(localBounds.X + localBounds.Width, localBounds.Y + localBounds.Height), transformFromThisToRoot);
        var minX = MathF.Min(MathF.Min(topLeft.X, topRight.X), MathF.Min(bottomLeft.X, bottomRight.X));
        var minY = MathF.Min(MathF.Min(topLeft.Y, topRight.Y), MathF.Min(bottomLeft.Y, bottomRight.Y));
        var maxX = MathF.Max(MathF.Max(topLeft.X, topRight.X), MathF.Max(bottomLeft.X, bottomRight.X));
        var maxY = MathF.Max(MathF.Max(topLeft.Y, topRight.Y), MathF.Max(bottomLeft.Y, bottomRight.Y));
        bounds = new LayoutRect(minX, minY, MathF.Max(0f, maxX - minX), MathF.Max(0f, maxY - minY));
        var result = bounds.Width > 0f && bounds.Height > 0f;
        Log.Debug("[UiRoot] TryComputeBoundsFromParentState transformed bounds result={Result} bounds={Bounds}", result, bounds);
        return result;
    }

    private static CapturedLocalRenderState CaptureLocalRenderState(UIElement visual)
    {
        Log.Debug("[UiRoot] CaptureLocalRenderState visual={VisualType}", visual.GetType().Name);
        var hasLocalClip = visual.TryGetLocalClipSnapshot(out var localClipRect);
        var hasLocalTransform = visual.TryGetLocalRenderTransformSnapshot(out var localTransform);
        var localRenderStateSignature = 17;
        if (hasLocalTransform)
        {
            localRenderStateSignature = MixTransformStepHash(localRenderStateSignature, localTransform);
        }

        if (hasLocalClip)
        {
            localRenderStateSignature = MixClipStepHash(localRenderStateSignature, localClipRect);
        }

        Log.Debug("[UiRoot] CaptureLocalRenderState hasLocalClip={HasLocalClip} hasLocalTransform={HasLocalTransform}",
            hasLocalClip, hasLocalTransform);
        return new CapturedLocalRenderState(
            hasLocalClip,
            localClipRect,
            hasLocalTransform,
            localTransform,
            localRenderStateSignature);
    }

    private static int MixClipStepHash(int hash, LayoutRect clipRect)
    {
        Log.Debug("[UiRoot] MixClipStepHash hash={Hash} clipRect={ClipRect}", hash, clipRect);
        hash = MixHash(hash, 1);
        hash = MixHash(hash, BitConverter.SingleToInt32Bits(clipRect.X));
        hash = MixHash(hash, BitConverter.SingleToInt32Bits(clipRect.Y));
        hash = MixHash(hash, BitConverter.SingleToInt32Bits(clipRect.Width));
        hash = MixHash(hash, BitConverter.SingleToInt32Bits(clipRect.Height));
        return hash;
    }

    private static int MixTransformStepHash(int hash, Matrix transform)
    {
        Log.Debug("[UiRoot] MixTransformStepHash hash={Hash}", hash);
        hash = MixHash(hash, 2);
        hash = MixHash(hash, transform.GetHashCode());
        return hash;
    }

    private bool IsEffectivelyVisible(UIElement visual)
    {
        Log.Debug("[UiRoot] IsEffectivelyVisible visual={VisualType}", visual.GetType().Name);
        if (!IsPartOfVisualTree(visual))
        {
            Log.Debug("[UiRoot] IsEffectivelyVisible returning false, not in visual tree");
            return false;
        }

        for (var current = visual; current != null; current = current.VisualParent)
        {
            if (!current.IsVisible)
            {
                Log.Debug("[UiRoot] IsEffectivelyVisible returning false at visual={CurrentType}", current.GetType().Name);
                return false;
            }

            if (ReferenceEquals(current, _visualRoot))
            {
                break;
            }
        }

        Log.Debug("[UiRoot] IsEffectivelyVisible returning true");
        return true;
    }

    private static SubtreeMetadata CreateSubtreeMetadataForNode(RenderNode node)
    {
        Log.Debug("[UiRoot] CreateSubtreeMetadataForNode visual={VisualType}", node.Visual.GetType().Name);
        var metadata = new SubtreeMetadata(
            node.HasBoundsSnapshot,
            node.BoundsSnapshot,
            1,
            IsHighCostVisual(node.Visual) ? 1 : 0,
            MixHash(17, node.Visual.RenderVersionStamp),
            MixHash(17, node.Visual.LayoutVersionStamp));
        Log.Debug("[UiRoot] CreateSubtreeMetadataForNode created metadata visualCount={VisualCount} highCostCount={HighCostCount}",
            metadata.VisualCount, metadata.HighCostVisualCount);
        return metadata;
    }

    private static SubtreeMetadata CreateSubtreeMetadataFromSubtreeNode(RenderNode node)
    {
        Log.Debug("[UiRoot] CreateSubtreeMetadataFromSubtreeNode visual={VisualType} subtreeVisualCount={SubtreeVisualCount}",
            node.Visual.GetType().Name, node.SubtreeVisualCount);
        return new SubtreeMetadata(
            node.HasSubtreeBoundsSnapshot,
            node.SubtreeBoundsSnapshot,
            node.SubtreeVisualCount,
            node.SubtreeHighCostVisualCount,
            node.SubtreeRenderVersionStamp,
            node.SubtreeLayoutVersionStamp);
    }

    private static SubtreeMetadata MergeSubtreeMetadata(SubtreeMetadata root, SubtreeMetadata child)
    {
        Log.Debug("[UiRoot] MergeSubtreeMetadata root.visualCount={RootVC} child.visualCount={ChildVC}",
            root.VisualCount, child.VisualCount);
        var hasBounds = root.HasBoundsSnapshot || child.HasBoundsSnapshot;
        var bounds = root.BoundsSnapshot;
        if (!root.HasBoundsSnapshot && child.HasBoundsSnapshot)
        {
            bounds = child.BoundsSnapshot;
        }
        else if (root.HasBoundsSnapshot && child.HasBoundsSnapshot)
        {
            bounds = Union(root.BoundsSnapshot, child.BoundsSnapshot);
        }

        var result = new SubtreeMetadata(
            hasBounds,
            bounds,
            root.VisualCount + child.VisualCount,
            root.HighCostVisualCount + child.HighCostVisualCount,
            MixHash(root.RenderVersionStamp, child.RenderVersionStamp),
            MixHash(root.LayoutVersionStamp, child.LayoutVersionStamp));
        Log.Debug("[UiRoot] MergeSubtreeMetadata result visualCount={VisualCount} highCostCount={HighCostCount}",
            result.VisualCount, result.HighCostVisualCount);
        return result;
    }

    private static bool IsHighCostVisual(UIElement visual)
    {
        var result = visual is TextBox or TextBlock or Shape;
        Log.Debug("[UiRoot] IsHighCostVisual visual={VisualType} result={Result}", visual.GetType().Name, result);
        return result;
    }

    private static bool AreViewportsEqual(Viewport left, Viewport right)
    {
        var result = left.X == right.X &&
               left.Y == right.Y &&
               left.Width == right.Width &&
               left.Height == right.Height;
        Log.Debug("[UiRoot] AreViewportsEqual result={Result}", result);
        return result;
    }

    private static int MixHash(int hash, int value)
    {
        unchecked
        {
            var result = (hash * 31) ^ value;
            Log.Debug("[UiRoot] MixHash hash={Hash} value={Value} result={Result}", hash, value, result);
            return result;
        }
    }

    private readonly struct RenderNode
    {
        public RenderNode(
            UIElement visual,
            int traversalOrder,
            int depth,
            LayoutRect boundsSnapshot,
            bool hasBoundsSnapshot,
            bool hasLocalClip,
            LayoutRect localClipRect,
            bool hasLocalTransform,
            Matrix localTransform,
            int renderStateSignature,
            int localRenderStateSignature,
            bool hasTransformFromThisToRoot,
            Matrix transformFromThisToRoot,
            bool isEffectivelyVisible,
            int subtreeEndIndexExclusive,
            bool hasSubtreeBoundsSnapshot,
            LayoutRect subtreeBoundsSnapshot,
            int subtreeVisualCount,
            int subtreeHighCostVisualCount,
            int subtreeRenderVersionStamp,
            int subtreeLayoutVersionStamp)
        {
            Visual = visual;
            TraversalOrder = traversalOrder;
            Depth = depth;
            BoundsSnapshot = boundsSnapshot;
            HasBoundsSnapshot = hasBoundsSnapshot;
            HasLocalClip = hasLocalClip;
            LocalClipRect = localClipRect;
            HasLocalTransform = hasLocalTransform;
            LocalTransform = localTransform;
            RenderStateSignature = renderStateSignature;
            LocalRenderStateSignature = localRenderStateSignature;
            HasTransformFromThisToRoot = hasTransformFromThisToRoot;
            TransformFromThisToRoot = transformFromThisToRoot;
            IsEffectivelyVisible = isEffectivelyVisible;
            SubtreeEndIndexExclusive = subtreeEndIndexExclusive;
            HasSubtreeBoundsSnapshot = hasSubtreeBoundsSnapshot;
            SubtreeBoundsSnapshot = subtreeBoundsSnapshot;
            SubtreeVisualCount = subtreeVisualCount;
            SubtreeHighCostVisualCount = subtreeHighCostVisualCount;
            SubtreeRenderVersionStamp = subtreeRenderVersionStamp;
            SubtreeLayoutVersionStamp = subtreeLayoutVersionStamp;
        }

        public UIElement Visual { get; }

        public int TraversalOrder { get; }

        public int Depth { get; }

        public LayoutRect BoundsSnapshot { get; }

        public bool HasBoundsSnapshot { get; }

        public bool HasLocalClip { get; }

        public LayoutRect LocalClipRect { get; }

        public bool HasLocalTransform { get; }

        public Matrix LocalTransform { get; }

        public int RenderStateSignature { get; }

        public int LocalRenderStateSignature { get; }

        public bool HasTransformFromThisToRoot { get; }

        public Matrix TransformFromThisToRoot { get; }

        public bool IsEffectivelyVisible { get; }

        public int SubtreeEndIndexExclusive { get; }

        public bool HasSubtreeBoundsSnapshot { get; }

        public LayoutRect SubtreeBoundsSnapshot { get; }

        public int SubtreeVisualCount { get; }

        public int SubtreeHighCostVisualCount { get; }

        public int SubtreeRenderVersionStamp { get; }

        public int SubtreeLayoutVersionStamp { get; }

        public RenderNode WithSubtreeMetadata(
            int subtreeEndIndexExclusive,
            bool hasSubtreeBoundsSnapshot,
            LayoutRect subtreeBoundsSnapshot,
            int subtreeVisualCount,
            int subtreeHighCostVisualCount,
            int subtreeRenderVersionStamp,
            int subtreeLayoutVersionStamp)
        {
            return new RenderNode(
                Visual,
                TraversalOrder,
                Depth,
                BoundsSnapshot,
                HasBoundsSnapshot,
                HasLocalClip,
                LocalClipRect,
                HasLocalTransform,
                LocalTransform,
                RenderStateSignature,
                LocalRenderStateSignature,
                HasTransformFromThisToRoot,
                TransformFromThisToRoot,
                IsEffectivelyVisible,
                subtreeEndIndexExclusive,
                hasSubtreeBoundsSnapshot,
                subtreeBoundsSnapshot,
                subtreeVisualCount,
                subtreeHighCostVisualCount,
                subtreeRenderVersionStamp,
                subtreeLayoutVersionStamp);
        }
    }

    private readonly record struct SubtreeMetadata(
        bool HasBoundsSnapshot,
        LayoutRect BoundsSnapshot,
        int VisualCount,
        int HighCostVisualCount,
        int RenderVersionStamp,
        int LayoutVersionStamp);

    private readonly record struct DirtyRenderWorkItem(
        UIElement Visual,
        int RenderNodeIndex,
        int SubtreeEndIndexExclusive,
        bool RequiresDeepSync);

    private readonly record struct DirtyRenderSpan(
        int StartIndex,
        int EndIndexExclusive);

    private readonly record struct CapturedLocalRenderState(
        bool HasLocalClip,
        LayoutRect LocalClipRect,
        bool HasLocalTransform,
        Matrix LocalTransform,
        int LocalRenderStateSignature);
}
