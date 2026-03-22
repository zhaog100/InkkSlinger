using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Panel : FrameworkElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Panel>();

    public static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(Panel),
            new FrameworkPropertyMetadata(Color.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ZIndexProperty =
        DependencyProperty.RegisterAttached(
            "ZIndex",
            typeof(int),
            typeof(Panel),
            new FrameworkPropertyMetadata(0, FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    private readonly List<UIElement> _children = new();
    private readonly List<UIElement> _zOrderedChildrenCache = new();
    private readonly Dictionary<UIElement, int> _childOrderLookup = new();
    private bool _zOrderCacheDirty = true;

    public IReadOnlyList<UIElement> Children => _children;

    public Color Background
    {
        get
        {
            Log.Debug("[Panel] Background getter called");
            return GetValue<Color>(BackgroundProperty);
        }
        set
        {
            Log.Debug("[Panel] Background setter called with value={Value}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public static int GetZIndex(UIElement element)
    {
        Log.Debug("[Panel] GetZIndex called for element={Element}", element);
        return element.GetValue<int>(ZIndexProperty);
    }

    public static void SetZIndex(UIElement element, int zIndex)
    {
        Log.Debug("[Panel] SetZIndex called for element={Element}, zIndex={ZIndex}", element, zIndex);
        element.SetValue(ZIndexProperty, zIndex);
    }

    public virtual void AddChild(UIElement child)
    {
        Log.Debug("[Panel] AddChild called with child={Child}", child);
        if (_children.Contains(child))
        {
            Log.Debug("[Panel] AddChild early return - child already exists, child={Child}", child);
            return;
        }

        ValidateChildOwnership(child);
        AttachChild(_children.Count, child);
        Log.Information("[Panel] AddChild completed for child={Child}, totalChildren={TotalChildren}", child, _children.Count);
    }

    public virtual void InsertChild(int index, UIElement child)
    {
        Log.Debug("[Panel] InsertChild called with index={Index}, child={Child}", index, child);
        if (_children.Contains(child))
        {
            Log.Debug("[Panel] InsertChild early return - child already exists, child={Child}", child);
            return;
        }

        ValidateChildOwnership(child);
        AttachChild(index, child);
        Log.Information("[Panel] InsertChild completed at index={Index} for child={Child}, totalChildren={TotalChildren}", index, child, _children.Count);
    }

    public virtual bool RemoveChild(UIElement child)
    {
        Log.Debug("[Panel] RemoveChild called with child={Child}", child);
        if (!_children.Remove(child))
        {
            Log.Debug("[Panel] RemoveChild returning false - child not found, child={Child}", child);
            return false;
        }

        child.DependencyPropertyChanged -= OnChildDependencyPropertyChanged;
        child.SetVisualParent(null);
        child.SetLogicalParent(null);
        _zOrderCacheDirty = true;
        InvalidateMeasure();
        Log.Information("[Panel] RemoveChild completed for child={Child}, totalChildren={TotalChildren}", child, _children.Count);
        return true;
    }

    public virtual bool RemoveChildAt(int index)
    {
        Log.Debug("[Panel] RemoveChildAt called with index={Index}", index);
        if (index < 0 || index >= _children.Count)
        {
            Log.Warning("[Panel] RemoveChildAt returning false - index out of range, index={Index}, count={Count}", index, _children.Count);
            return false;
        }

        var child = _children[index];
        _children.RemoveAt(index);
        child.DependencyPropertyChanged -= OnChildDependencyPropertyChanged;
        child.SetVisualParent(null);
        child.SetLogicalParent(null);
        _zOrderCacheDirty = true;
        InvalidateMeasure();
        Log.Information("[Panel] RemoveChildAt completed for child={Child} at index={Index}, totalChildren={TotalChildren}", child, index, _children.Count);
        return true;
    }

    public virtual bool MoveChildRange(int oldIndex, int count, int newIndex)
    {
        Log.Debug("[Panel] MoveChildRange called with oldIndex={OldIndex}, count={Count}, newIndex={NewIndex}", oldIndex, count, newIndex);
        if (count <= 0 || _children.Count == 0)
        {
            Log.Debug("[Panel] MoveChildRange early return - count is zero or no children, count={Count}, childCount={ChildCount}", count, _children.Count);
            return false;
        }

        if (oldIndex < 0 || oldIndex >= _children.Count)
        {
            Log.Debug("[Panel] MoveChildRange early return - oldIndex out of range, oldIndex={OldIndex}, count={Count}", oldIndex, _children.Count);
            return false;
        }

        var actualCount = Math.Min(count, _children.Count - oldIndex);
        if (actualCount <= 0)
        {
            Log.Debug("[Panel] MoveChildRange early return - actualCount is zero, actualCount={ActualCount}", actualCount);
            return false;
        }

        var clampedNew = Math.Clamp(newIndex, 0, _children.Count);
        if (actualCount == 1 && clampedNew == oldIndex)
        {
            Log.Debug("[Panel] MoveChildRange early return - single item at same position, oldIndex={OldIndex}, clampedNew={ClampedNew}", oldIndex, clampedNew);
            return true;
        }

        var range = _children.GetRange(oldIndex, actualCount);
        Log.Debug("[Panel] MoveChildRange extracting range of {ActualCount} items from oldIndex={OldIndex}", actualCount, oldIndex);

        _children.RemoveRange(oldIndex, actualCount);
        clampedNew = Math.Clamp(clampedNew, 0, _children.Count);
        Log.Debug("[Panel] MoveChildRange after remove, clampedNew={ClampedNew}, childCount={ChildCount}", clampedNew, _children.Count);

        if (clampedNew == oldIndex)
        {
            _children.InsertRange(oldIndex, range);
            Log.Information("[Panel] MoveChildRange completed - no-op insert at same position, oldIndex={OldIndex}", oldIndex);
            return true;
        }

        _children.InsertRange(clampedNew, range);
        NotifyVisualChildOrderChanged(invalidateMeasure: true);
        Log.Information("[Panel] MoveChildRange completed - moved {Count} items from {OldIndex} to {NewIndex}", actualCount, oldIndex, clampedNew);
        return true;
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[Panel] GetVisualChildren called");
        foreach (var child in GetChildrenOrderedByZIndex())
        {
            yield return child;
        }
    }

    internal override int GetVisualChildCountForTraversal()
    {
        Log.Debug("[Panel] GetVisualChildCountForTraversal called, returning {Count}", _children.Count);
        return _children.Count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[Panel] GetVisualChildAtForTraversal called with index={Index}", index);
        if ((uint)index < (uint)_children.Count)
        {
            Log.Debug("[Panel] GetVisualChildAtForTraversal returning child at index={Index}", index);
            return _children[index];
        }

        Log.Error("[Panel] GetVisualChildAtForTraversal throwing ArgumentOutOfRangeException for index={Index}, count={Count}", index, _children.Count);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[Panel] GetLogicalChildren called");
        foreach (var child in _children)
        {
            yield return child;
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Panel] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var desired = Vector2.Zero;

        foreach (var child in _children)
        {
            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[Panel] MeasureOverride skipping non-FrameworkElement child={Child}", child);
                continue;
            }

            frameworkChild.Measure(availableSize);
            desired.X = MathF.Max(desired.X, frameworkChild.DesiredSize.X);
            desired.Y = MathF.Max(desired.Y, frameworkChild.DesiredSize.Y);
        }

        Log.Debug("[Panel] MeasureOverride returning desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[Panel] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        foreach (var child in GetChildrenOrderedByZIndex())
        {
            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[Panel] ArrangeOverride skipping non-FrameworkElement child={Child}", child);
                continue;
            }

            frameworkChild.Arrange(new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y));
        }

        Log.Debug("[Panel] ArrangeOverride returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Panel] OnRender called with LayoutSlot={LayoutSlot}, Background={Background}, Opacity={Opacity}", LayoutSlot, Background, Opacity);
        base.OnRender(spriteBatch);

        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);
    }

    protected override bool TryGetLocalRenderTransform(out Matrix transform, out Matrix inverseTransform)
    {
        Log.Debug("[Panel] TryGetLocalRenderTransform called");
        var hasBaseTransform = base.TryGetLocalRenderTransform(out var baseTransform, out var baseInverseTransform);
        if (this is VirtualizingStackPanel)
        {
            Log.Debug("[Panel] TryGetLocalRenderTransform - is VirtualizingStackPanel, returning base transform");
            transform = baseTransform;
            inverseTransform = baseInverseTransform;
            return hasBaseTransform;
        }

        if (!ScrollViewer.GetUseTransformContentScrolling(this))
        {
            Log.Debug("[Panel] TryGetLocalRenderTransform - transform content scrolling disabled, returning base transform");
            transform = baseTransform;
            inverseTransform = baseInverseTransform;
            return hasBaseTransform;
        }

        var viewer = FindDirectOwningScrollViewer();
        if (viewer == null)
        {
            Log.Debug("[Panel] TryGetLocalRenderTransform - no direct owning ScrollViewer, returning base transform");
            transform = baseTransform;
            inverseTransform = baseInverseTransform;
            return hasBaseTransform;
        }

        var offsetX = -viewer.HorizontalOffset;
        var offsetY = -viewer.VerticalOffset;
        Log.Debug("[Panel] TryGetLocalRenderTransform - scroll offsets offsetX={OffsetX}, offsetY={OffsetY}", offsetX, offsetY);

        if (MathF.Abs(offsetX) <= 0.01f && MathF.Abs(offsetY) <= 0.01f)
        {
            Log.Debug("[Panel] TryGetLocalRenderTransform - small offsets, returning base transform");
            transform = baseTransform;
            inverseTransform = baseInverseTransform;
            return hasBaseTransform;
        }

        var localScrollTransform = Matrix.CreateTranslation(offsetX, offsetY, 0f);
        var localScrollInverseTransform = Matrix.CreateTranslation(-offsetX, -offsetY, 0f);
        Log.Information("[Panel] TryGetLocalRenderTransform - composing scroll transform with offsetX={OffsetX}, offsetY={OffsetY}", offsetX, offsetY);

        return TryComposeLocalTransforms(
            hasPrimaryTransform: localScrollTransform != Matrix.Identity,
            primaryTransform: localScrollTransform,
            primaryInverse: localScrollInverseTransform,
            hasSecondaryTransform: hasBaseTransform,
            secondaryTransform: baseTransform,
            secondaryInverse: baseInverseTransform,
            out transform,
            out inverseTransform);
    }

    private void OnChildDependencyPropertyChanged(object? sender, DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[Panel] OnChildDependencyPropertyChanged called with sender={Sender}, args.Property={Property}", sender, args.Property);
        if (ReferenceEquals(args.Property, ZIndexProperty))
        {
            Log.Debug("[Panel] OnChildDependencyPropertyChanged - ZIndex property changed, invalidating order");
            NotifyVisualChildOrderChanged(invalidateMeasure: false);
        }
    }

    internal IReadOnlyList<UIElement> GetChildrenOrderedByZIndex()
    {
        Log.Debug("[Panel] GetChildrenOrderedByZIndex called, cacheDirty={CacheDirty}", _zOrderCacheDirty);
        if (!_zOrderCacheDirty)
        {
            Log.Debug("[Panel] GetChildrenOrderedByZIndex returning cached list with {Count} children", _zOrderedChildrenCache.Count);
            return _zOrderedChildrenCache;
        }

        _zOrderedChildrenCache.Clear();
        _zOrderedChildrenCache.AddRange(_children);
        Log.Debug("[Panel] GetChildrenOrderedByZIndex added {Count} children to cache", _children.Count);

        if (!IsZOrderCacheAlreadySorted())
        {
            Log.Debug("[Panel] GetChildrenOrderedByZIndex - cache not sorted, building order lookup");
            _childOrderLookup.Clear();
            for (var i = 0; i < _children.Count; i++)
            {
                _childOrderLookup[_children[i]] = i;
            }

            _zOrderedChildrenCache.Sort(CompareChildrenByZIndex);
            Log.Debug("[Panel] GetChildrenOrderedByZIndex - cache sorted");
        }
        else
        {
            Log.Debug("[Panel] GetChildrenOrderedByZIndex - cache already sorted, clearing order lookup");
            _childOrderLookup.Clear();
        }

        _zOrderCacheDirty = false;
        Log.Information("[Panel] GetChildrenOrderedByZIndex completed with {Count} ordered children", _zOrderedChildrenCache.Count);
        return _zOrderedChildrenCache;
    }

    private int CompareChildrenByZIndex(UIElement first, UIElement second)
    {
        var zIndexComparison = GetZIndex(first).CompareTo(GetZIndex(second));
        if (zIndexComparison != 0)
        {
            Log.Debug("[Panel] CompareChildrenByZIndex - zIndex differs, first={FirstZIndex}, second={SecondZIndex}, returning {Result}",
                GetZIndex(first), GetZIndex(second), zIndexComparison);
            return zIndexComparison;
        }

        var firstOrder = _childOrderLookup.TryGetValue(first, out var firstIndex) ? firstIndex : int.MaxValue;
        var secondOrder = _childOrderLookup.TryGetValue(second, out var secondIndex) ? secondIndex : int.MaxValue;
        Log.Debug("[Panel] CompareChildrenByZIndex - zIndex equal, using order lookup, firstOrder={FirstOrder}, secondOrder={SecondOrder}",
            firstOrder, secondOrder);
        return firstOrder.CompareTo(secondOrder);
    }

    private ScrollViewer? FindDirectOwningScrollViewer()
    {
        Log.Debug("[Panel] FindDirectOwningScrollViewer called");
        if (VisualParent is ScrollViewer visualOwner && ReferenceEquals(visualOwner.Content, this))
        {
            Log.Debug("[Panel] FindDirectOwningScrollViewer - found via VisualParent");
            return visualOwner;
        }

        if (LogicalParent is ScrollViewer logicalOwner && ReferenceEquals(logicalOwner.Content, this))
        {
            Log.Debug("[Panel] FindDirectOwningScrollViewer - found via LogicalParent");
            return logicalOwner;
        }

        Log.Debug("[Panel] FindDirectOwningScrollViewer - no direct owning ScrollViewer found");
        return null;
    }

    private void ValidateChildOwnership(UIElement child)
    {
        Log.Debug("[Panel] ValidateChildOwnership called with child={Child}", child);
        if ((child.VisualParent != null && !ReferenceEquals(child.VisualParent, this)) ||
            (child.LogicalParent != null && !ReferenceEquals(child.LogicalParent, this)))
        {
            Log.Error("[Panel] ValidateChildOwnership throwing InvalidOperationException - UIElement already has a parent, child={Child}", child);
            throw new InvalidOperationException("UIElement already has a parent.");
        }
        Log.Debug("[Panel] ValidateChildOwnership passed");
    }

    private void AttachChild(int index, UIElement child)
    {
        Log.Debug("[Panel] AttachChild called with index={Index}, child={Child}", index, child);
        var clampedIndex = Math.Clamp(index, 0, _children.Count);
        Log.Debug("[Panel] AttachChild - clamped index={ClampedIndex}, current count={Count}", clampedIndex, _children.Count);

        _children.Insert(clampedIndex, child);
        child.DependencyPropertyChanged += OnChildDependencyPropertyChanged;
        child.SetVisualParent(this);
        child.SetLogicalParent(this);
        NotifyVisualChildOrderChanged(invalidateMeasure: true);
        Log.Information("[Panel] AttachChild completed - child={Child} attached at index={Index}", child, clampedIndex);
    }

    private void NotifyVisualChildOrderChanged(bool invalidateMeasure)
    {
        Log.Debug("[Panel] NotifyVisualChildOrderChanged called with invalidateMeasure={InvalidateMeasure}", invalidateMeasure);
        _zOrderCacheDirty = true;
        if (invalidateMeasure)
        {
            Log.Debug("[Panel] NotifyVisualChildOrderChanged - invalidating measure");
            InvalidateMeasure();
        }
        else
        {
            Log.Debug("[Panel] NotifyVisualChildOrderChanged - invalidating arrange");
            InvalidateArrange();
        }

        UiRoot.Current?.NotifyVisualStructureChanged(this, VisualParent, VisualParent);
        Log.Debug("[Panel] NotifyVisualChildOrderChanged completed");
    }

    private bool IsZOrderCacheAlreadySorted()
    {
        Log.Debug("[Panel] IsZOrderCacheAlreadySorted called with count={Count}", _zOrderedChildrenCache.Count);
        if (_zOrderedChildrenCache.Count <= 1)
        {
            Log.Debug("[Panel] IsZOrderCacheAlreadySorted returning true - count <= 1");
            return true;
        }

        var previousZIndex = GetZIndex(_zOrderedChildrenCache[0]);
        for (var i = 1; i < _zOrderedChildrenCache.Count; i++)
        {
            var currentZIndex = GetZIndex(_zOrderedChildrenCache[i]);
            if (currentZIndex < previousZIndex)
            {
                Log.Debug("[Panel] IsZOrderCacheAlreadySorted returning false - found unsorted pair at index={Index}", i);
                return false;
            }

            previousZIndex = currentZIndex;
        }

        Log.Debug("[Panel] IsZOrderCacheAlreadySorted returning true - cache is sorted");
        return true;
    }
}