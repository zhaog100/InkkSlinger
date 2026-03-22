using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class VirtualizingStackPanel : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<VirtualizingStackPanel>();

    private uint _childOrderVersion;
    private uint _lastMeasuredChildOrderVersion;
    private uint _lastArrangedChildOrderVersion;
    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(VirtualizingStackPanel),
            new FrameworkPropertyMetadata(
                Orientation.Vertical,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty IsVirtualizingProperty =
        DependencyProperty.RegisterAttached(
            nameof(IsVirtualizing),
            typeof(bool),
            typeof(VirtualizingStackPanel),
            new FrameworkPropertyMetadata(
                true,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty VirtualizationModeProperty =
        DependencyProperty.RegisterAttached(
            nameof(VirtualizationMode),
            typeof(VirtualizationMode),
            typeof(VirtualizingStackPanel),
            new FrameworkPropertyMetadata(
                VirtualizationMode.Standard,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty CacheLengthProperty =
        DependencyProperty.RegisterAttached(
            nameof(CacheLength),
            typeof(float),
            typeof(VirtualizingStackPanel),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public static readonly DependencyProperty CacheLengthUnitProperty =
        DependencyProperty.RegisterAttached(
            nameof(CacheLengthUnit),
            typeof(VirtualizationCacheLengthUnit),
            typeof(VirtualizingStackPanel),
            new FrameworkPropertyMetadata(
                VirtualizationCacheLengthUnit.Page,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    private readonly List<float> _primarySizes = new();
    private readonly List<float> _secondarySizes = new();
    private readonly List<float> _startOffsets = new();

    private float _averagePrimarySize = 28f;
    private float _maxSecondarySize;
    private float _extentWidth;
    private float _extentHeight;
    private float _viewportWidth;
    private float _viewportHeight;
    private float _horizontalOffset;
    private float _verticalOffset;

    private bool _startOffsetsDirty = true;
    private bool _isVirtualizationActive;
    private bool _relayoutQueuedFromOffset;
    private int _lastMeasuredFirst = -1;
    private int _lastMeasuredLast = -1;
    private int _lastArrangedFirst = -1;
    private int _lastArrangedLast = -1;
    private Vector2 _lastArrangeSize;
    private Vector2 _lastArrangeOrigin;
    private bool _hasArrangedRange;

    public Orientation Orientation
    {
        get => GetValue<Orientation>(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    public bool IsVirtualizing
    {
        get => GetIsVirtualizing(this);
        set => SetIsVirtualizing(this, value);
    }

    public VirtualizationMode VirtualizationMode
    {
        get => GetVirtualizationMode(this);
        set => SetVirtualizationMode(this, value);
    }

    public float CacheLength
    {
        get => GetCacheLength(this);
        set => SetCacheLength(this, value);
    }

    public VirtualizationCacheLengthUnit CacheLengthUnit
    {
        get => GetCacheLengthUnit(this);
        set => SetCacheLengthUnit(this, value);
    }

    public int FirstRealizedIndex { get; private set; } = -1;

    public int LastRealizedIndex { get; private set; } = -1;

    public int RealizedChildrenCount { get; private set; }

    public bool IsVirtualizationActive => _isVirtualizationActive;

    public float ExtentWidth => _extentWidth;

    public float ExtentHeight => _extentHeight;

    public float ViewportWidth => _viewportWidth;

    public float ViewportHeight => _viewportHeight;

    public float HorizontalOffset => _horizontalOffset;

    public float VerticalOffset => _verticalOffset;

    public static bool GetIsVirtualizing(UIElement element)
    {
        Log.Debug("[VirtualizingStackPanel] GetIsVirtualizing called for element={ElementType}", element?.GetType().Name ?? "null");
        var result = element.GetValue<bool>(IsVirtualizingProperty);
        Log.Debug("[VirtualizingStackPanel] GetIsVirtualizing returning={Value}", result);
        return result;
    }

    public static void SetIsVirtualizing(UIElement element, bool value)
    {
        Log.Debug("[VirtualizingStackPanel] SetIsVirtualizing element={ElementType} value={Value}", element?.GetType().Name ?? "null", value);
        element.SetValue(IsVirtualizingProperty, value);
    }

    public static VirtualizationMode GetVirtualizationMode(UIElement element)
    {
        Log.Debug("[VirtualizingStackPanel] GetVirtualizationMode called for element={ElementType}", element?.GetType().Name ?? "null");
        var result = element.GetValue<VirtualizationMode>(VirtualizationModeProperty);
        Log.Debug("[VirtualizingStackPanel] GetVirtualizationMode returning={Mode}", result);
        return result;
    }

    public static void SetVirtualizationMode(UIElement element, VirtualizationMode value)
    {
        Log.Debug("[VirtualizingStackPanel] SetVirtualizationMode element={ElementType} value={Mode}", element?.GetType().Name ?? "null", value);
        element.SetValue(VirtualizationModeProperty, value);
    }

    public static float GetCacheLength(UIElement element)
    {
        Log.Debug("[VirtualizingStackPanel] GetCacheLength called for element={ElementType}", element?.GetType().Name ?? "null");
        var result = element.GetValue<float>(CacheLengthProperty);
        Log.Debug("[VirtualizingStackPanel] GetCacheLength returning={CacheLength}", result);
        return result;
    }

    public static void SetCacheLength(UIElement element, float value)
    {
        Log.Debug("[VirtualizingStackPanel] SetCacheLength element={ElementType} value={CacheLength}", element?.GetType().Name ?? "null", value);
        element.SetValue(CacheLengthProperty, value);
    }

    public static VirtualizationCacheLengthUnit GetCacheLengthUnit(UIElement element)
    {
        Log.Debug("[VirtualizingStackPanel] GetCacheLengthUnit called for element={ElementType}", element?.GetType().Name ?? "null");
        var result = element.GetValue<VirtualizationCacheLengthUnit>(CacheLengthUnitProperty);
        Log.Debug("[VirtualizingStackPanel] GetCacheLengthUnit returning={Unit}", result);
        return result;
    }

    public static void SetCacheLengthUnit(UIElement element, VirtualizationCacheLengthUnit value)
    {
        Log.Debug("[VirtualizingStackPanel] SetCacheLengthUnit element={ElementType} value={Unit}", element?.GetType().Name ?? "null", value);
        element.SetValue(CacheLengthUnitProperty, value);
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[VirtualizingStackPanel] GetVisualChildren called, IsVirtualizationActive={IsActive} FirstRealizedIndex={First} LastRealizedIndex={Last}",
            _isVirtualizationActive, FirstRealizedIndex, LastRealizedIndex);

        if (!_isVirtualizationActive || FirstRealizedIndex < 0 || LastRealizedIndex < FirstRealizedIndex)
        {
            Log.Debug("[VirtualizingStackPanel] GetVisualChildren exiting early: virtualization inactive or invalid range, yielding all {Count} children",
                Children.Count);
            foreach (var child in Children)
            {
                yield return child;
            }

            yield break;
        }

        var first = Math.Max(0, FirstRealizedIndex);
        var last = Math.Min(Children.Count - 1, LastRealizedIndex);
        Log.Debug("[VirtualizingStackPanel] GetVisualChildren yielding realized range first={First} last={Last}", first, last);
        for (var i = first; i <= last; i++)
        {
            yield return Children[i];
        }
    }

    public override void AddChild(UIElement child)
    {
        Log.Debug("[VirtualizingStackPanel] AddChild called with child={ChildType}", child?.GetType().Name ?? "null");
        var countBefore = Children.Count;
        base.AddChild(child);
        if (Children.Count != countBefore)
        {
            Log.Information("[VirtualizingStackPanel] AddChild succeeded, childCount changed from {CountBefore} to {CountAfter}",
                countBefore, Children.Count);
            OnChildOrderChanged();
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] AddChild did not change child count, skipping OnChildOrderChanged");
        }
    }

    public override void InsertChild(int index, UIElement child)
    {
        Log.Debug("[VirtualizingStackPanel] InsertChild called index={Index} child={ChildType}", index, child?.GetType().Name ?? "null");
        var countBefore = Children.Count;
        base.InsertChild(index, child);
        if (Children.Count != countBefore)
        {
            Log.Information("[VirtualizingStackPanel] InsertChild succeeded, childCount changed from {CountBefore} to {CountAfter}",
                countBefore, Children.Count);
            OnChildOrderChanged();
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] InsertChild did not change child count, skipping OnChildOrderChanged");
        }
    }

    public override bool RemoveChild(UIElement child)
    {
        Log.Debug("[VirtualizingStackPanel] RemoveChild called with child={ChildType}", child?.GetType().Name ?? "null");
        var removed = base.RemoveChild(child);
        if (removed)
        {
            Log.Information("[VirtualizingStackPanel] RemoveChild succeeded for child={ChildType}", child?.GetType().Name ?? "null");
            OnChildOrderChanged();
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] RemoveChild returned false, child was not found");
        }

        return removed;
    }

    public override bool RemoveChildAt(int index)
    {
        Log.Debug("[VirtualizingStackPanel] RemoveChildAt called index={Index}", index);
        var removed = base.RemoveChildAt(index);
        if (removed)
        {
            Log.Information("[VirtualizingStackPanel] RemoveChildAt succeeded at index={Index}", index);
            OnChildOrderChanged();
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] RemoveChildAt returned false at index={Index}", index);
        }

        return removed;
    }

    public override bool MoveChildRange(int oldIndex, int count, int newIndex)
    {
        Log.Debug("[VirtualizingStackPanel] MoveChildRange called oldIndex={OldIndex} count={Count} newIndex={NewIndex}", oldIndex, count, newIndex);
        var moved = base.MoveChildRange(oldIndex, count, newIndex);
        if (moved)
        {
            Log.Information("[VirtualizingStackPanel] MoveChildRange succeeded oldIndex={OldIndex} count={Count} newIndex={NewIndex}", oldIndex, count, newIndex);
            OnChildOrderChanged();
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] MoveChildRange returned false");
        }

        return moved;
    }

    internal override int GetVisualChildCountForTraversal()
    {
        Log.Debug("[VirtualizingStackPanel] GetVisualChildCountForTraversal called, IsVirtualizationActive={IsActive}", _isVirtualizationActive);

        if (!_isVirtualizationActive || FirstRealizedIndex < 0 || LastRealizedIndex < FirstRealizedIndex)
        {
            Log.Debug("[VirtualizingStackPanel] GetVisualChildCountForTraversal returning all children count={Count}", Children.Count);
            return Children.Count;
        }

        var first = Math.Max(0, FirstRealizedIndex);
        var last = Math.Min(Children.Count - 1, LastRealizedIndex);
        var result = Math.Max(0, last - first + 1);
        Log.Debug("[VirtualizingStackPanel] GetVisualChildCountForTraversal returning realized count={Count} (first={First} last={Last})",
            result, first, last);
        return result;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[VirtualizingStackPanel] GetVisualChildAtForTraversal called index={Index}", index);

        if (!_isVirtualizationActive || FirstRealizedIndex < 0 || LastRealizedIndex < FirstRealizedIndex)
        {
            Log.Debug("[VirtualizingStackPanel] GetVisualChildAtForTraversal: virtualization inactive, accessing Children[{Index}]", index);
            if ((uint)index < (uint)Children.Count)
            {
                var child = Children[index];
                Log.Debug("[VirtualizingStackPanel] GetVisualChildAtForTraversal returning child={ChildType} at index={Index}",
                    child?.GetType().Name ?? "null", index);
                return child;
            }

            Log.Error("[VirtualizingStackPanel] GetVisualChildAtForTraversal index out of range: {Index} >= {Count}", index, Children.Count);
            throw new ArgumentOutOfRangeException(nameof(index));
        }

        var first = Math.Max(0, FirstRealizedIndex);
        var last = Math.Min(Children.Count - 1, LastRealizedIndex);
        var count = Math.Max(0, last - first + 1);
        if ((uint)index < (uint)count)
        {
            var child = Children[first + index];
            Log.Debug("[VirtualizingStackPanel] GetVisualChildAtForTraversal returning child={ChildType} at realized index={RealizedIndex} (visual index={VisualIndex})",
                child?.GetType().Name ?? "null", first + index, index);
            return child;
        }

        Log.Error("[VirtualizingStackPanel] GetVisualChildAtForTraversal index out of range: {Index} >= {Count}", index, count);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[VirtualizingStackPanel] GetLogicalChildren called, IsVirtualizationActive={IsActive}", _isVirtualizationActive);

        if (!_isVirtualizationActive || FirstRealizedIndex < 0 || LastRealizedIndex < FirstRealizedIndex)
        {
            Log.Debug("[VirtualizingStackPanel] GetLogicalChildren: virtualization inactive, yielding all {Count} children", Children.Count);
            foreach (var child in Children)
            {
                yield return child;
            }

            yield break;
        }

        var first = Math.Max(0, FirstRealizedIndex);
        var last = Math.Min(Children.Count - 1, LastRealizedIndex);
        Log.Debug("[VirtualizingStackPanel] GetLogicalChildren yielding realized range first={First} last={Last}", first, last);
        for (var i = first; i <= last; i++)
        {
            yield return Children[i];
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Information("[VirtualizingStackPanel] MeasureOverride entered availableSize={AvailableSize}", availableSize);
        _relayoutQueuedFromOffset = false;
        EnsureCacheLength();

        if (Children.Count == 0)
        {
            Log.Information("[VirtualizingStackPanel] MeasureOverride: no children, returning zero extent");
            SetRealization(-1, -1);
            _isVirtualizationActive = false;
            _maxSecondarySize = 0f;
            _extentWidth = 0f;
            _extentHeight = 0f;
            _viewportWidth = 0f;
            _viewportHeight = 0f;
            CoerceOffsets();
            return Vector2.Zero;
        }

        var context = ResolveViewportContext(availableSize);
        _isVirtualizationActive = IsVirtualizationActiveContext(context);
        Log.Debug("[VirtualizingStackPanel] MeasureOverride: virtualization context resolved, IsVirtualizationActive={IsActive}", _isVirtualizationActive);

        if (!_isVirtualizationActive)
        {
            Log.Information("[VirtualizingStackPanel] MeasureOverride: virtualization inactive, measuring all children");
            var result = MeasureAllChildren(availableSize);
            Log.Information("[VirtualizingStackPanel] MeasureOverride exiting (non-virtualized) desired={Desired}", result);
            return result;
        }

        var first = ResolveStartIndex(context.StartOffset);
        var last = ResolveEndIndex(context.EndOffset, first);
        Log.Debug("[VirtualizingStackPanel] MeasureOverride: resolved range first={First} last={Last}", first, last);

        var canReuseMeasuredRange = first == _lastMeasuredFirst &&
                                    last == _lastMeasuredLast &&
                                    _lastMeasuredChildOrderVersion == _childOrderVersion &&
                                    !RangeNeedsMeasure(first, last);
        if (!canReuseMeasuredRange)
        {
            Log.Debug("[VirtualizingStackPanel] MeasureOverride: cannot reuse measured range, measuring range first={First} last={Last}", first, last);
            MeasureRange(availableSize, first, last);
            _lastMeasuredFirst = first;
            _lastMeasuredLast = last;
            _lastMeasuredChildOrderVersion = _childOrderVersion;
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] MeasureOverride: reusing previous measured range first={First} last={Last}", first, last);
        }

        SetRealization(first, last);

        var extentPrimary = GetTotalPrimarySize();
        var extentSecondary = ResolveExtentSecondary(availableSize);

        var desired = Orientation == Orientation.Vertical
            ? new Vector2(extentSecondary, extentPrimary)
            : new Vector2(extentPrimary, extentSecondary);
        Log.Debug("[VirtualizingStackPanel] MeasureOverride: extentPrimary={ExtentPrimary} extentSecondary={ExtentSecondary} desired={Desired}",
            extentPrimary, extentSecondary, desired);

        UpdateScrollDataFromMeasure(availableSize, desired);
        Log.Information("[VirtualizingStackPanel] MeasureOverride exiting desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Information("[VirtualizingStackPanel] ArrangeOverride entered finalSize={FinalSize}", finalSize);

        if (Children.Count == 0)
        {
            Log.Information("[VirtualizingStackPanel] ArrangeOverride: no children, setting empty realization");
            SetRealization(-1, -1);
            _isVirtualizationActive = false;
            _extentWidth = 0f;
            _extentHeight = 0f;
            _viewportWidth = MathF.Max(0f, finalSize.X);
            _viewportHeight = MathF.Max(0f, finalSize.Y);
            CoerceOffsets();
            return finalSize;
        }

        var context = ResolveViewportContext(finalSize);
        _isVirtualizationActive = IsVirtualizationActiveContext(context);
        Log.Debug("[VirtualizingStackPanel] ArrangeOverride: IsVirtualizationActive={IsActive}", _isVirtualizationActive);

        if (_isVirtualizationActive)
        {
            var first = ResolveStartIndex(context.StartOffset);
            var last = ResolveEndIndex(context.EndOffset, first);
            Log.Debug("[VirtualizingStackPanel] ArrangeOverride: virtualized range first={First} last={Last}", first, last);

            SetRealization(first, last);
            var currentOrigin = new Vector2(LayoutSlot.X, LayoutSlot.Y);
            var canReuseArrangeRange = _hasArrangedRange &&
                                       first == _lastArrangedFirst &&
                                       last == _lastArrangedLast &&
                                       _lastArrangedChildOrderVersion == _childOrderVersion &&
                                       AreClose(_lastArrangeSize.X, finalSize.X) &&
                                       AreClose(_lastArrangeSize.Y, finalSize.Y) &&
                                       AreClose(_lastArrangeOrigin.X, currentOrigin.X) &&
                                       AreClose(_lastArrangeOrigin.Y, currentOrigin.Y) &&
                                       !RangeNeedsArrange(first, last);
            if (!canReuseArrangeRange)
            {
                Log.Information("[VirtualizingStackPanel] ArrangeOverride: arranging range first={First} last={Last}", first, last);
                ArrangeRange(finalSize, first, last);
                _hasArrangedRange = true;
                _lastArrangedFirst = first;
                _lastArrangedLast = last;
                _lastArrangeSize = finalSize;
                _lastArrangeOrigin = currentOrigin;
                _lastArrangedChildOrderVersion = _childOrderVersion;
            }
            else
            {
                Log.Debug("[VirtualizingStackPanel] ArrangeOverride: reusing previous arranged range first={First} last={Last}", first, last);
            }
        }
        else
        {
            Log.Information("[VirtualizingStackPanel] ArrangeOverride: not virtualizing, arranging all children");
            SetRealization(0, Children.Count - 1);
            ArrangeRange(finalSize, 0, Children.Count - 1);
            _hasArrangedRange = true;
            _lastArrangedFirst = 0;
            _lastArrangedLast = Children.Count - 1;
            _lastArrangeSize = finalSize;
            _lastArrangeOrigin = new Vector2(LayoutSlot.X, LayoutSlot.Y);
            _lastArrangedChildOrderVersion = _childOrderVersion;
        }

        UpdateViewportFromFinalSize(finalSize);
        Log.Information("[VirtualizingStackPanel] ArrangeOverride exiting finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[VirtualizingStackPanel] OnVisualParentChanged oldParent={OldParentType} newParent={NewParentType}",
            oldParent?.GetType().Name ?? "null", newParent?.GetType().Name ?? "null");
        base.OnVisualParentChanged(oldParent, newParent);
        InvalidateMeasure();
        Log.Debug("[VirtualizingStackPanel] OnVisualParentChanged completed, InvalidateMeasure queued");
    }

    protected override void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[VirtualizingStackPanel] OnLogicalParentChanged oldParent={OldParentType} newParent={NewParentType}",
            oldParent?.GetType().Name ?? "null", newParent?.GetType().Name ?? "null");
        base.OnLogicalParentChanged(oldParent, newParent);
        InvalidateMeasure();
        Log.Debug("[VirtualizingStackPanel] OnLogicalParentChanged completed, InvalidateMeasure queued");
    }

    protected override bool TryGetLocalRenderTransform(out Matrix transform, out Matrix inverseTransform)
    {
        Log.Debug("[VirtualizingStackPanel] TryGetLocalRenderTransform called");

        var hasBaseTransform = base.TryGetLocalRenderTransform(out var baseTransform, out var baseInverseTransform);
        var ancestorScrollViewer = FindAncestorScrollViewer();
        if (ancestorScrollViewer != null)
        {
            Log.Debug("[VirtualizingStackPanel] TryGetLocalRenderTransform: found ancestor ScrollViewer, using base transform");
            transform = baseTransform;
            inverseTransform = baseInverseTransform;
            return hasBaseTransform;
        }

        var offsetX = -HorizontalOffset;
        var offsetY = -VerticalOffset;
        if (AreClose(offsetX, 0f) && AreClose(offsetY, 0f))
        {
            Log.Debug("[VirtualizingStackPanel] TryGetLocalRenderTransform: offset is zero, using base transform");
            transform = baseTransform;
            inverseTransform = baseInverseTransform;
            return hasBaseTransform;
        }

        Log.Debug("[VirtualizingStackPanel] TryGetLocalRenderTransform: applying scroll offset offsetX={OffsetX} offsetY={OffsetY}", offsetX, offsetY);
        var localScrollTransform = Matrix.CreateTranslation(offsetX, offsetY, 0f);
        var localScrollInverseTransform = Matrix.CreateTranslation(-offsetX, -offsetY, 0f);
        var result = TryComposeLocalTransforms(
            hasPrimaryTransform: localScrollTransform != Matrix.Identity,
            primaryTransform: localScrollTransform,
            primaryInverse: localScrollInverseTransform,
            hasSecondaryTransform: hasBaseTransform,
            secondaryTransform: baseTransform,
            secondaryInverse: baseInverseTransform,
            out transform,
            out inverseTransform);
        Log.Debug("[VirtualizingStackPanel] TryGetLocalRenderTransform returning={Result}", result);
        return result;
    }

    public void LineUp()
    {
        Log.Debug("[VirtualizingStackPanel] LineUp called, VerticalOffset={VerticalOffset} _averagePrimarySize={AvgPrimarySize}",
            VerticalOffset, _averagePrimarySize);
        SetVerticalOffset(VerticalOffset - MathF.Max(1f, _averagePrimarySize));
    }

    public void LineDown()
    {
        Log.Debug("[VirtualizingStackPanel] LineDown called, VerticalOffset={VerticalOffset} _averagePrimarySize={AvgPrimarySize}",
            VerticalOffset, _averagePrimarySize);
        SetVerticalOffset(VerticalOffset + MathF.Max(1f, _averagePrimarySize));
    }

    public void LineLeft()
    {
        Log.Debug("[VirtualizingStackPanel] LineLeft called, HorizontalOffset={HorizontalOffset} _averagePrimarySize={AvgPrimarySize}",
            HorizontalOffset, _averagePrimarySize);
        SetHorizontalOffset(HorizontalOffset - MathF.Max(1f, _averagePrimarySize));
    }

    public void LineRight()
    {
        Log.Debug("[VirtualizingStackPanel] LineRight called, HorizontalOffset={HorizontalOffset} _averagePrimarySize={AvgPrimarySize}",
            HorizontalOffset, _averagePrimarySize);
        SetHorizontalOffset(HorizontalOffset + MathF.Max(1f, _averagePrimarySize));
    }

    public void PageUp()
    {
        Log.Debug("[VirtualizingStackPanel] PageUp called, VerticalOffset={VerticalOffset} ViewportHeight={ViewportHeight}",
            VerticalOffset, ViewportHeight);
        SetVerticalOffset(VerticalOffset - MathF.Max(1f, ViewportHeight));
    }

    public void PageDown()
    {
        Log.Debug("[VirtualizingStackPanel] PageDown called, VerticalOffset={VerticalOffset} ViewportHeight={ViewportHeight}",
            VerticalOffset, ViewportHeight);
        SetVerticalOffset(VerticalOffset + MathF.Max(1f, ViewportHeight));
    }

    public void PageLeft()
    {
        Log.Debug("[VirtualizingStackPanel] PageLeft called, HorizontalOffset={HorizontalOffset} ViewportWidth={ViewportWidth}",
            HorizontalOffset, ViewportWidth);
        SetHorizontalOffset(HorizontalOffset - MathF.Max(1f, ViewportWidth));
    }

    public void PageRight()
    {
        Log.Debug("[VirtualizingStackPanel] PageRight called, HorizontalOffset={HorizontalOffset} ViewportWidth={ViewportWidth}",
            HorizontalOffset, ViewportWidth);
        SetHorizontalOffset(HorizontalOffset + MathF.Max(1f, ViewportWidth));
    }

    public void MouseWheelUp()
    {
        Log.Debug("[VirtualizingStackPanel] MouseWheelUp called, delegating to LineUp");
        LineUp();
    }

    public void MouseWheelDown()
    {
        Log.Debug("[VirtualizingStackPanel] MouseWheelDown called, delegating to LineDown");
        LineDown();
    }

    public void MouseWheelLeft()
    {
        Log.Debug("[VirtualizingStackPanel] MouseWheelLeft called, delegating to LineLeft");
        LineLeft();
    }

    public void MouseWheelRight()
    {
        Log.Debug("[VirtualizingStackPanel] MouseWheelRight called, delegating to LineRight");
        LineRight();
    }

    public void SetHorizontalOffset(float offset)
    {
        Log.Debug("[VirtualizingStackPanel] SetHorizontalOffset called offset={Offset}", offset);
        var next = MathF.Max(0f, MathF.Min(MaxHorizontalOffset(), offset));
        if (AreClose(next, _horizontalOffset))
        {
            Log.Debug("[VirtualizingStackPanel] SetHorizontalOffset: clamped offset {Next} equals current {Current}, early return",
                next, _horizontalOffset);
            return;
        }

        var oldOffset = _horizontalOffset;
        _horizontalOffset = next;
        Log.Debug("[VirtualizingStackPanel] SetHorizontalOffset: changed from {OldOffset} to {NewOffset}", oldOffset, _horizontalOffset);

        if (ShouldRelayoutForOffsetChange(oldOffset, next, isVertical: false))
        {
            if (!_relayoutQueuedFromOffset)
            {
                Log.Debug("[VirtualizingStackPanel] SetHorizontalOffset: queuing relayout for offset change");
                _relayoutQueuedFromOffset = true;
                InvalidateMeasure();
                InvalidateArrange();
            }
            else
            {
                Log.Debug("[VirtualizingStackPanel] SetHorizontalOffset: relayout already queued, skipping");
            }
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] SetHorizontalOffset: no relayout needed, invalidating visual only");
            InvalidateVisual();
        }
    }

    internal bool RequiresMeasureForViewerOwnedOffsetChange(
        float oldHorizontalOffset,
        float newHorizontalOffset,
        float oldVerticalOffset,
        float newVerticalOffset)
    {
        Log.Debug("[VirtualizingStackPanel] RequiresMeasureForViewerOwnedOffsetChange oldH={OldH} newH={NewH} oldV={OldV} newV={NewV}",
            oldHorizontalOffset, newHorizontalOffset, oldVerticalOffset, newVerticalOffset);
        var result = Orientation == Orientation.Vertical
            ? ShouldRelayoutForOffsetChange(oldVerticalOffset, newVerticalOffset, isVertical: true)
            : ShouldRelayoutForOffsetChange(oldHorizontalOffset, newHorizontalOffset, isVertical: false);
        Log.Debug("[VirtualizingStackPanel] RequiresMeasureForViewerOwnedOffsetChange returning={Result}", result);
        return result;
    }

    public void SetVerticalOffset(float offset)
    {
        Log.Debug("[VirtualizingStackPanel] SetVerticalOffset called offset={Offset}", offset);
        var next = MathF.Max(0f, MathF.Min(MaxVerticalOffset(), offset));
        if (AreClose(next, _verticalOffset))
        {
            Log.Debug("[VirtualizingStackPanel] SetVerticalOffset: clamped offset {Next} equals current {Current}, early return",
                next, _verticalOffset);
            return;
        }

        var oldOffset = _verticalOffset;
        _verticalOffset = next;
        Log.Debug("[VirtualizingStackPanel] SetVerticalOffset: changed from {OldOffset} to {NewOffset}", oldOffset, _verticalOffset);

        if (ShouldRelayoutForOffsetChange(oldOffset, next, isVertical: true))
        {
            if (!_relayoutQueuedFromOffset)
            {
                Log.Debug("[VirtualizingStackPanel] SetVerticalOffset: queuing relayout for offset change");
                _relayoutQueuedFromOffset = true;
                InvalidateMeasure();
                InvalidateArrange();
            }
            else
            {
                Log.Debug("[VirtualizingStackPanel] SetVerticalOffset: relayout already queued, skipping");
            }
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] SetVerticalOffset: no relayout needed, invalidating visual only");
            InvalidateVisual();
        }
    }

    public LayoutRect MakeVisible(UIElement visual, LayoutRect rectangle)
    {
        Log.Debug("[VirtualizingStackPanel] MakeVisible called visual={VisualType} rectangle={Rectangle}", visual?.GetType().Name ?? "null", rectangle);

        if (Orientation == Orientation.Vertical)
        {
            var start = rectangle.Y;
            var end = rectangle.Y + rectangle.Height;
            Log.Debug("[VirtualizingStackPanel] MakeVisible (Vertical): start={Start} end={End} VerticalOffset={VOffset} ViewportHeight={VHeight}",
                start, end, VerticalOffset, ViewportHeight);

            if (start < VerticalOffset)
            {
                Log.Information("[VirtualizingStackPanel] MakeVisible (Vertical): scrolling up to start={Start}", start);
                SetVerticalOffset(start);
            }
            else if (end > VerticalOffset + ViewportHeight)
            {
                Log.Information("[VirtualizingStackPanel] MakeVisible (Vertical): scrolling down so end={End} is visible", end);
                SetVerticalOffset(end - ViewportHeight);
            }
            else
            {
                Log.Debug("[VirtualizingStackPanel] MakeVisible (Vertical): item already visible, no scroll needed");
            }
        }
        else
        {
            var start = rectangle.X;
            var end = rectangle.X + rectangle.Width;
            Log.Debug("[VirtualizingStackPanel] MakeVisible (Horizontal): start={Start} end={End} HorizontalOffset={HOffset} ViewportWidth={VWidth}",
                start, end, HorizontalOffset, ViewportWidth);

            if (start < HorizontalOffset)
            {
                Log.Information("[VirtualizingStackPanel] MakeVisible (Horizontal): scrolling left to start={Start}", start);
                SetHorizontalOffset(start);
            }
            else if (end > HorizontalOffset + ViewportWidth)
            {
                Log.Information("[VirtualizingStackPanel] MakeVisible (Horizontal): scrolling right so end={End} is visible", end);
                SetHorizontalOffset(end - ViewportWidth);
            }
            else
            {
                Log.Debug("[VirtualizingStackPanel] MakeVisible (Horizontal): item already visible, no scroll needed");
            }
        }

        return rectangle;
    }

    private void ArrangeRange(Vector2 finalSize, int firstIndex, int lastIndex)
    {
        Log.Debug("[VirtualizingStackPanel] ArrangeRange called finalSize={FinalSize} firstIndex={First} lastIndex={Last}",
            finalSize, firstIndex, lastIndex);
        EnsureStartOffsets();

        var first = Math.Max(0, firstIndex);
        var last = Math.Min(Children.Count - 1, lastIndex);
        Log.Debug("[VirtualizingStackPanel] ArrangeRange: clamped to first={First} last={Last}", first, last);

        for (var i = first; i <= last; i++)
        {
            if (Children[i] is not FrameworkElement child)
            {
                Log.Debug("[VirtualizingStackPanel] ArrangeRange: child at index={Index} is not FrameworkElement, skipping", i);
                continue;
            }

            var primary = ResolvePrimarySizeForArrange(child, i);
            var start = _startOffsets[i];

            if (Orientation == Orientation.Vertical)
            {
                Log.Debug("[VirtualizingStackPanel] ArrangeRange (Vertical): child[{Index}] arranges at layoutSlot=({X},{Y}) start={Start} primary={Primary}",
                    i, LayoutSlot.X, LayoutSlot.Y + start, start, primary);
                child.Arrange(new LayoutRect(
                    LayoutSlot.X,
                    LayoutSlot.Y + start,
                    finalSize.X,
                    primary));
            }
            else
            {
                Log.Debug("[VirtualizingStackPanel] ArrangeRange (Horizontal): child[{Index}] arranges at layoutSlot=({X},{Y}) start={Start} primary={Primary}",
                    i, LayoutSlot.X + start, LayoutSlot.Y, start, primary);
                child.Arrange(new LayoutRect(
                    LayoutSlot.X + start,
                    LayoutSlot.Y,
                    primary,
                    finalSize.Y));
            }
        }

        Log.Debug("[VirtualizingStackPanel] ArrangeRange completed for indices {First} to {Last}", first, last);
    }

    private static bool IsFinitePositive(float value)
    {
        var result = !float.IsNaN(value) && !float.IsInfinity(value) && value > 0f;
        Log.Debug("[VirtualizingStackPanel] IsFinitePositive value={Value} returning={Result}", value, result);
        return result;
    }

    private void OnChildOrderChanged()
    {
        Log.Information("[VirtualizingStackPanel] OnChildOrderChanged: incrementing childOrderVersion from {OldVersion} to {NewVersion}",
            _childOrderVersion, _childOrderVersion + 1);
        _childOrderVersion++;
        _startOffsetsDirty = true;
        _lastMeasuredFirst = -1;
        _lastMeasuredLast = -1;
        _lastArrangedFirst = -1;
        _lastArrangedLast = -1;
        _hasArrangedRange = false;
        Log.Debug("[VirtualizingStackPanel] OnChildOrderChanged: reset realized indices and measure/arrange caches");
    }

    private bool IsVirtualizationActiveContext(ViewportContext context)
    {
        var result = IsVirtualizing && IsFinitePositive(context.ViewportPrimary);
        Log.Debug("[VirtualizingStackPanel] IsVirtualizationActiveContext: IsVirtualizing={IsVirtualizing} ViewportPrimary={ViewportPrimary} returning={Result}",
            IsVirtualizing, context.ViewportPrimary, result);
        return result;
    }

    private float ResolvePrimarySizeForArrange(FrameworkElement child, int index)
    {
        var desired = Orientation == Orientation.Vertical ? child.DesiredSize.Y : child.DesiredSize.X;
        Log.Debug("[VirtualizingStackPanel] ResolvePrimarySizeForArrange child[{Index}] desired={Desired}", index, desired);

        if (desired > 0f && !float.IsNaN(desired) && !float.IsInfinity(desired))
        {
            Log.Debug("[VirtualizingStackPanel] ResolvePrimarySizeForArrange: using child desired size, caching at index={Index}", index);
            SetSizeCache(index, desired, Orientation == Orientation.Vertical ? child.DesiredSize.X : child.DesiredSize.Y);
            return desired;
        }

        var cached = _primarySizes[index];
        Log.Debug("[VirtualizingStackPanel] ResolvePrimarySizeForArrange: desired invalid, using cached primarySize={Cached} at index={Index}", cached, index);
        return _primarySizes[index];
    }

    private Vector2 MeasureAllChildren(Vector2 availableSize)
    {
        Log.Information("[VirtualizingStackPanel] MeasureAllChildren called availableSize={AvailableSize}", availableSize);
        var desiredPrimary = 0f;
        var desiredSecondary = 0f;
        var measuredPrimaryTotal = 0f;
        var measuredPrimaryCount = 0;

        var childConstraint = GetChildConstraint(availableSize);
        Log.Debug("[VirtualizingStackPanel] MeasureAllChildren: childConstraint={Constraint}", childConstraint);

        for (var i = 0; i < Children.Count; i++)
        {
            if (Children[i] is not FrameworkElement child)
            {
                Log.Debug("[VirtualizingStackPanel] MeasureAllChildren: child[{Index}] is not FrameworkElement, skipping", i);
                continue;
            }

            child.Measure(childConstraint);

            var childPrimary = Orientation == Orientation.Vertical ? child.DesiredSize.Y : child.DesiredSize.X;
            var childSecondary = Orientation == Orientation.Vertical ? child.DesiredSize.X : child.DesiredSize.Y;

            if (childPrimary <= 0f || float.IsNaN(childPrimary) || float.IsInfinity(childPrimary))
            {
                Log.Debug("[VirtualizingStackPanel] MeasureAllChildren: child[{Index}] primary={ChildPrimary} invalid, using averagePrimarySize={Avg}",
                    i, childPrimary, _averagePrimarySize);
                childPrimary = MathF.Max(1f, _averagePrimarySize);
            }

            SetSizeCache(i, childPrimary, childSecondary);

            desiredPrimary += childPrimary;
            desiredSecondary = MathF.Max(desiredSecondary, childSecondary);
            measuredPrimaryTotal += childPrimary;
            measuredPrimaryCount++;
        }

        if (measuredPrimaryCount > 0)
        {
            _averagePrimarySize = MathF.Max(1f, measuredPrimaryTotal / measuredPrimaryCount);
            Log.Debug("[VirtualizingStackPanel] MeasureAllChildren: updated _averagePrimarySize={AvgPrimarySize} from {Total}/{Count}",
                _averagePrimarySize, measuredPrimaryTotal, measuredPrimaryCount);
        }

        _maxSecondarySize = desiredSecondary;
        SetRealization(0, Children.Count - 1);

        var result = Orientation == Orientation.Vertical
            ? new Vector2(desiredSecondary, desiredPrimary)
            : new Vector2(desiredPrimary, desiredSecondary);
        Log.Information("[VirtualizingStackPanel] MeasureAllChildren exiting desired={Desired}", result);
        return result;
    }

    private void MeasureRange(Vector2 availableSize, int first, int last)
    {
        Log.Debug("[VirtualizingStackPanel] MeasureRange called availableSize={AvailableSize} first={First} last={Last}", availableSize, first, last);
        var childConstraint = GetChildConstraint(availableSize);

        var measuredPrimaryTotal = 0f;
        var measuredPrimaryCount = 0;
        var measuredSecondaryMax = _maxSecondarySize;

        for (var i = first; i <= last; i++)
        {
            if (i < 0 || i >= Children.Count)
            {
                Log.Debug("[VirtualizingStackPanel] MeasureRange: index {Index} out of range, skipping", i);
                continue;
            }

            if (Children[i] is not FrameworkElement child)
            {
                Log.Debug("[VirtualizingStackPanel] MeasureRange: child[{Index}] is not FrameworkElement, skipping", i);
                continue;
            }

            if (child.NeedsMeasure)
            {
                Log.Debug("[VirtualizingStackPanel] MeasureRange: child[{Index}] needs measure, measuring", i);
                child.Measure(childConstraint);
            }
            else
            {
                Log.Debug("[VirtualizingStackPanel] MeasureRange: child[{Index}] does not need measure, skipping", i);
            }

            var childPrimary = Orientation == Orientation.Vertical ? child.DesiredSize.Y : child.DesiredSize.X;
            var childSecondary = Orientation == Orientation.Vertical ? child.DesiredSize.X : child.DesiredSize.Y;

            if (childPrimary <= 0f || float.IsNaN(childPrimary) || float.IsInfinity(childPrimary))
            {
                Log.Debug("[VirtualizingStackPanel] MeasureRange: child[{Index}] primary={Primary} invalid, using averagePrimarySize={Avg}",
                    i, childPrimary, _averagePrimarySize);
                childPrimary = MathF.Max(1f, _averagePrimarySize);
            }

            SetSizeCache(i, childPrimary, childSecondary);

            measuredPrimaryTotal += childPrimary;
            measuredPrimaryCount++;
            measuredSecondaryMax = MathF.Max(measuredSecondaryMax, childSecondary);
        }

        if (measuredPrimaryCount > 0)
        {
            _averagePrimarySize = MathF.Max(1f, measuredPrimaryTotal / measuredPrimaryCount);
            Log.Debug("[VirtualizingStackPanel] MeasureRange: updated _averagePrimarySize={AvgPrimarySize}", _averagePrimarySize);
        }

        _maxSecondarySize = measuredSecondaryMax;
        Log.Debug("[VirtualizingStackPanel] MeasureRange completed for indices {First} to {Last}", first, last);
    }


    private bool RangeNeedsMeasure(int first, int last)
    {
        Log.Debug("[VirtualizingStackPanel] RangeNeedsMeasure called first={First} last={Last}", first, last);
        var clampedFirst = Math.Max(0, first);
        var clampedLast = Math.Min(Children.Count - 1, last);
        for (var i = clampedFirst; i <= clampedLast; i++)
        {
            if (Children[i] is FrameworkElement child && child.NeedsMeasure)
            {
                Log.Debug("[VirtualizingStackPanel] RangeNeedsMeasure: child[{Index}] needs measure, returning true", i);
                return true;
            }
        }

        Log.Debug("[VirtualizingStackPanel] RangeNeedsMeasure: no children in range need measure, returning false");
        return false;
    }

    private bool RangeNeedsArrange(int first, int last)
    {
        Log.Debug("[VirtualizingStackPanel] RangeNeedsArrange called first={First} last={Last}", first, last);
        var clampedFirst = Math.Max(0, first);
        var clampedLast = Math.Min(Children.Count - 1, last);
        for (var i = clampedFirst; i <= clampedLast; i++)
        {
            if (Children[i] is FrameworkElement child && child.NeedsArrange)
            {
                Log.Debug("[VirtualizingStackPanel] RangeNeedsArrange: child[{Index}] needs arrange, returning true", i);
                return true;
            }
        }

        Log.Debug("[VirtualizingStackPanel] RangeNeedsArrange: no children in range need arrange, returning false");
        return false;
    }

    private bool ShouldRelayoutForOffsetChange(float oldOffset, float newOffset, bool isVertical)
    {
        Log.Debug("[VirtualizingStackPanel] ShouldRelayoutForOffsetChange oldOffset={OldOffset} newOffset={NewOffset} isVertical={IsVertical}",
            oldOffset, newOffset, isVertical);

        if ((Orientation == Orientation.Vertical) != isVertical)
        {
            Log.Debug("[VirtualizingStackPanel] ShouldRelayoutForOffsetChange: orientation mismatch, returning false");
            return false;
        }

        if (!_isVirtualizationActive || Children.Count == 0 || AreClose(oldOffset, newOffset))
        {
            Log.Debug("[VirtualizingStackPanel] ShouldRelayoutForOffsetChange: virtualization inactive, no children, or offset unchanged, returning false");
            return false;
        }

        if (RealizedChildrenCount >= Children.Count)
        {
            Log.Debug("[VirtualizingStackPanel] ShouldRelayoutForOffsetChange: all children realized, returning false");
            return false;
        }

        var viewportPrimary = isVertical ? _viewportHeight : _viewportWidth;
        if (!IsFinitePositive(viewportPrimary))
        {
            Log.Debug("[VirtualizingStackPanel] ShouldRelayoutForOffsetChange: viewportPrimary={ViewportPrimary} not finite positive, returning true",
                viewportPrimary);
            return true;
        }

        EnsureStartOffsets();
        if (FirstRealizedIndex < 0 || LastRealizedIndex < FirstRealizedIndex || _startOffsets.Count == 0)
        {
            Log.Debug("[VirtualizingStackPanel] ShouldRelayoutForOffsetChange: invalid realization state, returning true");
            return true;
        }

        var first = Math.Clamp(FirstRealizedIndex, 0, _startOffsets.Count - 1);
        var last = Math.Clamp(LastRealizedIndex, first, _startOffsets.Count - 1);
        var realizedStart = _startOffsets[first];
        var realizedEnd = _startOffsets[last] + _primarySizes[last];
        var windowStart = newOffset;
        var windowEnd = newOffset + viewportPrimary;
        var guardBand = MathF.Max(MathF.Max(1f, _averagePrimarySize) * 4f, viewportPrimary * 0.15f);
        var result = windowStart < realizedStart + guardBand || windowEnd > realizedEnd - guardBand;
        Log.Debug("[VirtualizingStackPanel] ShouldRelayoutForOffsetChange: realized=[{RealizedStart},{RealizedEnd}] window=[{WindowStart},{WindowEnd}] guardBand={GuardBand} returning={Result}",
            realizedStart, realizedEnd, windowStart, windowEnd, guardBand, result);
        return result;
    }

    private Vector2 GetChildConstraint(Vector2 availableSize)
    {
        Log.Debug("[VirtualizingStackPanel] GetChildConstraint called availableSize={AvailableSize} Orientation={Orientation}",
            availableSize, Orientation);

        if (Orientation == Orientation.Vertical)
        {
            var result = new Vector2(availableSize.X, float.PositiveInfinity);
            Log.Debug("[VirtualizingStackPanel] GetChildConstraint (Vertical) returning={Result}", result);
            return result;
        }

        var resultH = new Vector2(float.PositiveInfinity, availableSize.Y);
        Log.Debug("[VirtualizingStackPanel] GetChildConstraint (Horizontal) returning={Result}", resultH);
        return resultH;
    }

    private float ResolveExtentSecondary(Vector2 availableSize)
    {
        Log.Debug("[VirtualizingStackPanel] ResolveExtentSecondary called availableSize={AvailableSize} _maxSecondarySize={MaxSecondary}",
            availableSize, _maxSecondarySize);

        if (IsFinitePositive(_maxSecondarySize))
        {
            Log.Debug("[VirtualizingStackPanel] ResolveExtentSecondary: using cached _maxSecondarySize={MaxSecondary}", _maxSecondarySize);
            return _maxSecondarySize;
        }

        var result = Orientation == Orientation.Vertical
            ? (IsFinitePositive(availableSize.X) ? availableSize.X : 0f)
            : (IsFinitePositive(availableSize.Y) ? availableSize.Y : 0f);
        Log.Debug("[VirtualizingStackPanel] ResolveExtentSecondary: falling back to availableSize component, returning={Result}", result);
        return result;
    }

    private void EnsureCacheLength()
    {
        Log.Debug("[VirtualizingStackPanel] EnsureCacheLength called, current _primarySizes.Count={PrimaryCount} Children.Count={ChildCount}",
            _primarySizes.Count, Children.Count);

        var count = Children.Count;
        while (_primarySizes.Count < count)
        {
            var index = _primarySizes.Count;
            _primarySizes.Add(_averagePrimarySize);
            _secondarySizes.Add(0f);
            _startOffsets.Add(0f);
            _startOffsetsDirty = true;
            Log.Debug("[VirtualizingStackPanel] EnsureCacheLength: grew cache to index={Index}", index);
        }

        if (_primarySizes.Count == count)
        {
            Log.Debug("[VirtualizingStackPanel] EnsureCacheLength: cache size matches child count, no action needed");
            return;
        }

        Log.Information("[VirtualizingStackPanel] EnsureCacheLength: shrinking cache from {OldCount} to {NewCount}",
            _primarySizes.Count, count);
        _primarySizes.RemoveRange(count, _primarySizes.Count - count);
        _secondarySizes.RemoveRange(count, _secondarySizes.Count - count);
        _startOffsets.RemoveRange(count, _startOffsets.Count - count);
        _startOffsetsDirty = true;
        RecomputeCachedEstimates();
    }

    private void RecomputeCachedEstimates()
    {
        Log.Debug("[VirtualizingStackPanel] RecomputeCachedEstimates called, _primarySizes.Count={Count}", _primarySizes.Count);

        if (_primarySizes.Count == 0)
        {
            Log.Debug("[VirtualizingStackPanel] RecomputeCachedEstimates: no sizes, resetting to defaults");
            _averagePrimarySize = 28f;
            _maxSecondarySize = 0f;
            return;
        }

        var totalPrimary = 0f;
        var countPrimary = 0;
        var maxSecondary = 0f;

        for (var i = 0; i < _primarySizes.Count; i++)
        {
            var primary = _primarySizes[i];
            if (primary > 0f && !float.IsNaN(primary) && !float.IsInfinity(primary))
            {
                totalPrimary += primary;
                countPrimary++;
            }

            var secondary = _secondarySizes[i];
            if (secondary > maxSecondary && !float.IsNaN(secondary) && !float.IsInfinity(secondary))
            {
                maxSecondary = secondary;
            }
        }

        if (countPrimary > 0)
        {
            _averagePrimarySize = MathF.Max(1f, totalPrimary / countPrimary);
        }

        _maxSecondarySize = maxSecondary;
        Log.Debug("[VirtualizingStackPanel] RecomputeCachedEstimates: _averagePrimarySize={AvgPrimary} _maxSecondarySize={MaxSecondary}",
            _averagePrimarySize, _maxSecondarySize);
    }

    private void SetSizeCache(int index, float primary, float secondary)
    {
        Log.Debug("[VirtualizingStackPanel] SetSizeCache index={Index} primary={Primary} secondary={Secondary}", index, primary, secondary);

        if (index < 0 || index >= _primarySizes.Count)
        {
            Log.Warning("[VirtualizingStackPanel] SetSizeCache: index={Index} out of range [0,{Count}), ignoring", index, _primarySizes.Count);
            return;
        }

        if (!AreClose(_primarySizes[index], primary))
        {
            Log.Debug("[VirtualizingStackPanel] SetSizeCache: primary changed from {Old} to {New}, marking offsets dirty",
                _primarySizes[index], primary);
            _primarySizes[index] = primary;
            _startOffsetsDirty = true;
        }

        _secondarySizes[index] = secondary;
    }

    private static bool AreClose(float left, float right)
    {
        var result = MathF.Abs(left - right) <= 0.01f;
        return result;
    }

    private void SetRealization(int first, int last)
    {
        Log.Debug("[VirtualizingStackPanel] SetRealization called first={First} last={Last}", first, last);
        var prevFirst = FirstRealizedIndex;
        var prevLast = LastRealizedIndex;

        if (Children.Count == 0 || first < 0 || last < first)
        {
            Log.Information("[VirtualizingStackPanel] SetRealization: invalid state, clearing realization");
            FirstRealizedIndex = -1;
            LastRealizedIndex = -1;
            RealizedChildrenCount = 0;
            if (prevFirst != FirstRealizedIndex || prevLast != LastRealizedIndex)
            {
                Log.Information("[VirtualizingStackPanel] SetRealization: realization cleared prevFirst={PrevFirst} prevLast={PrevLast} -> first={First} last={Last}",
                    prevFirst, prevLast, FirstRealizedIndex, LastRealizedIndex);
            }
            return;
        }

        FirstRealizedIndex = Math.Clamp(first, 0, Children.Count - 1);
        LastRealizedIndex = Math.Clamp(last, FirstRealizedIndex, Children.Count - 1);
        RealizedChildrenCount = LastRealizedIndex - FirstRealizedIndex + 1;
        if (prevFirst != FirstRealizedIndex || prevLast != LastRealizedIndex)
        {
            Log.Information("[VirtualizingStackPanel] SetRealization: updated prevFirst={PrevFirst} prevLast={PrevLast} -> first={First} last={Last} count={Count}",
                prevFirst, prevLast, FirstRealizedIndex, LastRealizedIndex, RealizedChildrenCount);
        }
        else
        {
            Log.Debug("[VirtualizingStackPanel] SetRealization: no change from previous values");
        }
    }

    private int ResolveStartIndex(float startOffset)
    {
        Log.Debug("[VirtualizingStackPanel] ResolveStartIndex called startOffset={StartOffset}", startOffset);
        EnsureStartOffsets();

        if (Children.Count == 0)
        {
            Log.Debug("[VirtualizingStackPanel] ResolveStartIndex: no children, returning -1");
            return -1;
        }

        var candidate = UpperBound(_startOffsets, startOffset) - 1;
        if (candidate < 0)
        {
            candidate = 0;
        }

        while (candidate < Children.Count - 1 && _startOffsets[candidate] + _primarySizes[candidate] < startOffset)
        {
            candidate++;
        }

        while (candidate > 0 && _startOffsets[candidate - 1] + _primarySizes[candidate - 1] >= startOffset)
        {
            candidate--;
        }

        Log.Debug("[VirtualizingStackPanel] ResolveStartIndex returning={Index}", candidate);
        return candidate;
    }

    private int ResolveEndIndex(float endOffset, int firstIndex)
    {
        Log.Debug("[VirtualizingStackPanel] ResolveEndIndex called endOffset={EndOffset} firstIndex={FirstIndex}", endOffset, firstIndex);
        EnsureStartOffsets();

        if (Children.Count == 0)
        {
            Log.Debug("[VirtualizingStackPanel] ResolveEndIndex: no children, returning -1");
            return -1;
        }

        var candidate = UpperBound(_startOffsets, endOffset) - 1;
        if (candidate < firstIndex)
        {
            candidate = firstIndex;
        }

        var result = Math.Clamp(candidate, firstIndex, Children.Count - 1);
        Log.Debug("[VirtualizingStackPanel] ResolveEndIndex returning={Index}", result);
        return result;
    }

    private float GetTotalPrimarySize()
    {
        Log.Debug("[VirtualizingStackPanel] GetTotalPrimarySize called");
        EnsureStartOffsets();
        if (_primarySizes.Count == 0)
        {
            Log.Debug("[VirtualizingStackPanel] GetTotalPrimarySize: no sizes, returning 0");
            return 0f;
        }

        var last = _primarySizes.Count - 1;
        var result = _startOffsets[last] + _primarySizes[last];
        Log.Debug("[VirtualizingStackPanel] GetTotalPrimarySize returning={Result}", result);
        return result;
    }

    private void EnsureStartOffsets()
    {
        Log.Debug("[VirtualizingStackPanel] EnsureStartOffsets called, _startOffsetsDirty={Dirty} _startOffsets.Count={OffsetCount} Children.Count={ChildCount}",
            _startOffsetsDirty, _startOffsets.Count, Children.Count);

        if (!_startOffsetsDirty && _startOffsets.Count == Children.Count)
        {
            Log.Debug("[VirtualizingStackPanel] EnsureStartOffsets: offsets already clean and in sync, returning early");
            return;
        }

        if (_startOffsets.Count < Children.Count)
        {
            var added = 0;
            while (_startOffsets.Count < Children.Count)
            {
                _startOffsets.Add(0f);
                added++;
            }
            Log.Debug("[VirtualizingStackPanel] EnsureStartOffsets: grew _startOffsets by {Added}", added);
        }
        else if (_startOffsets.Count > Children.Count)
        {
            var removed = _startOffsets.Count - Children.Count;
            _startOffsets.RemoveRange(Children.Count, _startOffsets.Count - Children.Count);
            Log.Debug("[VirtualizingStackPanel] EnsureStartOffsets: shrank _startOffsets by {Removed}", removed);
        }

        var offset = 0f;
        for (var i = 0; i < _primarySizes.Count; i++)
        {
            _startOffsets[i] = offset;
            offset += _primarySizes[i];
        }

        _startOffsetsDirty = false;
        Log.Debug("[VirtualizingStackPanel] EnsureStartOffsets: recomputed offsets, _startOffsets now dirty={Dirty}", _startOffsetsDirty);
    }

    private static int UpperBound(IReadOnlyList<float> values, float value)
    {
        var low = 0;
        var high = values.Count;

        while (low < high)
        {
            var mid = low + ((high - low) / 2);
            if (values[mid] <= value)
            {
                low = mid + 1;
            }
            else
            {
                high = mid;
            }
        }

        return low;
    }

    private ViewportContext ResolveViewportContext(Vector2 availableSize)
    {
        Log.Debug("[VirtualizingStackPanel] ResolveViewportContext called availableSize={AvailableSize}", availableSize);

        var fallbackViewer = FindAncestorScrollViewer();
        var viewportPrimary = Orientation == Orientation.Vertical
            ? ViewportHeight
            : ViewportWidth;

        var offsetPrimary = Orientation == Orientation.Vertical
            ? VerticalOffset
            : HorizontalOffset;

        if (!IsFinitePositive(viewportPrimary) && fallbackViewer != null)
        {
            Log.Debug("[VirtualizingStackPanel] ResolveViewportContext: viewport not positive, using ScrollViewer values");
            viewportPrimary = Orientation == Orientation.Vertical
                ? fallbackViewer.ViewportHeight
                : fallbackViewer.ViewportWidth;
        }

        if (AreClose(offsetPrimary, 0f) && fallbackViewer != null)
        {
            Log.Debug("[VirtualizingStackPanel] ResolveViewportContext: offset near zero, using ScrollViewer offsets");
            offsetPrimary = Orientation == Orientation.Vertical
                ? fallbackViewer.VerticalOffset
                : fallbackViewer.HorizontalOffset;
        }

        if (!IsFinitePositive(viewportPrimary))
        {
            var fallback = Orientation == Orientation.Vertical ? availableSize.Y : availableSize.X;
            if (IsFinitePositive(fallback))
            {
                Log.Debug("[VirtualizingStackPanel] ResolveViewportContext: using availableSize as viewport fallback");
                viewportPrimary = fallback;
            }
        }

        if (!IsFinitePositive(viewportPrimary))
        {
            viewportPrimary = MathF.Max(_averagePrimarySize * 12f, 320f);
            Log.Debug("[VirtualizingStackPanel] ResolveViewportContext: using computed default viewportPrimary={ViewportPrimary}", viewportPrimary);
        }

        var cacheLength = ResolveCacheLength(viewportPrimary);
        var startOffset = MathF.Max(0f, offsetPrimary - cacheLength);
        var endOffset = offsetPrimary + viewportPrimary + cacheLength;

        Log.Debug("[VirtualizingStackPanel] ResolveViewportContext: viewportPrimary={ViewportPrimary} offsetPrimary={OffsetPrimary} cacheLength={CacheLength} startOffset={StartOffset} endOffset={EndOffset}",
            viewportPrimary, offsetPrimary, cacheLength, startOffset, endOffset);

        return new ViewportContext(
            viewportPrimary,
            offsetPrimary,
            startOffset,
            endOffset);
    }

    private float ResolveCacheLength(float viewportPrimary)
    {
        Log.Debug("[VirtualizingStackPanel] ResolveCacheLength called viewportPrimary={ViewportPrimary} CacheLength={CacheLength} CacheLengthUnit={Unit}",
            viewportPrimary, CacheLength, CacheLengthUnit);

        var cacheLength = MathF.Max(0f, CacheLength);
        var result = CacheLengthUnit switch
        {
            VirtualizationCacheLengthUnit.Pixel => cacheLength,
            VirtualizationCacheLengthUnit.Item => cacheLength * MathF.Max(1f, _averagePrimarySize),
            VirtualizationCacheLengthUnit.Page => cacheLength * MathF.Max(1f, viewportPrimary),
            _ => cacheLength
        };

        Log.Debug("[VirtualizingStackPanel] ResolveCacheLength returning={Result}", result);
        return result;
    }

    private void UpdateScrollDataFromMeasure(Vector2 availableSize, Vector2 desiredSize)
    {
        Log.Debug("[VirtualizingStackPanel] UpdateScrollDataFromMeasure called availableSize={AvailableSize} desiredSize={DesiredSize}",
            availableSize, desiredSize);

        var ancestorViewer = FindAncestorScrollViewer();
        var ownerViewportWidth = ancestorViewer?.ViewportWidth ?? 0f;
        var ownerViewportHeight = ancestorViewer?.ViewportHeight ?? 0f;
        _extentWidth = MathF.Max(0f, desiredSize.X);
        _extentHeight = MathF.Max(0f, desiredSize.Y);
        _viewportWidth = Orientation == Orientation.Vertical
            ? (IsFinitePositive(availableSize.X)
                ? availableSize.X
                : (IsFinitePositive(ownerViewportWidth) ? ownerViewportWidth : _maxSecondarySize))
            : (IsFinitePositive(availableSize.X)
                ? availableSize.X
                : (IsFinitePositive(ownerViewportWidth) ? ownerViewportWidth : MathF.Max(1f, _averagePrimarySize * 12f)));
        _viewportHeight = Orientation == Orientation.Vertical
            ? (IsFinitePositive(availableSize.Y)
                ? availableSize.Y
                : (IsFinitePositive(ownerViewportHeight) ? ownerViewportHeight : MathF.Max(1f, _averagePrimarySize * 12f)))
            : (IsFinitePositive(availableSize.Y)
                ? availableSize.Y
                : (IsFinitePositive(ownerViewportHeight) ? ownerViewportHeight : _maxSecondarySize));
        _viewportWidth = MathF.Max(0f, _viewportWidth);
        _viewportHeight = MathF.Max(0f, _viewportHeight);
        Log.Debug("[VirtualizingStackPanel] UpdateScrollDataFromMeasure: _extentWidth={ExtentW} _extentHeight={ExtentH} _viewportWidth={VPW} _viewportHeight={VPH}",
            _extentWidth, _extentHeight, _viewportWidth, _viewportHeight);

        CoerceOffsets();
    }

    private void UpdateViewportFromFinalSize(Vector2 finalSize)
    {
        Log.Debug("[VirtualizingStackPanel] UpdateViewportFromFinalSize called finalSize={FinalSize}", finalSize);

        var viewportWidth = MathF.Max(0f, finalSize.X);
        var viewportHeight = MathF.Max(0f, finalSize.Y);
        var ancestorViewer = FindAncestorScrollViewer();
        if (ancestorViewer != null)
        {
            Log.Debug("[VirtualizingStackPanel] UpdateViewportFromFinalSize: ancestor ScrollViewer found, checking its viewport");
            if (IsFinitePositive(ancestorViewer.ViewportWidth))
            {
                viewportWidth = ancestorViewer.ViewportWidth;
                Log.Debug("[VirtualizingStackPanel] UpdateViewportFromFinalSize: using ScrollViewer viewportWidth={ViewportWidth}", viewportWidth);
            }

            if (IsFinitePositive(ancestorViewer.ViewportHeight))
            {
                viewportHeight = ancestorViewer.ViewportHeight;
                Log.Debug("[VirtualizingStackPanel] UpdateViewportFromFinalSize: using ScrollViewer viewportHeight={ViewportHeight}", viewportHeight);
            }
        }

        _viewportWidth = viewportWidth;
        _viewportHeight = viewportHeight;
        Log.Debug("[VirtualizingStackPanel] UpdateViewportFromFinalSize: final _viewportWidth={VPW} _viewportHeight={VPH}", _viewportWidth, _viewportHeight);

        CoerceOffsets();
    }

    private float MaxHorizontalOffset()
    {
        var result = MathF.Max(0f, ExtentWidth - ViewportWidth);
        Log.Debug("[VirtualizingStackPanel] MaxHorizontalOffset: ExtentWidth={ExtentW} ViewportWidth={VPW} returning={Result}",
            ExtentWidth, ViewportWidth, result);
        return result;
    }

    private float MaxVerticalOffset()
    {
        var result = MathF.Max(0f, ExtentHeight - ViewportHeight);
        Log.Debug("[VirtualizingStackPanel] MaxVerticalOffset: ExtentHeight={ExtentH} ViewportHeight={VPH} returning={Result}",
            ExtentHeight, ViewportHeight, result);
        return result;
    }

    private void CoerceOffsets()
    {
        Log.Debug("[VirtualizingStackPanel] CoerceOffsets called, current _horizontalOffset={HO} _verticalOffset={VO}",
            _horizontalOffset, _verticalOffset);

        _horizontalOffset = MathF.Max(0f, MathF.Min(MaxHorizontalOffset(), _horizontalOffset));
        _verticalOffset = MathF.Max(0f, MathF.Min(MaxVerticalOffset(), _verticalOffset));
        Log.Debug("[VirtualizingStackPanel] CoerceOffsets: coerced to _horizontalOffset={HO} _verticalOffset={VO}",
            _horizontalOffset, _verticalOffset);
    }

    private ScrollViewer? FindAncestorScrollViewer()
    {
        Log.Debug("[VirtualizingStackPanel] FindAncestorScrollViewer called");

        for (var current = VisualParent ?? LogicalParent; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            if (current is ScrollViewer scrollViewer)
            {
                Log.Debug("[VirtualizingStackPanel] FindAncestorScrollViewer: found ScrollViewer ancestor");
                return scrollViewer;
            }
        }

        Log.Debug("[VirtualizingStackPanel] FindAncestorScrollViewer: no ScrollViewer ancestor found");
        return null;
    }

    private readonly record struct ViewportContext(
        float ViewportPrimary,
        float OffsetPrimary,
        float StartOffset,
        float EndOffset);
}
