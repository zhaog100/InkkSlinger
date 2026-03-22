using System;
using System.Collections.Generic;
using System.Diagnostics;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class UIElement : DependencyObject
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<UIElement>();

    private const int RoutePoolMaxSize = 64;

    [ThreadStatic]
    private static Stack<List<UIElement>>? _routePool;
    private static readonly object InheritablePropertyCacheLock = new();
    private static readonly Dictionary<Type, List<DependencyProperty>> InheritablePropertiesByType = new();

    private readonly Dictionary<RoutedEvent, List<RoutedHandlerEntry>> _routedHandlers = new();
    private readonly List<CommandBinding> _commandBindings = new();
    private readonly List<InputBinding> _inputBindings = new();
    private LayoutRect _layoutSlot;
    private int _measureInvalidationCount;
    private int _arrangeInvalidationCount;
    private int _renderInvalidationCount;
    private int _renderVersionStamp;
    private int _layoutVersionStamp;
    private int _updateCallCount;
    private int _drawCallCount;
    private bool _suppressNextLogicalBindingTreeNotify;
    private bool _suppressNextLogicalParentChanged;

    public static readonly DependencyProperty IsVisibleProperty =
        DependencyProperty.Register(
            nameof(IsVisible),
            typeof(bool),
            typeof(UIElement),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty VisibilityProperty =
        DependencyProperty.Register(
            nameof(Visibility),
            typeof(Visibility),
            typeof(UIElement),
            new FrameworkPropertyMetadata(
                Visibility.Visible,
                FrameworkPropertyMetadataOptions.VisibilityAffectsMeasure,
                propertyChangedCallback: static (dependencyObject, args) =>
                {
                    if (dependencyObject is not UIElement element || args.NewValue is not Visibility visibility)
                    {
                        return;
                    }

                    var shouldBeVisible = visibility == Visibility.Visible;
                    if (element.IsVisible != shouldBeVisible)
                    {
                        element.IsVisible = shouldBeVisible;
                    }
                }));

    public static readonly DependencyProperty IsEnabledProperty =
        DependencyProperty.Register(
            nameof(IsEnabled),
            typeof(bool),
            typeof(UIElement),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.Inherits));

    public static readonly DependencyProperty IsHitTestVisibleProperty =
        DependencyProperty.Register(
            nameof(IsHitTestVisible),
            typeof(bool),
            typeof(UIElement),
            new FrameworkPropertyMetadata(true));

    public static readonly DependencyProperty ClipToBoundsProperty =
        DependencyProperty.Register(
            nameof(ClipToBounds),
            typeof(bool),
            typeof(UIElement),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty OpacityProperty =
        DependencyProperty.Register(
            nameof(Opacity),
            typeof(float),
            typeof(UIElement),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) =>
                {
                    var opacity = value is float v ? v : 1f;
                    if (opacity < 0f)
                    {
                        Log.Debug("[UIElement] Opacity clamped from {Opacity} to 0", opacity);
                        return 0f;
                    }

                    if (opacity > 1f)
                    {
                        Log.Debug("[UIElement] Opacity clamped from {Opacity} to 1", opacity);
                        return 1f;
                    }

                     return opacity;
                 }));

    public static readonly DependencyProperty RenderTransformProperty =
        DependencyProperty.Register(
            nameof(RenderTransform),
            typeof(Transform),
            typeof(UIElement),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender,
                static (dependencyObject, args) =>
                {
                    if (dependencyObject is not UIElement element)
                    {
                        return;
                    }

                    if (args.OldValue is Transform oldTransform)
                    {
                        oldTransform.Changed -= element.OnRenderTransformChanged;
                        Log.Debug("[UIElement] Detached RenderTransform change handler from old transform");
                    }

                    if (args.NewValue is Transform newTransform)
                    {
                        newTransform.Changed += element.OnRenderTransformChanged;
                        Log.Debug("[UIElement] Attached RenderTransform change handler to new transform");
                    }
                }));

    public static readonly DependencyProperty RenderTransformOriginProperty =
        DependencyProperty.Register(
            nameof(RenderTransformOrigin),
            typeof(Vector2),
            typeof(UIElement),
            new FrameworkPropertyMetadata(Vector2.Zero, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty EffectProperty =
        DependencyProperty.Register(
            nameof(Effect),
            typeof(Effect),
            typeof(UIElement),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender,
                static (dependencyObject, args) =>
                {
                    if (dependencyObject is not UIElement element)
                    {
                        return;
                    }

                    if (args.OldValue is Effect oldEffect)
                    {
                        oldEffect.Changed -= element.OnEffectChanged;
                        Log.Debug("[UIElement] Detached Effect change handler from old effect");
                    }

                    if (args.NewValue is Effect newEffect)
                    {
                        newEffect.Changed += element.OnEffectChanged;
                        Log.Debug("[UIElement] Attached Effect change handler to new effect");
                    }
                }));

    public static readonly RoutedEvent PreviewMouseMoveEvent = new(nameof(PreviewMouseMoveEvent), RoutingStrategy.Tunnel);
    public static readonly RoutedEvent MouseMoveEvent = new(nameof(MouseMoveEvent), RoutingStrategy.Bubble);
    public static readonly RoutedEvent MouseEnterEvent = new(nameof(MouseEnterEvent), RoutingStrategy.Direct);
    public static readonly RoutedEvent MouseLeaveEvent = new(nameof(MouseLeaveEvent), RoutingStrategy.Direct);
    public static readonly RoutedEvent PreviewMouseDownEvent = new(nameof(PreviewMouseDownEvent), RoutingStrategy.Tunnel);
    public static readonly RoutedEvent MouseDownEvent = new(nameof(MouseDownEvent), RoutingStrategy.Bubble);
    public static readonly RoutedEvent PreviewMouseUpEvent = new(nameof(PreviewMouseUpEvent), RoutingStrategy.Tunnel);
    public static readonly RoutedEvent MouseUpEvent = new(nameof(MouseUpEvent), RoutingStrategy.Bubble);
    public static readonly RoutedEvent PreviewMouseWheelEvent = new(nameof(PreviewMouseWheelEvent), RoutingStrategy.Tunnel);
    public static readonly RoutedEvent MouseWheelEvent = new(nameof(MouseWheelEvent), RoutingStrategy.Bubble);
    public static readonly RoutedEvent PreviewKeyDownEvent = new(nameof(PreviewKeyDownEvent), RoutingStrategy.Tunnel);
    public static readonly RoutedEvent KeyDownEvent = new(nameof(KeyDownEvent), RoutingStrategy.Bubble);
    public static readonly RoutedEvent PreviewKeyUpEvent = new(nameof(PreviewKeyUpEvent), RoutingStrategy.Tunnel);
    public static readonly RoutedEvent KeyUpEvent = new(nameof(KeyUpEvent), RoutingStrategy.Bubble);
    public static readonly RoutedEvent PreviewTextInputEvent = new(nameof(PreviewTextInputEvent), RoutingStrategy.Tunnel);
    public static readonly RoutedEvent TextInputEvent = new(nameof(TextInputEvent), RoutingStrategy.Bubble);
    public static readonly RoutedEvent GotFocusEvent = new(nameof(GotFocusEvent), RoutingStrategy.Bubble);
    public static readonly RoutedEvent LostFocusEvent = new(nameof(LostFocusEvent), RoutingStrategy.Bubble);

    public UIElement? VisualParent { get; private set; }

    public UIElement? LogicalParent { get; private set; }

    public IList<CommandBinding> CommandBindings => _commandBindings;

    public IList<InputBinding> InputBindings => _inputBindings;

    public bool IsVisible
    {
        get => GetValue<bool>(IsVisibleProperty);
        set => SetValue(IsVisibleProperty, value);
    }

    public Visibility Visibility
    {
        get => GetValue<Visibility>(VisibilityProperty);
        set => SetValue(VisibilityProperty, value);
    }

    public bool IsEnabled
    {
        get => GetValue<bool>(IsEnabledProperty);
        set => SetValue(IsEnabledProperty, value);
    }

    public bool IsHitTestVisible
    {
        get => GetValue<bool>(IsHitTestVisibleProperty);
        set => SetValue(IsHitTestVisibleProperty, value);
    }

    public bool ClipToBounds
    {
        get => GetValue<bool>(ClipToBoundsProperty);
        set => SetValue(ClipToBoundsProperty, value);
    }

    public float Opacity
    {
        get => GetValue<float>(OpacityProperty);
        set => SetValue(OpacityProperty, value);
    }

    public Transform? RenderTransform
    {
        get => GetValue<Transform>(RenderTransformProperty);
        set => SetValue(RenderTransformProperty, value);
    }

    public Vector2 RenderTransformOrigin
    {
        get => GetValue<Vector2>(RenderTransformOriginProperty);
        set => SetValue(RenderTransformOriginProperty, value);
    }

    public Effect? Effect
    {
        get => GetValue<Effect>(EffectProperty);
        set => SetValue(EffectProperty, value);
    }

    public LayoutRect LayoutSlot => _layoutSlot;

    public bool NeedsMeasure { get; private set; }

    public bool NeedsArrange { get; private set; }

    public bool NeedsRender { get; private set; }

    public bool SubtreeDirty { get; private set; }

    public int MeasureInvalidationCount => _measureInvalidationCount;

    public int ArrangeInvalidationCount => _arrangeInvalidationCount;

    public int RenderInvalidationCount => _renderInvalidationCount;

    public int UpdateCallCount => _updateCallCount;

    public int DrawCallCount => _drawCallCount;

    internal int RenderVersionStamp => _renderVersionStamp;

    internal int LayoutVersionStamp => _layoutVersionStamp;

    public virtual IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[UIElement] GetVisualChildren returning empty enumerable");
        yield break;
    }

    internal virtual int GetVisualChildCountForTraversal()
    {
        Log.Debug("[UIElement] GetVisualChildCountForTraversal returning -1 (not supported)");
        return -1;
    }

    internal virtual UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[UIElement] GetVisualChildAtForTraversal called with index={Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    internal virtual IEnumerable<UIElement> GetRetainedRenderChildren()
    {
        var children = GetVisualChildren();
        Log.Debug("[UIElement] GetRetainedRenderChildren delegating to GetVisualChildren");
        return children;
    }

    public virtual IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[UIElement] GetLogicalChildren returning empty enumerable");
        yield break;
    }

    internal virtual bool TryGetRenderBoundsInRootSpace(out LayoutRect bounds)
    {
        Log.Debug("[UIElement] TryGetRenderBoundsInRootSpace entered");
        if (!TryGetLocalRenderBounds(out var localBounds))
        {
            Log.Debug("[UIElement] TryGetRenderBoundsInRootSpace early exit: no local bounds, bounds={Bounds}", localBounds);
            bounds = localBounds;
            return false;
        }

        if (!TryGetTransformFromThisToRoot(out var transform))
        {
            Log.Debug("[UIElement] TryGetRenderBoundsInRootSpace: no transform to root, bounds={Bounds}", localBounds);
            bounds = localBounds;
            return true;
        }

        var topLeft = Vector2.Transform(new Vector2(localBounds.X, localBounds.Y), transform);
        var topRight = Vector2.Transform(new Vector2(localBounds.X + localBounds.Width, localBounds.Y), transform);
        var bottomLeft = Vector2.Transform(new Vector2(localBounds.X, localBounds.Y + localBounds.Height), transform);
        var bottomRight = Vector2.Transform(new Vector2(localBounds.X + localBounds.Width, localBounds.Y + localBounds.Height), transform);

        var minX = MathF.Min(MathF.Min(topLeft.X, topRight.X), MathF.Min(bottomLeft.X, bottomRight.X));
        var minY = MathF.Min(MathF.Min(topLeft.Y, topRight.Y), MathF.Min(bottomLeft.Y, bottomRight.Y));
        var maxX = MathF.Max(MathF.Max(topLeft.X, topRight.X), MathF.Max(bottomLeft.X, bottomRight.X));
        var maxY = MathF.Max(MathF.Max(topLeft.Y, topRight.Y), MathF.Max(bottomLeft.Y, bottomRight.Y));

        bounds = new LayoutRect(minX, minY, MathF.Max(0f, maxX - minX), MathF.Max(0f, maxY - minY));
        var result = bounds.Width > 0f && bounds.Height > 0f;
        Log.Debug("[UIElement] TryGetRenderBoundsInRootSpace result={Result}, bounds={Bounds}", result, bounds);
        return result;
    }

    internal bool TryGetLocalRenderBoundsSnapshot(out LayoutRect bounds)
    {
        Log.Debug("[UIElement] TryGetLocalRenderBoundsSnapshot called");
        return TryGetLocalRenderBounds(out bounds);
    }

    internal UIElement GetVisualRoot()
    {
        Log.Debug("[UIElement] GetVisualRoot entered");
        UIElement current = this;
        var depth = 0;
        while (current.VisualParent != null)
        {
            current = current.VisualParent;
            depth++;
        }
        Log.Debug("[UIElement] GetVisualRoot traversed {Depth} parents", depth);
        return current;
    }

    public virtual void Update(GameTime gameTime)
    {
        Log.Debug("[UIElement] Update entered with gameTime={GameTime}", gameTime.TotalGameTime);
        _updateCallCount++;
        Log.Debug("[UIElement] Update _updateCallCount now {UpdateCallCount}", _updateCallCount);

        foreach (var child in GetVisualChildren())
        {
            Log.Debug("[UIElement] Update propagating to child");
            child.Update(gameTime);
        }

        Log.Debug("[UIElement] Update completed");
    }

    internal void RecordUpdateCallFromUiRoot()
    {
        Log.Debug("[UIElement] RecordUpdateCallFromUiRoot entered");
        _updateCallCount++;
        Log.Debug("[UIElement] RecordUpdateCallFromUiRoot _updateCallCount now {UpdateCallCount}", _updateCallCount);
    }

    public void Draw(SpriteBatch spriteBatch)
    {
        Log.Debug("[UIElement] Draw entered");
        if (!IsVisible)
        {
            Log.Debug("[UIElement] Draw early exit: IsVisible=false");
            return;
        }

        _drawCallCount++;
        Log.Debug("[UIElement] Draw _drawCallCount now {DrawCallCount}", _drawCallCount);

        var hasClip = TryGetClipRect(out var clipRect);
        Log.Debug("[UIElement] Draw hasClip={HasClip}, clipRect={ClipRect}", hasClip, clipRect);
        var hasTransform = TryGetLocalRenderTransform(out var localTransform, out _);
        Log.Debug("[UIElement] Draw hasTransform={HasTransform}", hasTransform);
        UiDrawing.PushLocalState(spriteBatch, hasTransform, localTransform, hasClip, clipRect);

        try
        {
            Effect?.Render(this, spriteBatch, Opacity);
            OnRender(spriteBatch);
            var currentClip = spriteBatch.GraphicsDevice.ScissorRectangle;
            Log.Debug("[UIElement] Draw currentClip={CurrentClip}", currentClip);

            if (ShouldAutoDrawVisualChildren)
            {
                Log.Debug("[UIElement] Draw auto-drawing visual children");
                var childIndex = 0;
                foreach (var child in GetVisualChildren())
                {
                    childIndex++;
                    if (child.TryGetRenderBoundsInRootSpace(out var childBounds) &&
                        !Intersects(childBounds, currentClip))
                    {
                        Log.Debug("[UIElement] Draw skipping child {ChildIndex} (bounds={ChildBounds} do not intersect clip)", childIndex, childBounds);
                        continue;
                    }

                    Log.Debug("[UIElement] Draw rendering child {ChildIndex}", childIndex);
                    child.Draw(spriteBatch);
                }
            }
            else
            {
                Log.Debug("[UIElement] Draw skipping auto-draw of visual children (ShouldAutoDrawVisualChildren=false)");
            }
        }
        finally
        {
            Log.Debug("[UIElement] Draw popping local state");
            UiDrawing.PopLocalState(spriteBatch, hasTransform, hasClip);
        }

        Log.Debug("[UIElement] Draw completed");
    }

    internal void DrawSelf(SpriteBatch spriteBatch)
    {
        Log.Debug("[UIElement] DrawSelf entered");
        _drawCallCount++;
        Log.Debug("[UIElement] DrawSelf _drawCallCount now {DrawCallCount}", _drawCallCount);
        Effect?.Render(this, spriteBatch, Opacity);
        OnRender(spriteBatch);
        Log.Debug("[UIElement] DrawSelf completed");
    }

    protected virtual void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[UIElement] OnRender (base, no-op)");
    }

    protected virtual bool ShouldAutoDrawVisualChildren => true;

    protected virtual bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[UIElement] TryGetClipRect entered");
        if (ClipToBounds)
        {
            clipRect = LayoutSlot;
            Log.Debug("[UIElement] TryGetClipRect: ClipToBounds=true, returning clipRect={ClipRect}", clipRect);
            return true;
        }

        clipRect = default;
        Log.Debug("[UIElement] TryGetClipRect: ClipToBounds=false, returning false");
        return false;
    }

    protected virtual bool TryGetLocalRenderTransform(out Matrix transform, out Matrix inverseTransform)
    {
        Log.Debug("[UIElement] TryGetLocalRenderTransform entered");
        var localRenderTransform = RenderTransform;
        if (localRenderTransform == null)
        {
            Log.Debug("[UIElement] TryGetLocalRenderTransform: RenderTransform is null, returning identity");
            transform = Matrix.Identity;
            inverseTransform = Matrix.Identity;
            return false;
        }

        transform = localRenderTransform.ToMatrix();
        if (RenderTransformOrigin != Vector2.Zero)
        {
            var origin = RenderTransformOrigin;
            var pivotX = LayoutSlot.X + (LayoutSlot.Width * origin.X);
            var pivotY = LayoutSlot.Y + (LayoutSlot.Height * origin.Y);
            Log.Debug("[UIElement] TryGetLocalRenderTransform: applying pivot offset pivotX={PivotX}, pivotY={PivotY}", pivotX, pivotY);
            transform = Matrix.CreateTranslation(-pivotX, -pivotY, 0f)
                        * transform
                        * Matrix.CreateTranslation(pivotX, pivotY, 0f);
        }

        if (!TryInvertMatrix(transform, out inverseTransform))
        {
            Log.Warning("[UIElement] TryGetLocalRenderTransform: matrix inversion failed, using identity inverse");
            inverseTransform = Matrix.Identity;
        }

        var result = transform != Matrix.Identity;
        Log.Debug("[UIElement] TryGetLocalRenderTransform returning {Result}", result);
        return result;
    }

    protected static bool TryComposeLocalTransforms(
        bool hasPrimaryTransform,
        Matrix primaryTransform,
        Matrix primaryInverse,
        bool hasSecondaryTransform,
        Matrix secondaryTransform,
        Matrix secondaryInverse,
        out Matrix combinedTransform,
        out Matrix combinedInverse)
    {
        Log.Debug("[UIElement] TryComposeLocalTransforms entered hasPrimary={HasPrimary}, hasSecondary={HasSecondary}", hasPrimaryTransform, hasSecondaryTransform);

        if (!hasPrimaryTransform && !hasSecondaryTransform)
        {
            Log.Debug("[UIElement] TryComposeLocalTransforms: no transforms, returning identity");
            combinedTransform = Matrix.Identity;
            combinedInverse = Matrix.Identity;
            return false;
        }

        if (!hasPrimaryTransform)
        {
            Log.Debug("[UIElement] TryComposeLocalTransforms: using secondary only");
            combinedTransform = secondaryTransform;
            combinedInverse = secondaryInverse;
            return true;
        }

        if (!hasSecondaryTransform)
        {
            Log.Debug("[UIElement] TryComposeLocalTransforms: using primary only");
            combinedTransform = primaryTransform;
            combinedInverse = primaryInverse;
            return true;
        }

        combinedTransform = primaryTransform * secondaryTransform;
        combinedInverse = secondaryInverse * primaryInverse;
        Log.Debug("[UIElement] TryComposeLocalTransforms: composed both transforms");
        return true;
    }

    internal bool HasLocalRenderTransform()
    {
        Log.Debug("[UIElement] HasLocalRenderTransform entered");
        var result = TryGetLocalRenderTransform(out _, out _);
        Log.Debug("[UIElement] HasLocalRenderTransform returning {Result}", result);
        return result;
    }

    internal bool TryGetLocalClipSnapshot(out LayoutRect clipRect)
    {
        Log.Debug("[UIElement] TryGetLocalClipSnapshot entered");
        return TryGetClipRect(out clipRect);
    }

    internal bool TryGetLocalRenderTransformSnapshot(out Matrix transform)
    {
        Log.Debug("[UIElement] TryGetLocalRenderTransformSnapshot entered");
        return TryGetLocalRenderTransform(out transform, out _);
    }

    internal bool TryGetLocalRenderTransformSnapshot(out Matrix transform, out Matrix inverseTransform)
    {
        Log.Debug("[UIElement] TryGetLocalRenderTransformSnapshot (with inverse) entered");
        return TryGetLocalRenderTransform(out transform, out inverseTransform);
    }

    public virtual void InvalidateMeasure()
    {
        Log.Debug("[UIElement] InvalidateMeasure entered");
        Dispatcher.VerifyAccess();
        if (NeedsMeasure)
        {
            Log.Debug("[UIElement] InvalidateMeasure early exit: NeedsMeasure already true");
            return;
        }

        NeedsMeasure = true;
        _measureInvalidationCount++;
        _layoutVersionStamp++;
        Log.Debug("[UIElement] InvalidateMeasure: NeedsMeasure=true, _measureInvalidationCount={Count}, _layoutVersionStamp={Stamp}", _measureInvalidationCount, _layoutVersionStamp);
        MarkSubtreeDirty();
        UiRoot.Current?.NotifyInvalidation(UiInvalidationType.Measure, this);
        InvalidateArrange();
        GetInvalidationParent()?.InvalidateMeasure();
        Log.Debug("[UIElement] InvalidateMeasure completed");
    }

    public virtual void InvalidateArrange()
    {
        Log.Debug("[UIElement] InvalidateArrange entered");
        Dispatcher.VerifyAccess();
        if (NeedsArrange)
        {
            Log.Debug("[UIElement] InvalidateArrange early exit: NeedsArrange already true");
            return;
        }

        NeedsArrange = true;
        _arrangeInvalidationCount++;
        _layoutVersionStamp++;
        Log.Debug("[UIElement] InvalidateArrange: NeedsArrange=true, _arrangeInvalidationCount={Count}, _layoutVersionStamp={Stamp}", _arrangeInvalidationCount, _layoutVersionStamp);
        MarkSubtreeDirty();
        UiRoot.Current?.NotifyInvalidation(UiInvalidationType.Arrange, this);
        InvalidateVisual();
        GetInvalidationParent()?.InvalidateArrange();
        Log.Debug("[UIElement] InvalidateArrange completed");
    }

    public virtual void InvalidateVisual()
    {
        Log.Debug("[UIElement] InvalidateVisual entered");
        Dispatcher.VerifyAccess();
        if (NeedsRender)
        {
            Log.Debug("[UIElement] InvalidateVisual: NeedsRender already true, ensuring render invalidation tracked");
            UiRoot.Current?.EnsureRenderInvalidationTracked(this);

            return;
        }

        NeedsRender = true;
        _renderInvalidationCount++;
        _renderVersionStamp++;
        Log.Debug("[UIElement] InvalidateVisual: NeedsRender=true, _renderInvalidationCount={Count}, _renderVersionStamp={Stamp}", _renderInvalidationCount, _renderVersionStamp);
        MarkSubtreeDirty();
        UiRoot.Current?.NotifyInvalidation(UiInvalidationType.Render, this);
        Log.Debug("[UIElement] InvalidateVisual completed");
    }

    public void InvalidateRender()
    {
        Log.Debug("[UIElement] InvalidateRender entered, delegating to InvalidateVisual");
        InvalidateVisual();
    }

    public virtual bool HitTest(Vector2 point)
    {
        Log.Debug("[UIElement] HitTest entered with point={Point}", point);
        if (!IsVisible || !IsEnabled || !IsHitTestVisible)
        {
            Log.Debug("[UIElement] HitTest early exit: IsVisible={IsVisible}, IsEnabled={IsEnabled}, IsHitTestVisible={IsHitTestVisible}", IsVisible, IsEnabled, IsHitTestVisible);
            return false;
        }

        if (!IsPointVisibleThroughClipChain(point))
        {
            Log.Debug("[UIElement] HitTest: point not visible through clip chain");
            return false;
        }

        var transformedBounds = _layoutSlot;
        if (TryGetTransformFromThisToRoot(out var transform))
        {
            Log.Debug("[UIElement] HitTest: applying transform from this to root");
            transformedBounds = TransformRect(transformedBounds, transform);
        }

        var result = point.X >= transformedBounds.X &&
               point.X <= transformedBounds.X + transformedBounds.Width &&
               point.Y >= transformedBounds.Y &&
               point.Y <= transformedBounds.Y + transformedBounds.Height;
        Log.Debug("[UIElement] HitTest result={Result}, transformedBounds={Bounds}", result, transformedBounds);
        return result;
    }

    protected bool IsPointVisibleThroughClipChain(Vector2 point)
    {
        Log.Debug("[UIElement] IsPointVisibleThroughClipChain entered with point={Point}", point);
        var accumulatedTransform = Matrix.Identity;
        var result = IsPointVisibleThroughClipChain(this, point, ref accumulatedTransform);
        Log.Debug("[UIElement] IsPointVisibleThroughClipChain result={Result}", result);
        return result;
    }

    public void AddHandler<TArgs>(RoutedEvent routedEvent, EventHandler<TArgs> handler)
        where TArgs : RoutedEventArgs
    {
        Log.Debug("[UIElement] AddHandler (single param) entered for event {EventName}", routedEvent.Name);
        AddHandler(routedEvent, handler, handledEventsToo: false);
    }

    public void AddHandler<TArgs>(
        RoutedEvent routedEvent,
        EventHandler<TArgs> handler,
        bool handledEventsToo)
        where TArgs : RoutedEventArgs
    {
        Log.Debug("[UIElement] AddHandler entered for event {EventName}, handledEventsToo={HandledEventsToo}", routedEvent.Name, handledEventsToo);

        if (!_routedHandlers.TryGetValue(routedEvent, out var handlers))
        {
            Log.Debug("[UIElement] AddHandler: creating new handler list for event {EventName}", routedEvent.Name);
            handlers = new List<RoutedHandlerEntry>();
            _routedHandlers[routedEvent] = handlers;
        }

        handlers.Add(new RoutedHandlerEntry(
            handler,
            (sender, routedArgs) =>
            {
                if (routedArgs is TArgs typedArgs)
                {
                    handler(sender, typedArgs);
                }
            },
            handledEventsToo));
        Log.Debug("[UIElement] AddHandler: handler count for {EventName} is now {Count}", routedEvent.Name, handlers.Count);
    }

    public void RemoveHandler<TArgs>(RoutedEvent routedEvent, EventHandler<TArgs> handler)
        where TArgs : RoutedEventArgs
    {
        Log.Debug("[UIElement] RemoveHandler entered for event {EventName}", routedEvent.Name);
        if (!_routedHandlers.TryGetValue(routedEvent, out var handlers))
        {
            Log.Debug("[UIElement] RemoveHandler early exit: no handlers found for event {EventName}", routedEvent.Name);
            return;
        }

        for (var i = handlers.Count - 1; i >= 0; i--)
        {
            if (handlers[i].OriginalHandler == (Delegate)handler)
            {
                Log.Debug("[UIElement] RemoveHandler: removing handler at index {Index} for event {EventName}", i, routedEvent.Name);
                handlers.RemoveAt(i);
                break;
            }
        }

        Log.Debug("[UIElement] RemoveHandler: handler count for {EventName} is now {Count}", routedEvent.Name, handlers.Count);
    }

    internal void SetVisualParent(UIElement? parent)
    {
        Log.Debug("[UIElement] SetVisualParent entered with parent={Parent}", parent?.GetType().Name ?? "null");
        if (ReferenceEquals(VisualParent, parent))
        {
            Log.Debug("[UIElement] SetVisualParent early exit: VisualParent unchanged");
            return;
        }

        var oldParent = VisualParent;
        VisualParent = parent;
        Log.Debug("[UIElement] SetVisualParent: VisualParent set, oldParent={OldParent}, newParent={NewParent}", oldParent?.GetType().Name ?? "null", parent?.GetType().Name ?? "null");
        OnVisualParentChanged(oldParent, parent);
        UiRoot.Current?.NotifyVisualStructureChanged(this, oldParent, parent);
        NotifyBindingTreeChanged(this);
        _suppressNextLogicalBindingTreeNotify = true;
        _suppressNextLogicalParentChanged = true;
        Log.Debug("[UIElement] SetVisualParent completed");
    }

    internal void SetLogicalParent(UIElement? parent)
    {
        Log.Debug("[UIElement] SetLogicalParent entered with parent={Parent}", parent?.GetType().Name ?? "null");
        if (ReferenceEquals(LogicalParent, parent))
        {
            Log.Debug("[UIElement] SetLogicalParent early exit: LogicalParent unchanged");
            return;
        }

        var oldParent = LogicalParent;
        LogicalParent = parent;
        Log.Debug("[UIElement] SetLogicalParent: LogicalParent set, oldParent={OldParent}, newParent={NewParent}", oldParent?.GetType().Name ?? "null", parent?.GetType().Name ?? "null");
        var shouldRunLogicalParentChanged = !(ReferenceEquals(parent, VisualParent) && _suppressNextLogicalParentChanged);
        Log.Debug("[UIElement] SetLogicalParent: shouldRunLogicalParentChanged={ShouldRun}", shouldRunLogicalParentChanged);
        if (shouldRunLogicalParentChanged)
        {
            OnLogicalParentChanged(oldParent, parent);
        }

        _suppressNextLogicalParentChanged = false;

        var shouldNotifyBindingTree = !ReferenceEquals(parent, VisualParent) && !_suppressNextLogicalBindingTreeNotify;
        Log.Debug("[UIElement] SetLogicalParent: shouldNotifyBindingTree={ShouldNotify}", shouldNotifyBindingTree);
        if (shouldNotifyBindingTree)
        {
            NotifyBindingTreeChanged(this);
        }

        _suppressNextLogicalBindingTreeNotify = false;
        Log.Debug("[UIElement] SetLogicalParent completed");
    }

    internal void SetLayoutSlot(LayoutRect layoutSlot)
    {
        Log.Debug("[UIElement] SetLayoutSlot entered with layoutSlot={LayoutSlot}", layoutSlot);
        if (!AreRectsEqual(_layoutSlot, layoutSlot))
        {
            _layoutVersionStamp++;
            Log.Debug("[UIElement] SetLayoutSlot: layout changed, _layoutVersionStamp={Stamp}", _layoutVersionStamp);
        }

        _layoutSlot = layoutSlot;
        Log.Debug("[UIElement] SetLayoutSlot completed");
    }

    protected virtual void OnVisualParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[UIElement] OnVisualParentChanged entered oldParent={OldParent}, newParent={NewParent}", oldParent?.GetType().Name ?? "null", newParent?.GetType().Name ?? "null");
        var inheritableProperties = new[]
        {
            UIElement.IsEnabledProperty,
            FrameworkElement.DataContextProperty,
            FrameworkElement.BindingGroupProperty,
            FrameworkElement.UseLayoutRoundingProperty
        };

        foreach (var property in inheritableProperties)
        {
            if (!property.IsApplicableTo(this))
            {
                Log.Debug("[UIElement] OnVisualParentChanged: property {PropertyName} not applicable to this element, skipping", property.Name);
                continue;
            }

            var metadata = property.GetMetadata(this);
            object? oldInheritedValue;
            object? newInheritedValue;
            if (oldParent == null)
            {
                Log.Debug("[UIElement] OnVisualParentChanged: oldParent is null, using metadata default for old value");
                oldInheritedValue = metadata.DefaultValue;
                newInheritedValue = ResolveInheritedValueFromParentChain(newParent, property);
            }
            else if (newParent == null)
            {
                Log.Debug("[UIElement] OnVisualParentChanged: newParent is null, using metadata default for new value");
                oldInheritedValue = ResolveInheritedValueFromParentChain(oldParent, property);
                newInheritedValue = metadata.DefaultValue;
            }
            else
            {
                oldInheritedValue = ResolveInheritedValueFromParentChain(oldParent, property);
                newInheritedValue = ResolveInheritedValueFromParentChain(newParent, property);
            }

            if (!Equals(oldInheritedValue, newInheritedValue))
            {
                Log.Debug("[UIElement] OnVisualParentChanged: property {PropertyName} inherited value changed, notifying", property.Name);
                NotifyInheritedPropertyChanged(property);
            }
        }

        Log.Debug("[UIElement] OnVisualParentChanged completed");
    }

    protected virtual void OnLogicalParentChanged(UIElement? oldParent, UIElement? newParent)
    {
        Log.Debug("[UIElement] OnLogicalParentChanged (base, no-op) oldParent={OldParent}, newParent={NewParent}", oldParent?.GetType().Name ?? "null", newParent?.GetType().Name ?? "null");
    }

    protected void RaiseRoutedEvent(RoutedEvent routedEvent, RoutedEventArgs args)
    {
        Log.Debug("[UIElement] RaiseRoutedEvent entered for event {EventName}, routingStrategy={RoutingStrategy}", routedEvent.Name, routedEvent.RoutingStrategy);
        args.OriginalSource ??= this;
        if (routedEvent.RoutingStrategy == RoutingStrategy.Direct)
        {
            Log.Debug("[UIElement] RaiseRoutedEvent: Direct strategy, invoking immediately");
            var classHandlerMilliseconds = 0d;
            var instanceHandlerMilliseconds = 0d;
            InvokeRoutedEvent(this, routedEvent, args, ref classHandlerMilliseconds, ref instanceHandlerMilliseconds);
            return;
        }

        var route = RentRoute();
        var routeBuildStart = Stopwatch.GetTimestamp();
        var classHandlerElapsedMilliseconds = 0d;
        var instanceHandlerElapsedMilliseconds = 0d;
        try
        {
            BuildRoute(this, route);
            var routeBuildMilliseconds = Stopwatch.GetElapsedTime(routeBuildStart).TotalMilliseconds;
            Log.Debug("[UIElement] RaiseRoutedEvent: route built with {RouteCount} elements in {RouteBuildMs}ms", route.Count, routeBuildMilliseconds);
            var routeTraverseStart = Stopwatch.GetTimestamp();

            if (routedEvent.RoutingStrategy == RoutingStrategy.Tunnel)
            {
                Log.Debug("[UIElement] RaiseRoutedEvent: Tunnel strategy, traversing in reverse");
                for (var i = route.Count - 1; i >= 0; i--)
                {
                    InvokeRoutedEvent(route[i], routedEvent, args, ref classHandlerElapsedMilliseconds, ref instanceHandlerElapsedMilliseconds);
                }

                return;
            }

            Log.Debug("[UIElement] RaiseRoutedEvent: Bubble strategy, traversing forward");
            for (var i = 0; i < route.Count; i++)
            {
                InvokeRoutedEvent(route[i], routedEvent, args, ref classHandlerElapsedMilliseconds, ref instanceHandlerElapsedMilliseconds);
            }

        }
        finally
        {
            Log.Debug("[UIElement] RaiseRoutedEvent: returning route to pool");
            ReturnRoute(route);
        }
    }

    internal void RaiseRoutedEventInternal(RoutedEvent routedEvent, RoutedEventArgs args)
    {
        Log.Debug("[UIElement] RaiseRoutedEventInternal entered for event {EventName}", routedEvent.Name);
        RaiseRoutedEvent(routedEvent, args);
    }

    internal bool HasRoutedHandlerForEvent(RoutedEvent routedEvent)
    {
        Log.Debug("[UIElement] HasRoutedHandlerForEvent entered for event {EventName}", routedEvent.Name);
        var result = _routedHandlers.TryGetValue(routedEvent, out var handlers) && handlers.Count > 0;
        Log.Debug("[UIElement] HasRoutedHandlerForEvent returning {Result}, handlerCount={Count}", result, handlers?.Count ?? 0);
        return result;
    }

    internal int GetRoutedHandlerCountForEvent(RoutedEvent routedEvent)
    {
        Log.Debug("[UIElement] GetRoutedHandlerCountForEvent entered for event {EventName}", routedEvent.Name);
        var result = _routedHandlers.TryGetValue(routedEvent, out var handlers) ? handlers.Count : 0;
        Log.Debug("[UIElement] GetRoutedHandlerCountForEvent returning {Count}", result);
        return result;
    }

    private static void NotifyBindingTreeChanged(UIElement root)
    {
        Log.Debug("[UIElement] NotifyBindingTreeChanged (static) entered for root");
        var visited = new HashSet<UIElement>();
        NotifyBindingTreeChanged(root, visited);
    }

    private static List<DependencyProperty> GetInheritablePropertiesForType(Type elementType)
    {
        Log.Debug("[UIElement] GetInheritablePropertiesForType entered for type {Type}", elementType.Name);
        lock (InheritablePropertyCacheLock)
        {
            if (InheritablePropertiesByType.TryGetValue(elementType, out var cached))
            {
                Log.Debug("[UIElement] GetInheritablePropertiesForType: cache hit, returning {Count} properties", cached.Count);
                return cached;
            }

            var properties = new List<DependencyProperty>();
            foreach (var property in DependencyProperty.GetRegisteredProperties())
            {
                if (!property.IsApplicableTo(elementType))
                {
                    continue;
                }

                if (property.GetMetadata(elementType).Inherits)
                {
                    properties.Add(property);
                }
            }

            InheritablePropertiesByType[elementType] = properties;
            Log.Debug("[UIElement] GetInheritablePropertiesForType: cache miss, cached {Count} properties for type {Type}", properties.Count, elementType.Name);
            return properties;
        }
    }

    private object? ResolveInheritedValueFromParentChain(UIElement? parent, DependencyProperty property)
    {
        Log.Debug("[UIElement] ResolveInheritedValueFromParentChain entered for property {PropertyName}", property.Name);
        var metadata = property.GetMetadata(this);
        for (var current = parent; current != null; current = current.VisualParent)
        {
            if (!property.IsApplicableTo(current))
            {
                Log.Debug("[UIElement] ResolveInheritedValueFromParentChain: property not applicable to {CurrentType}, continuing up chain", current.GetType().Name);
                continue;
            }

            var value = current.GetValue(property);
            Log.Debug("[UIElement] ResolveInheritedValueFromParentChain: found value at {CurrentType}", current.GetType().Name);
            return value;
        }

        Log.Debug("[UIElement] ResolveInheritedValueFromParentChain: no value found in parent chain, using metadata default");
        return metadata.DefaultValue;
    }

    private static void NotifyBindingTreeChanged(UIElement element, HashSet<UIElement> visited)
    {
        if (!visited.Add(element))
        {
            Log.Debug("[UIElement] NotifyBindingTreeChanged: element already visited, early exit");
            return;
        }

        Log.Debug("[UIElement] NotifyBindingTreeChanged: notifying target tree changed for element");
        BindingOperations.NotifyTargetTreeChanged(element);

        foreach (var child in element.GetVisualChildren())
        {
            Log.Debug("[UIElement] NotifyBindingTreeChanged: recursing into visual child");
            NotifyBindingTreeChanged(child, visited);
        }

        foreach (var child in element.GetLogicalChildren())
        {
            Log.Debug("[UIElement] NotifyBindingTreeChanged: recursing into logical child");
            NotifyBindingTreeChanged(child, visited);
        }
    }

    private static void BuildRoute(UIElement target, List<UIElement> route)
    {
        Log.Debug("[UIElement] BuildRoute entered for target");
        route.Clear();
        var depth = 0;
        for (var current = target; current != null; current = current.VisualParent)
        {
            route.Add(current);
            depth++;
        }
        Log.Debug("[UIElement] BuildRoute: built route with {Depth} elements", depth);
    }

    private static List<UIElement> RentRoute()
    {
        Log.Debug("[UIElement] RentRoute entered");
        var pool = _routePool;
        if (pool != null && pool.Count > 0)
        {
            var route = pool.Pop();
            Log.Debug("[UIElement] RentRoute: reusing pooled route");
            return route;
        }

        Log.Debug("[UIElement] RentRoute: creating new route list");
        return new List<UIElement>(8);
    }

    private static void ReturnRoute(List<UIElement> route)
    {
        Log.Debug("[UIElement] ReturnRoute entered, pool size before={PoolSize}", _routePool?.Count ?? 0);
        route.Clear();
        _routePool ??= new Stack<List<UIElement>>();
        if (_routePool.Count < RoutePoolMaxSize)
        {
            _routePool.Push(route);
            Log.Debug("[UIElement] ReturnRoute: returned route to pool, pool size now {PoolSize}", _routePool.Count);
        }
        else
        {
            Log.Debug("[UIElement] ReturnRoute: pool at max size {MaxSize}, discarding route", RoutePoolMaxSize);
        }
    }

    private void InvokeRoutedEvent(
        UIElement target,
        RoutedEvent routedEvent,
        RoutedEventArgs args,
        ref double classHandlerMilliseconds,
        ref double instanceHandlerMilliseconds)
    {
        Log.Debug("[UIElement] InvokeRoutedEvent entered for target type {TargetType}, event {EventName}", target.GetType().Name, routedEvent.Name);
        args.Source = target;
        target.DispatchRoutedEvent(routedEvent, args, ref classHandlerMilliseconds, ref instanceHandlerMilliseconds);
    }

    private void DispatchRoutedEvent(
        RoutedEvent routedEvent,
        RoutedEventArgs args,
        ref double classHandlerMilliseconds,
        ref double instanceHandlerMilliseconds)
    {
        Log.Debug("[UIElement] DispatchRoutedEvent entered for event {EventName}", routedEvent.Name);
        var classHandlerStart = Stopwatch.GetTimestamp();
        EventManager.InvokeClassHandlers(this, routedEvent, args);
        classHandlerMilliseconds += Stopwatch.GetElapsedTime(classHandlerStart).TotalMilliseconds;
        Log.Debug("[UIElement] DispatchRoutedEvent: class handlers took {ClassMs}ms", classHandlerMilliseconds);

        var instanceHandlerStart = Stopwatch.GetTimestamp();
        InvokeInstanceHandlers(routedEvent, args);
        instanceHandlerMilliseconds += Stopwatch.GetElapsedTime(instanceHandlerStart).TotalMilliseconds;
        Log.Debug("[UIElement] DispatchRoutedEvent: instance handlers took {InstanceMs}ms", instanceHandlerMilliseconds);
    }

    private static int CountClassHandlers(List<UIElement> route, RoutedEvent routedEvent)
    {
        Log.Debug("[UIElement] CountClassHandlers entered for event {EventName}", routedEvent.Name);
        var count = 0;
        for (var i = 0; i < route.Count; i++)
        {
            count += EventManager.GetClassHandlerCount(route[i].GetType(), routedEvent);
        }
        Log.Debug("[UIElement] CountClassHandlers returning {Count}", count);
        return count;
    }

    private static int CountInstanceHandlers(List<UIElement> route, RoutedEvent routedEvent)
    {
        Log.Debug("[UIElement] CountInstanceHandlers entered for event {EventName}", routedEvent.Name);
        var count = 0;
        for (var i = 0; i < route.Count; i++)
        {
            count += route[i].GetRoutedHandlerCountForEvent(routedEvent);
        }
        Log.Debug("[UIElement] CountInstanceHandlers returning {Count}", count);
        return count;
    }

    private void InvokeInstanceHandlers(RoutedEvent routedEvent, RoutedEventArgs args)
    {
        Log.Debug("[UIElement] InvokeInstanceHandlers entered for event {EventName}", routedEvent.Name);
        if (!_routedHandlers.TryGetValue(routedEvent, out var handlers))
        {
            Log.Debug("[UIElement] InvokeInstanceHandlers: no handlers found");
            return;
        }

        // Handlers are allowed to add/remove routed handlers while events dispatch.
        // Iterate over a snapshot to avoid collection-modified exceptions.
        var snapshot = handlers.ToArray();
        Log.Debug("[UIElement] InvokeInstanceHandlers: iterating over {SnapshotCount} handlers", snapshot.Length);
        var handlerIndex = 0;
        foreach (var handlerEntry in snapshot)
        {
            handlerIndex++;
            if (args.Handled && !handlerEntry.HandledEventsToo)
            {
                Log.Debug("[UIElement] InvokeInstanceHandlers: skipping handler {HandlerIndex} (args handled and HandledEventsToo=false)", handlerIndex);
                continue;
            }

            var handlerStart = Stopwatch.GetTimestamp();
            handlerEntry.Invoker(this, args);
            var handlerElapsed = Stopwatch.GetElapsedTime(handlerStart).TotalMilliseconds;
            Log.Debug("[UIElement] InvokeInstanceHandlers: handler {HandlerIndex} took {HandlerMs}ms", handlerIndex, handlerElapsed);
        }
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[UIElement] OnDependencyPropertyChanged entered for property {PropertyName}", args.Property.Name);
        base.OnDependencyPropertyChanged(args);

        var metadata = args.Property.GetMetadata(this);
        var options = metadata.Options;
        if ((options & FrameworkPropertyMetadataOptions.AffectsMeasure) != 0)
        {
            Log.Debug("[UIElement] OnDependencyPropertyChanged: property affects measure, invalidating");
            InvalidateMeasure();
        }

        if ((options & FrameworkPropertyMetadataOptions.AffectsArrange) != 0)
        {
            Log.Debug("[UIElement] OnDependencyPropertyChanged: property affects arrange, invalidating");
            InvalidateArrange();
        }

        if ((options & FrameworkPropertyMetadataOptions.AffectsRender) != 0)
        {
            Log.Debug("[UIElement] OnDependencyPropertyChanged: property affects render, invalidating");
            InvalidateVisual();
        }

        if (!metadata.Inherits)
        {
            Log.Debug("[UIElement] OnDependencyPropertyChanged: property does not inherit, early exit");
            return;
        }

        foreach (var child in GetVisualChildren())
        {
            Log.Debug("[UIElement] OnDependencyPropertyChanged: notifying child of inherited property change");
            child.NotifyInheritedPropertyChanged(args.Property);
        }
    }

    private bool TryGetTransformFromRootToThisInverse(out Matrix inverseTransform)
    {
        Log.Debug("[UIElement] TryGetTransformFromRootToThisInverse entered");
        return TryGetTransformFromRootToThisInverse(this, out inverseTransform);
    }

    private bool TryGetTransformFromThisToRoot(out Matrix transform)
    {
        Log.Debug("[UIElement] TryGetTransformFromThisToRoot entered");
        return TryGetTransformFromThisToRoot(this, out transform);
    }

    private static bool TryGetTransformFromThisToRoot(UIElement? element, out Matrix transform)
    {
        Log.Debug("[UIElement] TryGetTransformFromThisToRoot (static) entered");
        transform = Matrix.Identity;
        var hasTransform = false;
        var depth = 0;
        for (var current = element; current != null; current = current.VisualParent)
        {
            depth++;
            if (!current.TryGetLocalRenderTransform(out var localTransform, out _))
            {
                continue;
            }

            transform *= localTransform;
            hasTransform = true;
        }
        Log.Debug("[UIElement] TryGetTransformFromThisToRoot (static): traversed {Depth} elements, hasTransform={HasTransform}", depth, hasTransform);
        return hasTransform;
    }

    private static bool TryGetTransformFromRootToThisInverse(UIElement? element, out Matrix inverseTransform)
    {
        Log.Debug("[UIElement] TryGetTransformFromRootToThisInverse (static) entered");
        if (element == null)
        {
            Log.Debug("[UIElement] TryGetTransformFromRootToThisInverse (static): element is null, returning false");
            inverseTransform = Matrix.Identity;
            return false;
        }

        var hasTransform = TryGetTransformFromRootToThisInverse(element.VisualParent, out inverseTransform);
        if (!element.TryGetLocalRenderTransform(out _, out var localInverse))
        {
            Log.Debug("[UIElement] TryGetTransformFromRootToThisInverse (static): no local transform, returning hasTransform={HasTransform}", hasTransform);
            return hasTransform;
        }

        inverseTransform *= localInverse;
        Log.Debug("[UIElement] TryGetTransformFromRootToThisInverse (static): composed local inverse, hasTransform=true");
        return true;
    }

    private static bool IsPointVisibleThroughClipChain(UIElement? element, Vector2 point, ref Matrix accumulatedTransform)
    {
        Log.Debug("[UIElement] IsPointVisibleThroughClipChain (static) entered for element type {ElementType}", element?.GetType().Name ?? "null");
        if (element == null)
        {
            Log.Debug("[UIElement] IsPointVisibleThroughClipChain (static): element is null, returning true");
            return true;
        }

        if (!IsPointVisibleThroughClipChain(element.VisualParent, point, ref accumulatedTransform))
        {
            Log.Debug("[UIElement] IsPointVisibleThroughClipChain (static): parent chain returns false");
            return false;
        }

        var currentTransform = accumulatedTransform;
        if (element.TryGetLocalRenderTransform(out var localTransform, out _))
        {
            currentTransform = localTransform * accumulatedTransform;
            Log.Debug("[UIElement] IsPointVisibleThroughClipChain (static): applied local transform");
        }

        if (element.TryGetClipRect(out var clipRect))
        {
            var transformedClip = TransformRect(clipRect, currentTransform);
            if (!ContainsPoint(transformedClip, point))
            {
                Log.Debug("[UIElement] IsPointVisibleThroughClipChain (static): point outside clip rect");
                return false;
            }
        }

        accumulatedTransform = currentTransform;
        Log.Debug("[UIElement] IsPointVisibleThroughClipChain (static): returning true");
        return true;
    }

    internal void ClearMeasureInvalidation()
    {
        Log.Debug("[UIElement] ClearMeasureInvalidation entered");
        NeedsMeasure = false;
        Log.Debug("[UIElement] ClearMeasureInvalidation completed, NeedsMeasure=false");
    }

    internal void ClearArrangeInvalidation()
    {
        Log.Debug("[UIElement] ClearArrangeInvalidation entered");
        NeedsArrange = false;
        Log.Debug("[UIElement] ClearArrangeInvalidation completed, NeedsArrange=false");
    }

    internal void ClearRenderInvalidationShallow()
    {
        Log.Debug("[UIElement] ClearRenderInvalidationShallow entered");
        NeedsRender = false;
        SubtreeDirty = false;
        Log.Debug("[UIElement] ClearRenderInvalidationShallow completed, NeedsRender=false, SubtreeDirty=false");
    }

    internal void ClearRenderInvalidationRecursive()
    {
        Log.Debug("[UIElement] ClearRenderInvalidationRecursive entered");
        ClearRenderInvalidationShallow();
        var childCount = 0;
        foreach (var child in GetVisualChildren())
        {
            childCount++;
            child.ClearRenderInvalidationRecursive();
        }
        Log.Debug("[UIElement] ClearRenderInvalidationRecursive: cleared {ChildCount} children", childCount);
    }

    internal UIElement? GetInvalidationParent()
    {
        Log.Debug("[UIElement] GetInvalidationParent entered");
        var result = VisualParent ?? LogicalParent;
        Log.Debug("[UIElement] GetInvalidationParent returning {ParentType}", result?.GetType().Name ?? "null");
        return result;
    }

    private void MarkSubtreeDirty()
    {
        Log.Debug("[UIElement] MarkSubtreeDirty entered");
        var markedCount = 0;
        for (var current = this; current != null; current = current.GetInvalidationParent())
        {
            if (current.SubtreeDirty)
            {
                Log.Debug("[UIElement] MarkSubtreeDirty: element already dirty, stopping traversal");
                continue;
            }

            current.SubtreeDirty = true;
            markedCount++;
        }
        Log.Debug("[UIElement] MarkSubtreeDirty: marked {MarkedCount} elements dirty", markedCount);
    }

    private static bool AreRectsEqual(LayoutRect left, LayoutRect right)
    {
        const float epsilon = 0.0001f;
        var result = MathF.Abs(left.X - right.X) <= epsilon &&
               MathF.Abs(left.Y - right.Y) <= epsilon &&
               MathF.Abs(left.Width - right.Width) <= epsilon &&
               MathF.Abs(left.Height - right.Height) <= epsilon;
        Log.Debug("[UIElement] AreRectsEqual: left={Left}, right={Right}, result={Result}", left, right, result);
        return result;
    }

    private static LayoutRect TransformRect(LayoutRect rect, Matrix transform)
    {
        Log.Debug("[UIElement] TransformRect entered");
        if (transform == Matrix.Identity)
        {
            Log.Debug("[UIElement] TransformRect: transform is identity, returning original rect");
            return rect;
        }

        var topLeft = Vector2.Transform(new Vector2(rect.X, rect.Y), transform);
        var topRight = Vector2.Transform(new Vector2(rect.X + rect.Width, rect.Y), transform);
        var bottomLeft = Vector2.Transform(new Vector2(rect.X, rect.Y + rect.Height), transform);
        var bottomRight = Vector2.Transform(new Vector2(rect.X + rect.Width, rect.Y + rect.Height), transform);

        var minX = MathF.Min(MathF.Min(topLeft.X, topRight.X), MathF.Min(bottomLeft.X, bottomRight.X));
        var minY = MathF.Min(MathF.Min(topLeft.Y, topRight.Y), MathF.Min(bottomLeft.Y, bottomRight.Y));
        var maxX = MathF.Max(MathF.Max(topLeft.X, topRight.X), MathF.Max(bottomLeft.X, bottomRight.X));
        var maxY = MathF.Max(MathF.Max(topLeft.Y, topRight.Y), MathF.Max(bottomLeft.Y, bottomRight.Y));
        var result = new LayoutRect(minX, minY, maxX - minX, maxY - minY);
        Log.Debug("[UIElement] TransformRect returning {Result}", result);
        return result;
    }

    private static bool ContainsPoint(LayoutRect rect, Vector2 point)
    {
        Log.Debug("[UIElement] ContainsPoint entered rect={Rect}, point={Point}", rect, point);
        if (rect.Width < 0f || rect.Height < 0f)
        {
            Log.Debug("[UIElement] ContainsPoint: negative dimensions, returning false");
            return false;
        }

        var result = point.X >= rect.X &&
               point.X <= rect.X + rect.Width &&
               point.Y >= rect.Y &&
               point.Y <= rect.Y + rect.Height;
        Log.Debug("[UIElement] ContainsPoint returning {Result}", result);
        return result;
    }

    private static bool Intersects(LayoutRect rect, Rectangle clip)
    {
        Log.Debug("[UIElement] Intersects entered rect={Rect}, clip={Clip}", rect, clip);
        if (rect.Width <= 0f || rect.Height <= 0f || clip.Width <= 0 || clip.Height <= 0)
        {
            Log.Debug("[UIElement] Intersects: invalid dimensions, returning false");
            return false;
        }

        var rectRight = rect.X + rect.Width;
        var rectBottom = rect.Y + rect.Height;
        var clipRight = clip.X + clip.Width;
        var clipBottom = clip.Y + clip.Height;
        var result = rect.X < clipRight &&
               rectRight > clip.X &&
               rect.Y < clipBottom &&
               rectBottom > clip.Y;
        Log.Debug("[UIElement] Intersects returning {Result}", result);
        return result;
    }

    private void OnEffectChanged()
    {
        Log.Debug("[UIElement] OnEffectChanged entered, invalidating visual");
        InvalidateVisual();
    }

    private void OnRenderTransformChanged()
    {
        Log.Debug("[UIElement] OnRenderTransformChanged entered, invalidating visual");
        InvalidateVisual();
    }

    private static bool TryInvertMatrix(Matrix matrix, out Matrix inverse)
    {
        Log.Debug("[UIElement] TryInvertMatrix entered");
        inverse = Matrix.Invert(matrix);
        var result = IsFinite(inverse.M11) &&
               IsFinite(inverse.M12) &&
               IsFinite(inverse.M13) &&
               IsFinite(inverse.M14) &&
               IsFinite(inverse.M21) &&
               IsFinite(inverse.M22) &&
               IsFinite(inverse.M23) &&
               IsFinite(inverse.M24) &&
               IsFinite(inverse.M31) &&
               IsFinite(inverse.M32) &&
               IsFinite(inverse.M33) &&
               IsFinite(inverse.M34) &&
               IsFinite(inverse.M41) &&
               IsFinite(inverse.M42) &&
               IsFinite(inverse.M43) &&
               IsFinite(inverse.M44);
        Log.Debug("[UIElement] TryInvertMatrix returning {Result}", result);
        return result;
    }

    private static bool IsFinite(float value)
    {
        var result = !float.IsNaN(value) && !float.IsInfinity(value);
        Log.Debug("[UIElement] IsFinite({Value}) returning {Result}", value, result);
        return result;
    }

    private bool TryGetLocalRenderBounds(out LayoutRect bounds)
    {
        Log.Debug("[UIElement] TryGetLocalRenderBounds entered");
        var slot = LayoutSlot;
        if (slot.Width <= 0f || slot.Height <= 0f)
        {
            Log.Debug("[UIElement] TryGetLocalRenderBounds: invalid slot dimensions, returning false");
            bounds = slot;
            return false;
        }

        bounds = Effect?.GetRenderBounds(this) ?? slot;
        var result = bounds.Width > 0f && bounds.Height > 0f;
        Log.Debug("[UIElement] TryGetLocalRenderBounds returning {Result}, bounds={Bounds}", result, bounds);
        return result;
    }

    private readonly struct RoutedHandlerEntry
    {
        public RoutedHandlerEntry(
            Delegate originalHandler,
            Action<UIElement, RoutedEventArgs> invoker,
            bool handledEventsToo)
        {
            OriginalHandler = originalHandler;
            Invoker = invoker;
            HandledEventsToo = handledEventsToo;
        }

        public Delegate OriginalHandler { get; }

        public bool HandledEventsToo { get; }

        public Action<UIElement, RoutedEventArgs> Invoker { get; }
    }
}
