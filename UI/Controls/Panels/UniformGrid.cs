using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class UniformGrid : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<UniformGrid>();

    private static long _measureOverrideElapsedTicks;
    private static long _arrangeOverrideElapsedTicks;
    private static long _measureChildrenCacheElapsedTicks;
    private static long _measureDimensionResolutionElapsedTicks;
    private static long _measureAggregateCheckElapsedTicks;
    private static long _measureChildLoopElapsedTicks;
    private static long _measureChildMeasureElapsedTicks;
    private static int _measureChildrenCacheRefreshCount;
    private static int _measureAggregateReuseHitCount;
    private static int _measureAggregateReuseMissCount;
    private static int _measureChildReuseCount;
    private static int _measureChildMeasureCount;
    private readonly List<FrameworkElement> _measurableChildren = new();
    private readonly List<ChildMeasureState> _cachedChildMeasureStates = new();
    private bool _measurableChildrenDirty = true;
    private bool _hasCachedAggregateMeasureState;
    private AggregateMeasureState _cachedAggregateMeasureState;

    public static readonly DependencyProperty RowsProperty =
        DependencyProperty.Register(
            nameof(Rows),
            typeof(int),
            typeof(UniformGrid),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange),
            static value => value is int rows && rows >= 0);

    public static readonly DependencyProperty ColumnsProperty =
        DependencyProperty.Register(
            nameof(Columns),
            typeof(int),
            typeof(UniformGrid),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange),
            static value => value is int columns && columns >= 0);

    public static readonly DependencyProperty FirstColumnProperty =
        DependencyProperty.Register(
            nameof(FirstColumn),
            typeof(int),
            typeof(UniformGrid),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange),
            static value => value is int firstColumn && firstColumn >= 0);

    public int Rows
    {
        get => GetValue<int>(RowsProperty);
        set => SetValue(RowsProperty, value);
    }

    public int Columns
    {
        get => GetValue<int>(ColumnsProperty);
        set => SetValue(ColumnsProperty, value);
    }

    public int FirstColumn
    {
        get => GetValue<int>(FirstColumnProperty);
        set => SetValue(FirstColumnProperty, value);
    }

    public override void AddChild(UIElement child)
    {
        Log.Debug("[UniformGrid] AddChild called with child={ChildType}", child?.GetType().Name ?? "null");
        base.AddChild(child);
        InvalidateChildMeasureCache();
        Log.Debug("[UniformGrid] AddChild completed, cache invalidated");
    }

    public override void InsertChild(int index, UIElement child)
    {
        Log.Debug("[UniformGrid] InsertChild called with index={Index}, child={ChildType}", index, child?.GetType().Name ?? "null");
        base.InsertChild(index, child);
        InvalidateChildMeasureCache();
        Log.Debug("[UniformGrid] InsertChild completed, cache invalidated");
    }

    public override bool RemoveChild(UIElement child)
    {
        Log.Debug("[UniformGrid] RemoveChild called with child={ChildType}", child?.GetType().Name ?? "null");
        var removed = base.RemoveChild(child);
        Log.Debug("[UniformGrid] RemoveChild base result={Removed}", removed);
        if (removed)
        {
            Log.Debug("[UniformGrid] RemoveChild cache invalidated");
            InvalidateChildMeasureCache();
        }

        Log.Debug("[UniformGrid] RemoveChild returning={Removed}", removed);
        return removed;
    }

    public override bool RemoveChildAt(int index)
    {
        Log.Debug("[UniformGrid] RemoveChildAt called with index={Index}", index);
        var removed = base.RemoveChildAt(index);
        Log.Debug("[UniformGrid] RemoveChildAt base result={Removed}", removed);
        if (removed)
        {
            Log.Debug("[UniformGrid] RemoveChildAt cache invalidated");
            InvalidateChildMeasureCache();
        }

        Log.Debug("[UniformGrid] RemoveChildAt returning={Removed}", removed);
        return removed;
    }

    public override bool MoveChildRange(int oldIndex, int count, int newIndex)
    {
        Log.Debug("[UniformGrid] MoveChildRange called with oldIndex={OldIndex}, count={Count}, newIndex={NewIndex}", oldIndex, count, newIndex);
        var moved = base.MoveChildRange(oldIndex, count, newIndex);
        Log.Debug("[UniformGrid] MoveChildRange base result={Moved}", moved);
        if (moved)
        {
            Log.Debug("[UniformGrid] MoveChildRange cache invalidated");
            InvalidateChildMeasureCache();
        }

        Log.Debug("[UniformGrid] MoveChildRange returning={Moved}", moved);
        return moved;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[UniformGrid] MeasureOverride entered with availableSize={AvailableSizeX},{AvailableSizeY}", availableSize.X, availableSize.Y);
        var start = Stopwatch.GetTimestamp();
        try
        {
            var phaseStart = Stopwatch.GetTimestamp();
            var measurableChildren = GetMeasurableChildren();
            _measureChildrenCacheElapsedTicks += Stopwatch.GetTimestamp() - phaseStart;
            var childCount = measurableChildren.Count;
            Log.Debug("[UniformGrid] MeasureOverride childCount={ChildCount}", childCount);
            if (childCount == 0)
            {
                Log.Debug("[UniformGrid] MeasureOverride early exit: no children");
                return Vector2.Zero;
            }

            phaseStart = Stopwatch.GetTimestamp();
            var (rows, columns) = ResolveGridDimensions(childCount);
            _measureDimensionResolutionElapsedTicks += Stopwatch.GetTimestamp() - phaseStart;
            Log.Debug("[UniformGrid] MeasureOverride resolved dimensions rows={Rows}, columns={Columns}", rows, columns);
            if (rows <= 0 || columns <= 0)
            {
                Log.Debug("[UniformGrid] MeasureOverride early exit: invalid dimensions rows={Rows}, columns={Columns}", rows, columns);
                return Vector2.Zero;
            }

            var cellAvailable = new Vector2(
                columns > 0 ? availableSize.X / columns : availableSize.X,
                rows > 0 ? availableSize.Y / rows : availableSize.Y);
            Log.Debug("[UniformGrid] MeasureOverride cellAvailable={CellAvailableX},{CellAvailableY}", cellAvailable.X, cellAvailable.Y);

            phaseStart = Stopwatch.GetTimestamp();
            if (CanReuseAggregateMeasure(measurableChildren, rows, columns))
            {
                _measureAggregateCheckElapsedTicks += Stopwatch.GetTimestamp() - phaseStart;
                _measureAggregateReuseHitCount++;
                Log.Debug("[UniformGrid] MeasureOverride aggregate reuse hit, returning cached desiredSize={DesiredSizeX},{DesiredSizeY}",
                    _cachedAggregateMeasureState.DesiredSize.X, _cachedAggregateMeasureState.DesiredSize.Y);
                return _cachedAggregateMeasureState.DesiredSize;
            }
            _measureAggregateCheckElapsedTicks += Stopwatch.GetTimestamp() - phaseStart;
            _measureAggregateReuseMissCount++;
            Log.Debug("[UniformGrid] MeasureOverride aggregate reuse miss");

            var maxChildWidth = 0f;
            var maxChildHeight = 0f;
            var allChildrenAvailableIndependent = true;
            EnsureChildMeasureStateCapacity(childCount);
            phaseStart = Stopwatch.GetTimestamp();
            for (var i = 0; i < measurableChildren.Count; i++)
            {
                var frameworkChild = measurableChildren[i];
                Log.Debug("[UniformGrid] MeasureOverride processing child i={Index}, type={ChildType}", i, frameworkChild.GetType().Name);
                var childMeasureStart = Stopwatch.GetTimestamp();
                var desiredSize = MeasureChildOrReuseCachedState(frameworkChild, cellAvailable, out var childState, out var reusedCachedState);
                _measureChildMeasureElapsedTicks += Stopwatch.GetTimestamp() - childMeasureStart;
                if (reusedCachedState)
                {
                    _measureChildReuseCount++;
                    Log.Debug("[UniformGrid] MeasureOverride child i={Index} reused cached state", i);
                }
                else
                {
                    _measureChildMeasureCount++;
                    Log.Debug("[UniformGrid] MeasureOverride child i={Index} measured directly, desiredSize={DesiredSizeX},{DesiredSizeY}", i, desiredSize.X, desiredSize.Y);
                }

                _cachedChildMeasureStates[i] = childState;
                maxChildWidth = MathF.Max(maxChildWidth, desiredSize.X);
                maxChildHeight = MathF.Max(maxChildHeight, desiredSize.Y);
                allChildrenAvailableIndependent &= childState.CanReuseForAnyAvailableSize;
                Log.Debug("[UniformGrid] MeasureOverride child i={Index} maxChildWidth={MaxChildWidth}, maxChildHeight={MaxChildHeight}, allChildrenAvailableIndependent={AllChildrenAvailableIndependent}",
                    i, maxChildWidth, maxChildHeight, allChildrenAvailableIndependent);
            }
            _measureChildLoopElapsedTicks += Stopwatch.GetTimestamp() - phaseStart;

            var desired = new Vector2(maxChildWidth * columns, maxChildHeight * rows);
            Log.Debug("[UniformGrid] MeasureOverride computed desired={DesiredX},{DesiredY}", desired.X, desired.Y);
            _cachedAggregateMeasureState = new AggregateMeasureState(rows, columns, desired, allChildrenAvailableIndependent);
            _hasCachedAggregateMeasureState = true;
            Log.Debug("[UniformGrid] MeasureOverride completed with desired={DesiredX},{DesiredY}", desired.X, desired.Y);
            return desired;
        }
        finally
        {
            _measureOverrideElapsedTicks += Stopwatch.GetTimestamp() - start;
        }
    }

    protected override bool CanReuseMeasureForAvailableSizeChange(Vector2 previousAvailableSize, Vector2 nextAvailableSize)
    {
        Log.Debug("[UniformGrid] CanReuseMeasureForAvailableSizeChange called with previousAvailableSize={PreviousAvailableSizeX},{PreviousAvailableSizeY}, nextAvailableSize={NextAvailableSizeX},{NextAvailableSizeY}",
            previousAvailableSize.X, previousAvailableSize.Y, nextAvailableSize.X, nextAvailableSize.Y);
        _ = previousAvailableSize;
        _ = nextAvailableSize;
        var result = _hasCachedAggregateMeasureState &&
               _cachedAggregateMeasureState.AllChildrenAvailableIndependent;
        Log.Debug("[UniformGrid] CanReuseMeasureForAvailableSizeChange returning={Result}, _hasCachedAggregateMeasureState={HasCached}, AllChildrenAvailableIndependent={AllChildrenAvailableIndependent}",
            result, _hasCachedAggregateMeasureState, _cachedAggregateMeasureState.AllChildrenAvailableIndependent);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[UniformGrid] ArrangeOverride entered with finalSize={FinalSizeX},{FinalSizeY}", finalSize.X, finalSize.Y);
        var start = Stopwatch.GetTimestamp();
        try
        {
            var measurableChildren = GetMeasurableChildren();
            var childCount = measurableChildren.Count;
            Log.Debug("[UniformGrid] ArrangeOverride childCount={ChildCount}", childCount);
            if (childCount == 0)
            {
                Log.Debug("[UniformGrid] ArrangeOverride early exit: no children");
                return finalSize;
            }

            var (rows, columns) = ResolveGridDimensions(childCount);
            Log.Debug("[UniformGrid] ArrangeOverride resolved dimensions rows={Rows}, columns={Columns}", rows, columns);
            if (rows <= 0 || columns <= 0)
            {
                Log.Debug("[UniformGrid] ArrangeOverride early exit: invalid dimensions rows={Rows}, columns={Columns}", rows, columns);
                return finalSize;
            }

            var cellWidth = finalSize.X / columns;
            var cellHeight = finalSize.Y / rows;
            var startIndex = Math.Min(FirstColumn, columns - 1);
            Log.Debug("[UniformGrid] ArrangeOverride cellWidth={CellWidth}, cellHeight={CellHeight}, startIndex={StartIndex}", cellWidth, cellHeight, startIndex);

            for (var visualIndex = 0; visualIndex < measurableChildren.Count; visualIndex++)
            {
                var frameworkChild = measurableChildren[visualIndex];
                var offsetIndex = visualIndex + startIndex;
                var row = offsetIndex / columns;
                var column = offsetIndex % columns;
                Log.Debug("[UniformGrid] ArrangeOverride child visualIndex={VisualIndex}, row={Row}, column={Column}", visualIndex, row, column);

                frameworkChild.Arrange(new LayoutRect(
                    LayoutSlot.X + (column * cellWidth),
                    LayoutSlot.Y + (row * cellHeight),
                    cellWidth,
                    cellHeight));
            }

            Log.Debug("[UniformGrid] ArrangeOverride completed");
            return finalSize;
        }
        finally
        {
            _arrangeOverrideElapsedTicks += Stopwatch.GetTimestamp() - start;
        }
    }

    private IReadOnlyList<FrameworkElement> GetMeasurableChildren()
    {
        Log.Debug("[UniformGrid] GetMeasurableChildren called, _measurableChildrenDirty={Dirty}", _measurableChildrenDirty);
        if (!_measurableChildrenDirty)
        {
            Log.Debug("[UniformGrid] GetMeasurableChildren returning cached list, count={Count}", _measurableChildren.Count);
            return _measurableChildren;
        }

        _measureChildrenCacheRefreshCount++;
        Log.Debug("[UniformGrid] GetMeasurableChildren cache refresh count={RefreshCount}", _measureChildrenCacheRefreshCount);
        _measurableChildren.Clear();
        Log.Debug("[UniformGrid] GetMeasurableChildren cleared _measurableChildren");
        foreach (var child in Children)
        {
            if (child is FrameworkElement frameworkChild)
            {
                Log.Debug("[UniformGrid] GetMeasurableChildren adding child type={ChildType}", frameworkChild.GetType().Name);
                _measurableChildren.Add(frameworkChild);
            }
        }

        _cachedChildMeasureStates.Clear();
        Log.Debug("[UniformGrid] GetMeasurableChildren cleared _cachedChildMeasureStates");
        _measurableChildrenDirty = false;
        _hasCachedAggregateMeasureState = false;
        Log.Debug("[UniformGrid] GetMeasurableChildren cache marked clean, returning count={Count}", _measurableChildren.Count);
        return _measurableChildren;
    }

    private (int Rows, int Columns) ResolveGridDimensions(int childCount)
    {
        Log.Debug("[UniformGrid] ResolveGridDimensions called with childCount={ChildCount}", childCount);
        var rows = Rows;
        var columns = Columns;
        Log.Debug("[UniformGrid] ResolveGridDimensions initial property values rows={Rows}, columns={Columns}", rows, columns);

        if (rows == 0 && columns == 0)
        {
            Log.Debug("[UniformGrid] ResolveGridDimensions both rows and columns are 0, computing auto dimensions");
            columns = (int)MathF.Ceiling(MathF.Sqrt(childCount));
            rows = (int)MathF.Ceiling(childCount / (float)columns);
            Log.Debug("[UniformGrid] ResolveGridDimensions auto-computed columns={Columns}, rows={Rows}", columns, rows);
        }
        else if (rows == 0)
        {
            Log.Debug("[UniformGrid] ResolveGridDimensions rows is 0, computing rows with FirstColumn={FirstColumn}", FirstColumn);
            rows = (int)MathF.Ceiling((childCount + Math.Min(FirstColumn, columns)) / (float)columns);
            Log.Debug("[UniformGrid] ResolveGridDimensions computed rows={Rows}", rows);
        }
        else if (columns == 0)
        {
            Log.Debug("[UniformGrid] ResolveGridDimensions columns is 0, computing columns");
            columns = (int)MathF.Ceiling(childCount / (float)rows);
            Log.Debug("[UniformGrid] ResolveGridDimensions computed columns={Columns}", columns);
        }

        rows = Math.Max(1, rows);
        columns = Math.Max(1, columns);
        Log.Debug("[UniformGrid] ResolveGridDimensions clamped rows={Rows}, columns={Columns}", rows, columns);
        return (rows, columns);
    }

    private Vector2 MeasureChildOrReuseCachedState(
        FrameworkElement child,
        Vector2 availableSize,
        out ChildMeasureState childState,
        out bool reusedCachedState)
    {
        Log.Debug("[UniformGrid] MeasureChildOrReuseCachedState called with child={ChildType}, availableSize={AvailableSizeX},{AvailableSizeY}",
            child.GetType().Name, availableSize.X, availableSize.Y);
        childState = ChildMeasureState.Invalid;
        reusedCachedState = false;
        if (!child.NeedsMeasure &&
            TryGetCachedChildMeasureState(child, out var cachedState) &&
            CanReuseCachedMeasure(cachedState, availableSize))
        {
            childState = cachedState;
            reusedCachedState = true;
            Log.Debug("[UniformGrid] MeasureChildOrReuseCachedState reusing cached state for child={ChildType}, desiredSize={DesiredSizeX},{DesiredSizeY}",
                child.GetType().Name, cachedState.DesiredSize.X, cachedState.DesiredSize.Y);
            return cachedState.DesiredSize;
        }

        Log.Debug("[UniformGrid] MeasureChildOrReuseCachedState measuring child={ChildType}", child.GetType().Name);
        child.Measure(availableSize);
        var desiredSize = child.DesiredSize;
        childState = new ChildMeasureState(
            IsValid: true,
            availableSize,
            desiredSize,
            HasExplicitDimension(child.Width),
            HasExplicitDimension(child.Height),
            HasAvailableIndependentDesiredSize(child));
        Log.Debug("[UniformGrid] MeasureChildOrReuseCachedState measured child={ChildType}, desiredSize={DesiredSizeX},{DesiredSizeY}, hasExplicitWidth={HasExplicitWidth}, hasExplicitHeight={HasExplicitHeight}",
            child.GetType().Name, desiredSize.X, desiredSize.Y, childState.HasExplicitWidth, childState.HasExplicitHeight);
        return desiredSize;
    }

    private bool CanReuseAggregateMeasure(IReadOnlyList<FrameworkElement> measurableChildren, int rows, int columns)
    {
        Log.Debug("[UniformGrid] CanReuseAggregateMeasure called with rows={Rows}, columns={Columns}, childCount={ChildCount}",
            rows, columns, measurableChildren.Count);
        if (!_hasCachedAggregateMeasureState ||
            _cachedAggregateMeasureState.Rows != rows ||
            _cachedAggregateMeasureState.Columns != columns ||
            !_cachedAggregateMeasureState.AllChildrenAvailableIndependent ||
            measurableChildren.Count != _cachedChildMeasureStates.Count)
        {
            Log.Debug("[UniformGrid] CanReuseAggregateMeasure early exit: cache invalid or dimension mismatch");
            return false;
        }

        for (var i = 0; i < measurableChildren.Count; i++)
        {
            if (measurableChildren[i].NeedsMeasure || !_cachedChildMeasureStates[i].IsValid)
            {
                Log.Debug("[UniformGrid] CanReuseAggregateMeasure child i={Index} invalid for reuse, NeedsMeasure={NeedsMeasure}, IsValid={IsValid}",
                    i, measurableChildren[i].NeedsMeasure, _cachedChildMeasureStates[i].IsValid);
                return false;
            }
        }

        Log.Debug("[UniformGrid] CanReuseAggregateMeasure returning true");
        return true;
    }

    private bool TryGetCachedChildMeasureState(FrameworkElement child, out ChildMeasureState cachedState)
    {
        Log.Debug("[UniformGrid] TryGetCachedChildMeasureState called with child={ChildType}", child.GetType().Name);
        for (var i = 0; i < _measurableChildren.Count; i++)
        {
            if (!ReferenceEquals(_measurableChildren[i], child))
            {
                continue;
            }

            if (i < _cachedChildMeasureStates.Count)
            {
                cachedState = _cachedChildMeasureStates[i];
                Log.Debug("[UniformGrid] TryGetCachedChildMeasureState found at i={Index}, IsValid={IsValid}", i, cachedState.IsValid);
                return cachedState.IsValid;
            }

            Log.Debug("[UniformGrid] TryGetCachedChildMeasureState i={Index} out of cached states bounds", i);
            break;
        }

        cachedState = ChildMeasureState.Invalid;
        Log.Debug("[UniformGrid] TryGetCachedChildMeasureState returning false, cachedState=Invalid");
        return false;
    }

    private static bool CanReuseCachedMeasure(ChildMeasureState cachedState, Vector2 availableSize)
    {
        Log.Debug("[UniformGrid] CanReuseCachedMeasure called with cachedState.AvailableSize={AvailableSizeX},{AvailableSizeY}, availableSize={AvailableSizeX2},{AvailableSizeY2}",
            cachedState.AvailableSize.X, cachedState.AvailableSize.Y, availableSize.X, availableSize.Y);
        if (SizesMatch(cachedState.AvailableSize, availableSize) || cachedState.CanReuseForAnyAvailableSize)
        {
            Log.Debug("[UniformGrid] CanReuseCachedMeasure returning true: sizes match or CanReuseForAnyAvailableSize");
            return true;
        }

        Log.Debug("[UniformGrid] CanReuseCachedMeasure returning false");
        return false;
    }

    private static bool HasAvailableIndependentDesiredSize(FrameworkElement child)
    {
        Log.Debug("[UniformGrid] HasAvailableIndependentDesiredSize called with child={ChildType}", child.GetType().Name);
        var result = child switch
        {
            Button button => button.HasAvailableIndependentDesiredSizeForUniformGrid(),
            TextBlock textBlock => textBlock.HasAvailableIndependentDesiredSizeForUniformGrid(),
            _ => false
        };
        Log.Debug("[UniformGrid] HasAvailableIndependentDesiredSize returning={Result} for child={ChildType}", result, child.GetType().Name);
        return result;
    }

    private static bool SizesMatch(Vector2 left, Vector2 right)
    {
        Log.Debug("[UniformGrid] SizesMatch called with left={LeftX},{LeftY}, right={RightX},{RightY}", left.X, left.Y, right.X, right.Y);
        var result = DimensionMatches(left.X, right.X) &&
               DimensionMatches(left.Y, right.Y);
        Log.Debug("[UniformGrid] SizesMatch returning={Result}", result);
        return result;
    }

    private static bool DimensionMatches(float left, float right)
    {
        Log.Debug("[UniformGrid] DimensionMatches called with left={Left}, right={Right}", left, right);
        if (float.IsNaN(left) && float.IsNaN(right))
        {
            Log.Debug("[UniformGrid] DimensionMatches both NaN, returning true");
            return true;
        }

        if (float.IsInfinity(left) || float.IsInfinity(right))
        {
            var result = float.IsPositiveInfinity(left) == float.IsPositiveInfinity(right) &&
                   float.IsNegativeInfinity(left) == float.IsNegativeInfinity(right);
            Log.Debug("[UniformGrid] DimensionMatches infinity check result={Result}", result);
            return result;
        }

        var matches = MathF.Abs(left - right) < 0.01f;
        Log.Debug("[UniformGrid] DimensionMatches numeric comparison result={Result}, diff={Diff}", matches, MathF.Abs(left - right));
        return matches;
    }

    private static bool HasExplicitDimension(float value)
    {
        var result = !float.IsNaN(value);
        Log.Debug("[UniformGrid] HasExplicitDimension value={Value}, returning={Result}", value, result);
        return result;
    }

    private void EnsureChildMeasureStateCapacity(int childCount)
    {
        Log.Debug("[UniformGrid] EnsureChildMeasureStateCapacity called with childCount={ChildCount}, currentCount={CurrentCount}",
            childCount, _cachedChildMeasureStates.Count);
        while (_cachedChildMeasureStates.Count < childCount)
        {
            Log.Debug("[UniformGrid] EnsureChildMeasureStateCapacity adding Invalid state at index={Index}", _cachedChildMeasureStates.Count);
            _cachedChildMeasureStates.Add(ChildMeasureState.Invalid);
        }
        Log.Debug("[UniformGrid] EnsureChildMeasureStateCapacity completed, finalCount={Count}", _cachedChildMeasureStates.Count);
    }

    private void InvalidateChildMeasureCache()
    {
        Log.Debug("[UniformGrid] InvalidateChildMeasureCache called");
        _measurableChildrenDirty = true;
        Log.Debug("[UniformGrid] InvalidateChildMeasureCache _measurableChildrenDirty=true, clearing _measurableChildren");
        _measurableChildren.Clear();
        _cachedChildMeasureStates.Clear();
        Log.Debug("[UniformGrid] InvalidateChildMeasureCache cleared _cachedChildMeasureStates");
        _hasCachedAggregateMeasureState = false;
        Log.Debug("[UniformGrid] InvalidateChildMeasureCache completed");
    }

    internal static UniformGridTimingSnapshot GetTimingSnapshotForTests()
    {
        Log.Information("[UniformGrid] GetTimingSnapshotForTests called");
        return new UniformGridTimingSnapshot(
            _measureOverrideElapsedTicks,
            _arrangeOverrideElapsedTicks,
            _measureChildrenCacheElapsedTicks,
            _measureDimensionResolutionElapsedTicks,
            _measureAggregateCheckElapsedTicks,
            _measureChildLoopElapsedTicks,
            _measureChildMeasureElapsedTicks,
            _measureChildrenCacheRefreshCount,
            _measureAggregateReuseHitCount,
            _measureAggregateReuseMissCount,
            _measureChildReuseCount,
            _measureChildMeasureCount);
    }

    internal static void ResetTimingForTests()
    {
        Log.Information("[UniformGrid] ResetTimingForTests called");
        _measureOverrideElapsedTicks = 0;
        _arrangeOverrideElapsedTicks = 0;
        _measureChildrenCacheElapsedTicks = 0;
        _measureDimensionResolutionElapsedTicks = 0;
        _measureAggregateCheckElapsedTicks = 0;
        _measureChildLoopElapsedTicks = 0;
        _measureChildMeasureElapsedTicks = 0;
        _measureChildrenCacheRefreshCount = 0;
        _measureAggregateReuseHitCount = 0;
        _measureAggregateReuseMissCount = 0;
        _measureChildReuseCount = 0;
        _measureChildMeasureCount = 0;
        Log.Information("[UniformGrid] ResetTimingForTests completed");
    }

    private readonly record struct AggregateMeasureState(
        int Rows,
        int Columns,
        Vector2 DesiredSize,
        bool AllChildrenAvailableIndependent);

    private readonly record struct ChildMeasureState(
        bool IsValid,
        Vector2 AvailableSize,
        Vector2 DesiredSize,
        bool HasExplicitWidth,
        bool HasExplicitHeight,
        bool HasAvailableIndependentDesiredSize)
    {
        public static ChildMeasureState Invalid => new(
            false,
            Vector2.Zero,
            Vector2.Zero,
            false,
            false,
            false);

        public bool CanReuseForAnyAvailableSize =>
            (HasExplicitWidth || HasAvailableIndependentDesiredSize) &&
            (HasExplicitHeight || HasAvailableIndependentDesiredSize);
    }
}

internal readonly record struct UniformGridTimingSnapshot(
    long MeasureOverrideElapsedTicks,
    long ArrangeOverrideElapsedTicks,
    long MeasureChildrenCacheElapsedTicks,
    long MeasureDimensionResolutionElapsedTicks,
    long MeasureAggregateCheckElapsedTicks,
    long MeasureChildLoopElapsedTicks,
    long MeasureChildMeasureElapsedTicks,
    int MeasureChildrenCacheRefreshCount,
    int MeasureAggregateReuseHitCount,
    int MeasureAggregateReuseMissCount,
    int MeasureChildReuseCount,
    int MeasureChildMeasureCount);
