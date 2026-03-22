using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class DirtyRegionTracker
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DirtyRegionTracker>();

    private readonly List<LayoutRect> _regions = new();
    private readonly int _maxRegionCount;
    private LayoutRect _viewport;
    private bool _hasViewport;
    private LayoutRect _dirtyBoundsEnvelope;
    private bool _hasDirtyBoundsEnvelope;
    private double _dirtyArea;
    private double _viewportArea;

    public DirtyRegionTracker(int maxRegionCount = 12)
    {
        Log.Debug("[DirtyRegionTracker] Constructor entered with maxRegionCount={MaxRegionCount}", maxRegionCount);
        _maxRegionCount = Math.Max(1, maxRegionCount);
        Log.Debug("[DirtyRegionTracker] Constructor exiting, _maxRegionCount={MaxRegionCount}", _maxRegionCount);
    }

    public bool IsFullFrameDirty { get; private set; }

    public int FullRedrawFallbackCount { get; private set; }

    public int RegionCount => _regions.Count;

    public IReadOnlyList<LayoutRect> Regions => _regions;

    public bool TryGetDirtyBoundsEnvelope(out LayoutRect boundsEnvelope)
    {
        Log.Debug("[DirtyRegionTracker] TryGetDirtyBoundsEnvelope entered, _hasDirtyBoundsEnvelope={HasDirtyBoundsEnvelope}", _hasDirtyBoundsEnvelope);
        boundsEnvelope = _dirtyBoundsEnvelope;
        var result = _hasDirtyBoundsEnvelope;
        Log.Debug("[DirtyRegionTracker] TryGetDirtyBoundsEnvelope exiting, returning={Result}, boundsEnvelope={BoundsEnvelope}", result, boundsEnvelope);
        return result;
    }

    public bool SetViewport(LayoutRect viewport)
    {
        Log.Debug("[DirtyRegionTracker] SetViewport entered with viewport={Viewport}", viewport);
        var normalized = Normalize(viewport);
        Log.Debug("[DirtyRegionTracker] SetViewport normalized viewport={Normalized}", normalized);

        if (_hasViewport && AreEqual(_viewport, normalized))
        {
            Log.Debug("[DirtyRegionTracker] SetViewport early exit: viewport unchanged, _hasViewport={HasViewport}", _hasViewport);
            return false;
        }

        _hasViewport = true;
        _viewport = normalized;
        _viewportArea = Math.Max(0d, normalized.Width * normalized.Height);
        Log.Debug("[DirtyRegionTracker] SetViewport viewport updated: _hasViewport={HasViewport}, _viewport={Viewport}, _viewportArea={ViewportArea}",
            _hasViewport, _viewport, _viewportArea);

        if (IsFullFrameDirty || _regions.Count == 0)
        {
            Log.Debug("[DirtyRegionTracker] SetViewport branch: IsFullFrameDirty={IsFullFrameDirty} or _regions.Count={RegionCount}", IsFullFrameDirty, _regions.Count);
            if (!IsFullFrameDirty)
            {
                Log.Debug("[DirtyRegionTracker] SetViewport branch: calling ResetTrackedRegionState");
                ResetTrackedRegionState();
            }

            Log.Debug("[DirtyRegionTracker] SetViewport early exit: full frame dirty or no regions");
            return true;
        }

        var existingRegions = _regions.ToArray();
        Log.Debug("[DirtyRegionTracker] SetViewport clipping existing regions, count={ExistingRegionCount}", existingRegions.Length);
        _regions.Clear();
        ResetTrackedRegionState();

        for (var i = 0; i < existingRegions.Length; i++)
        {
            Log.Debug("[DirtyRegionTracker] SetViewport clipping loop i={Index}, region={Region}", i, existingRegions[i]);
            var clippedRegion = ClipToViewport(existingRegions[i]);
            Log.Debug("[DirtyRegionTracker] SetViewport clipped region={ClippedRegion}", clippedRegion);

            if (!IsValid(clippedRegion))
            {
                Log.Debug("[DirtyRegionTracker] SetViewport skipping invalid clipped region at i={Index}", i);
                continue;
            }

            Log.Debug("[DirtyRegionTracker] SetViewport adding clipped region at i={Index}", i);
            AddDirtyRegionCore(clippedRegion);
        }

        Log.Debug("[DirtyRegionTracker] SetViewport exiting with result=true");
        return true;
    }

    public void MarkFullFrameDirty(bool dueToFragmentation)
    {
        Log.Debug("[DirtyRegionTracker] MarkFullFrameDirty entered with dueToFragmentation={DueToFragmentation}", dueToFragmentation);
        IsFullFrameDirty = true;
        Log.Debug("[DirtyRegionTracker] MarkFullFrameDirty: IsFullFrameDirty set to true, clearing _regions (count={Count})", _regions.Count);
        _regions.Clear();
        ResetTrackedRegionState();

        if (dueToFragmentation)
        {
            FullRedrawFallbackCount++;
            Log.Information("[DirtyRegionTracker] MarkFullFrameDirty: fragmentation detected, FullRedrawFallbackCount incremented to {FullRedrawFallbackCount}", FullRedrawFallbackCount);
        }

        Log.Debug("[DirtyRegionTracker] MarkFullFrameDirty exiting");
    }

    public void Clear()
    {
        Log.Debug("[DirtyRegionTracker] Clear entered");
        IsFullFrameDirty = false;
        Log.Debug("[DirtyRegionTracker] Clear: IsFullFrameDirty set to false, clearing _regions (count={Count})", _regions.Count);
        _regions.Clear();
        ResetTrackedRegionState();
        Log.Debug("[DirtyRegionTracker] Clear exiting");
    }

    public void AddDirtyRegion(LayoutRect region)
    {
        Log.Debug("[DirtyRegionTracker] AddDirtyRegion entered with region={Region}", region);

        if (IsFullFrameDirty)
        {
            Log.Debug("[DirtyRegionTracker] AddDirtyRegion early exit: IsFullFrameDirty={IsFullFrameDirty}", IsFullFrameDirty);
            return;
        }

        var candidate = Normalize(region);
        Log.Debug("[DirtyRegionTracker] AddDirtyRegion normalized candidate={Candidate}", candidate);

        if (_hasViewport)
        {
            candidate = ClipToViewport(candidate);
            Log.Debug("[DirtyRegionTracker] AddDirtyRegion clipped to viewport, candidate={Candidate}", candidate);
        }

        if (!IsValid(candidate))
        {
            Log.Debug("[DirtyRegionTracker] AddDirtyRegion early exit: candidate invalid, width={Width}, height={Height}", candidate.Width, candidate.Height);
            return;
        }

        Log.Debug("[DirtyRegionTracker] AddDirtyRegion delegating to AddDirtyRegionCore");
        AddDirtyRegionCore(candidate);
        Log.Debug("[DirtyRegionTracker] AddDirtyRegion exiting");
    }

    public double GetDirtyAreaCoverage()
    {
        Log.Debug("[DirtyRegionTracker] GetDirtyAreaCoverage entered, IsFullFrameDirty={IsFullFrameDirty}, _hasViewport={HasViewport}, _viewportArea={ViewportArea}, _dirtyArea={DirtyArea}",
            IsFullFrameDirty, _hasViewport, _viewportArea, _dirtyArea);

        if (IsFullFrameDirty)
        {
            Log.Debug("[DirtyRegionTracker] GetDirtyAreaCoverage returning 1.0 (full frame dirty)");
            return 1d;
        }

        if (!_hasViewport || _viewportArea <= 0d)
        {
            Log.Debug("[DirtyRegionTracker] GetDirtyAreaCoverage returning 0.0 (no viewport or zero area)");
            return 0d;
        }

        var result = Math.Clamp(_dirtyArea / _viewportArea, 0d, 1d);
        Log.Debug("[DirtyRegionTracker] GetDirtyAreaCoverage computed coverage={Coverage}, _dirtyArea={DirtyArea}, _viewportArea={ViewportArea}",
            result, _dirtyArea, _viewportArea);
        return result;
    }

    private void AddDirtyRegionCore(LayoutRect candidate)
    {
        Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore entered with candidate={Candidate}, _regions.Count={RegionCount}", candidate, _regions.Count);

        for (var i = _regions.Count - 1; i >= 0; i--)
        {
            var existingRegion = _regions[i];
            Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore loop i={Index}, existingRegion={ExistingRegion}", i, existingRegion);

            if (Contains(existingRegion, candidate))
            {
                Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore early exit at i={Index}: existingRegion contains candidate", i);
                return;
            }

            if (!IntersectsOrTouches(existingRegion, candidate))
            {
                Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore continue at i={Index}: regions do not intersect or touch", i);
                continue;
            }

            candidate = Union(existingRegion, candidate);
            _dirtyArea -= GetArea(existingRegion);
            _regions.RemoveAt(i);
            Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore merged at i={Index}: new candidate={Candidate}, _dirtyArea={DirtyArea}, _regions.Count={RegionCount}",
                i, candidate, _dirtyArea, _regions.Count);
        }

        _regions.Add(candidate);
        _dirtyArea += GetArea(candidate);
        Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore added candidate, _dirtyArea={DirtyArea}, _regions.Count={RegionCount}", _dirtyArea, _regions.Count);

        if (_hasDirtyBoundsEnvelope)
        {
            _dirtyBoundsEnvelope = Union(_dirtyBoundsEnvelope, candidate);
            Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore updated _dirtyBoundsEnvelope={BoundsEnvelope}", _dirtyBoundsEnvelope);
        }
        else
        {
            _dirtyBoundsEnvelope = candidate;
            _hasDirtyBoundsEnvelope = true;
            Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore initialized _dirtyBoundsEnvelope={BoundsEnvelope}, _hasDirtyBoundsEnvelope=true", _dirtyBoundsEnvelope);
        }

        if (_regions.Count > _maxRegionCount)
        {
            Log.Warning("[DirtyRegionTracker] AddDirtyRegionCore: region count {RegionCount} exceeds max {_maxRegionCount}, triggering full frame dirty",
                _regions.Count, _maxRegionCount);
            MarkFullFrameDirty(dueToFragmentation: true);
        }

        Log.Debug("[DirtyRegionTracker] AddDirtyRegionCore exiting");
    }

    private void ResetTrackedRegionState()
    {
        Log.Debug("[DirtyRegionTracker] ResetTrackedRegionState entered");
        _dirtyArea = 0d;
        _dirtyBoundsEnvelope = default;
        _hasDirtyBoundsEnvelope = false;
        Log.Debug("[DirtyRegionTracker] ResetTrackedRegionState exiting: _dirtyArea={DirtyArea}, _hasDirtyBoundsEnvelope={HasDirtyBoundsEnvelope}",
            _dirtyArea, _hasDirtyBoundsEnvelope);
    }

    private LayoutRect ClipToViewport(LayoutRect region)
    {
        Log.Debug("[DirtyRegionTracker] ClipToViewport entered with region={Region}, _viewport={Viewport}", region, _viewport);
        var left = MathF.Max(_viewport.X, region.X);
        var top = MathF.Max(_viewport.Y, region.Y);
        var right = MathF.Min(_viewport.X + _viewport.Width, region.X + region.Width);
        var bottom = MathF.Min(_viewport.Y + _viewport.Height, region.Y + region.Height);
        var result = new LayoutRect(left, top, MathF.Max(0f, right - left), MathF.Max(0f, bottom - top));
        Log.Debug("[DirtyRegionTracker] ClipToViewport exiting with result={Result}", result);
        return result;
    }

    private static LayoutRect Normalize(LayoutRect region)
    {
        Log.Debug("[DirtyRegionTracker] Normalize entered with region={Region}", region);
        var x = region.X;
        var y = region.Y;
        var width = region.Width;
        var height = region.Height;

        if (width < 0f)
        {
            x += width;
            width = -width;
            Log.Debug("[DirtyRegionTracker] Normalize: width was negative, flipped x={X}, width={Width}", x, width);
        }

        if (height < 0f)
        {
            y += height;
            height = -height;
            Log.Debug("[DirtyRegionTracker] Normalize: height was negative, flipped y={Y}, height={Height}", y, height);
        }

        var right = x + width;
        var bottom = y + height;
        var snappedX = MathF.Floor(x);
        var snappedY = MathF.Floor(y);
        var snappedRight = MathF.Ceiling(right);
        var snappedBottom = MathF.Ceiling(bottom);
        var result = new LayoutRect(
            snappedX,
            snappedY,
            MathF.Max(0f, snappedRight - snappedX),
            MathF.Max(0f, snappedBottom - snappedY));
        Log.Debug("[DirtyRegionTracker] Normalize exiting with result={Result}", result);
        return result;
    }

    private static bool IsValid(LayoutRect region)
    {
        var result = region.Width > 0f && region.Height > 0f;
        Log.Debug("[DirtyRegionTracker] IsValid region={Region}, returning={Result}", region, result);
        return result;
    }

    private static bool IntersectsOrTouches(LayoutRect left, LayoutRect right)
    {
        Log.Debug("[DirtyRegionTracker] IntersectsOrTouches left={Left}, right={Right}", left, right);
        var leftRight = left.X + left.Width;
        var rightRight = right.X + right.Width;
        var leftBottom = left.Y + left.Height;
        var rightBottom = right.Y + right.Height;

        var result = left.X <= rightRight &&
               leftRight >= right.X &&
               left.Y <= rightBottom &&
               leftBottom >= right.Y;
        Log.Debug("[DirtyRegionTracker] IntersectsOrTouches returning={Result}", result);
        return result;
    }

    private static bool Contains(LayoutRect outer, LayoutRect inner)
    {
        Log.Debug("[DirtyRegionTracker] Contains outer={Outer}, inner={Inner}", outer, inner);
        var result = inner.X >= outer.X &&
               inner.Y >= outer.Y &&
               inner.X + inner.Width <= outer.X + outer.Width &&
               inner.Y + inner.Height <= outer.Y + outer.Height;
        Log.Debug("[DirtyRegionTracker] Contains returning={Result}", result);
        return result;
    }

    private static LayoutRect Union(LayoutRect left, LayoutRect right)
    {
        Log.Debug("[DirtyRegionTracker] Union left={Left}, right={Right}", left, right);
        var x = MathF.Min(left.X, right.X);
        var y = MathF.Min(left.Y, right.Y);
        var rightEdge = MathF.Max(left.X + left.Width, right.X + right.Width);
        var bottomEdge = MathF.Max(left.Y + left.Height, right.Y + right.Height);
        var result = new LayoutRect(x, y, MathF.Max(0f, rightEdge - x), MathF.Max(0f, bottomEdge - y));
        Log.Debug("[DirtyRegionTracker] Union returning={Result}", result);
        return result;
    }

    private static double GetArea(LayoutRect rect)
    {
        var result = rect.Width * rect.Height;
        Log.Debug("[DirtyRegionTracker] GetArea rect={Rect}, area={Area}", rect, result);
        return result;
    }

    private static bool AreEqual(LayoutRect left, LayoutRect right)
    {
        Log.Debug("[DirtyRegionTracker] AreEqual left={Left}, right={Right}", left, right);
        const float epsilon = 0.0001f;
        var result = MathF.Abs(left.X - right.X) <= epsilon &&
               MathF.Abs(left.Y - right.Y) <= epsilon &&
               MathF.Abs(left.Width - right.Width) <= epsilon &&
               MathF.Abs(left.Height - right.Height) <= epsilon;
        Log.Debug("[DirtyRegionTracker] AreEqual returning={Result}", result);
        return result;
    }
}
