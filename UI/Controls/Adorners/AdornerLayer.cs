using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class AdornerLayer : Panel, IUiRootUpdateParticipant
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<AdornerLayer>();

    private readonly Dictionary<UIElement, List<Adorner>> _adornersByElement = new();
    private readonly Dictionary<UIElement, EventHandler<DependencyPropertyChangedEventArgs>> _propertyHandlers = new();
    private readonly Dictionary<FrameworkElement, EventHandler> _layoutHandlers = new();
    private readonly Dictionary<Adorner, LayoutRect> _arrangedRects = new();

    public void AddAdorner(Adorner adorner)
    {
        Log.Debug("[AdornerLayer] AddAdorner(adorner={AdornerType}) entering", adorner?.GetType().Name);
        AddAdorner(adorner.AdornedElement, adorner);
        Log.Debug("[AdornerLayer] AddAdorner(adorner={AdornerType}) exiting", adorner?.GetType().Name);
    }

    public void AddAdorner(UIElement adornedElement, Adorner adorner)
    {
        Log.Debug("[AdornerLayer] AddAdorner(adornedElement={AdornedElementType}, adorner={AdornerType}) entering",
            adornedElement?.GetType().Name, adorner?.GetType().Name);

        if (adorner.Layer != null && !ReferenceEquals(adorner.Layer, this))
        {
            Log.Error("[AdornerLayer] AddAdorner failed: adorner {AdornerType} is already attached to a different AdornerLayer", adorner.GetType().Name);
            throw new InvalidOperationException(
                $"{adorner.GetType().Name} is already attached to a different AdornerLayer.");
        }

        if (!ReferenceEquals(adorner.AdornedElement, adornedElement))
        {
            Log.Error("[AdornerLayer] AddAdorner failed: adorner {AdornerType} is bound to a different adorned element", adorner.GetType().Name);
            throw new InvalidOperationException(
                $"{adorner.GetType().Name} is bound to a different adorned element.");
        }

        if (ContainsAdorner(adorner))
        {
            Log.Debug("[AdornerLayer] AddAdorner adorner already present, ensuring tracking registration");
            EnsureTrackingRegistration(adornedElement, adorner);
            Log.Debug("[AdornerLayer] AddAdorner early return - adorner already present");
            return;
        }

        if (!_adornersByElement.TryGetValue(adornedElement, out var list))
        {
            Log.Debug("[AdornerLayer] AddAdorner creating new adorner list for element {AdornedElementType}", adornedElement.GetType().Name);
            list = new List<Adorner>();
            _adornersByElement[adornedElement] = list;
            Log.Debug("[AdornerLayer] AddAdorner subscribing to adorned element {AdornedElementType}", adornedElement.GetType().Name);
            SubscribeToAdornedElement(adornedElement);
        }

        if (!list.Contains(adorner))
        {
            Log.Debug("[AdornerLayer] AddAdorner adding adorner to list, count before={Count}", list.Count);
            list.Add(adorner);
            Log.Debug("[AdornerLayer] AddAdorner adorner added, count after={Count}", list.Count);
        }

        adorner.Layer = this;
        Log.Debug("[AdornerLayer] AddAdorner adding adorner as child");
        AddChild(adorner);
        Log.Debug("[AdornerLayer] AddAdorner removing arranged rect for adorner");
        _arrangedRects.Remove(adorner);
        Log.Debug("[AdornerLayer] AddAdorner invalidating arrange");
        InvalidateArrange();
        Log.Debug("[AdornerLayer] AddAdorner(adornedElement={AdornedElementType}, adorner={AdornerType}) exiting",
            adornedElement?.GetType().Name, adorner?.GetType().Name);
    }

    public bool RemoveAdorner(Adorner adorner)
    {
        Log.Debug("[AdornerLayer] RemoveAdorner(adorner={AdornerType}) entering", adorner?.GetType().Name);
        var removed = false;
        if (_adornersByElement.TryGetValue(adorner.AdornedElement, out var list))
        {
            Log.Debug("[AdornerLayer] RemoveAdorner found list for adorned element, count={Count}", list.Count);
            removed = list.Remove(adorner);
            Log.Debug("[AdornerLayer] RemoveAdorner removed={Removed} from list, count after={Count}", removed, list.Count);
            if (list.Count == 0)
            {
                Log.Debug("[AdornerLayer] RemoveAdorner list empty, unsubscribing and removing entry");
                UnsubscribeFromAdornedElement(adorner.AdornedElement);
                _adornersByElement.Remove(adorner.AdornedElement);
            }
        }

        removed |= RemoveChild(adorner);
        Log.Debug("[AdornerLayer] RemoveAdorner removed={Removed} from children", removed);
        _arrangedRects.Remove(adorner);
        adorner.Layer = null;
        Log.Debug("[AdornerLayer] RemoveAdorner(adorner={AdornerType}) exiting, removed={Removed}", adorner?.GetType().Name, removed);
        return removed;
    }

    public void ClearAdorners(UIElement adornedElement)
    {
        Log.Debug("[AdornerLayer] ClearAdorners(adornedElement={AdornedElementType}) entering", adornedElement?.GetType().Name);
        if (!_adornersByElement.TryGetValue(adornedElement, out var list))
        {
            Log.Debug("[AdornerLayer] ClearAdorners early return - no adorners found for element");
            return;
        }

        Log.Debug("[AdornerLayer] ClearAdorners found {Count} adorners to remove", list.Count);
        var snapshot = list.ToArray();
        foreach (var adorner in snapshot)
        {
            Log.Debug("[AdornerLayer] ClearAdorners removing adorner {AdornerType}", adorner.GetType().Name);
            RemoveAdorner(adorner);
        }
        Log.Debug("[AdornerLayer] ClearAdorners(adornedElement={AdornedElementType}) exiting", adornedElement?.GetType().Name);
    }

    public void ClearAllAdorners()
    {
        Log.Debug("[AdornerLayer] ClearAllAdorners entering");
        var snapshot = new List<Adorner>();
        foreach (var child in Children)
        {
            if (child is Adorner adorner)
            {
                Log.Debug("[AdornerLayer] ClearAllAdorners found adorner child {AdornerType}", adorner.GetType().Name);
                snapshot.Add(adorner);
            }
        }

        Log.Debug("[AdornerLayer] ClearAllAdorners found {Count} adorners to remove", snapshot.Count);
        foreach (var adorner in snapshot)
        {
            Log.Debug("[AdornerLayer] ClearAllAdorners removing adorner {AdornerType}", adorner.GetType().Name);
            RemoveAdorner(adorner);
        }
        Log.Debug("[AdornerLayer] ClearAllAdorners exiting");
    }

    public IReadOnlyList<Adorner> GetAdorners(UIElement adornedElement)
    {
        Log.Debug("[AdornerLayer] GetAdorners(adornedElement={AdornedElementType}) entering", adornedElement?.GetType().Name);
        if (_adornersByElement.TryGetValue(adornedElement, out var list))
        {
            Log.Debug("[AdornerLayer] GetAdorners found {Count} adorners for element", list.Count);
            Log.Debug("[AdornerLayer] GetAdorners(adornedElement={AdornedElementType}) exiting with list", adornedElement?.GetType().Name);
            return list;
        }

        Log.Debug("[AdornerLayer] GetAdorners no adorners found, returning empty array");
        Log.Debug("[AdornerLayer] GetAdorners(adornedElement={AdornedElementType}) exiting with empty array", adornedElement?.GetType().Name);
        return Array.Empty<Adorner>();
    }

    public static AdornerLayer? GetAdornerLayer(UIElement element)
    {
        Log.Debug("[AdornerLayer] GetAdornerLayer(element={ElementType}) entering", element?.GetType().Name);
        for (var current = element; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            Log.Debug("[AdornerLayer] GetAdornerLayer traversing to parent {ParentType}", current?.GetType().Name);
            if (current is AdornerDecorator decorator)
            {
                Log.Debug("[AdornerLayer] GetAdornerLayer found AdornerDecorator, returning its AdornerLayer");
                Log.Debug("[AdornerLayer] GetAdornerLayer(element={ElementType}) exiting with AdornerLayer", element?.GetType().Name);
                return decorator.AdornerLayer;
            }

            if (current is AdornerLayer layer)
            {
                Log.Debug("[AdornerLayer] GetAdornerLayer found AdornerLayer directly");
                Log.Debug("[AdornerLayer] GetAdornerLayer(element={ElementType}) exiting with AdornerLayer", element?.GetType().Name);
                return layer;
            }
        }

        Log.Debug("[AdornerLayer] GetAdornerLayer reached end of parent chain, returning null");
        Log.Debug("[AdornerLayer] GetAdornerLayer(element={ElementType}) exiting with null", element?.GetType().Name);
        return null;
    }

    public static bool Attach(UIElement adornedElement, Adorner adorner)
    {
        Log.Debug("[AdornerLayer] Attach(adornedElement={AdornedElementType}, adorner={AdornerType}) entering",
            adornedElement?.GetType().Name, adorner?.GetType().Name);
        var layer = GetAdornerLayer(adornedElement);
        if (layer == null)
        {
            Log.Warning("[AdornerLayer] Attach could not find AdornerLayer for element");
            Log.Debug("[AdornerLayer] Attach(adornedElement={AdornedElementType}, adorner={AdornerType}) exiting with false", adornedElement?.GetType().Name, adorner?.GetType().Name);
            return false;
        }

        Log.Debug("[AdornerLayer] Attach found layer, adding adorner");
        layer.AddAdorner(adornedElement, adorner);
        Log.Debug("[AdornerLayer] Attach(adornedElement={AdornedElementType}, adorner={AdornerType}) exiting with true", adornedElement?.GetType().Name, adorner?.GetType().Name);
        return true;
    }

    public static bool Detach(UIElement adornedElement, Adorner adorner)
    {
        Log.Debug("[AdornerLayer] Detach(adornedElement={AdornedElementType}, adorner={AdornerType}) entering",
            adornedElement?.GetType().Name, adorner?.GetType().Name);
        var layer = GetAdornerLayer(adornedElement);
        var result = layer != null && layer.RemoveAdorner(adorner);
        Log.Debug("[AdornerLayer] Detach(adornedElement={AdornedElementType}, adorner={AdornerType}) exiting with {Result}",
            adornedElement?.GetType().Name, adorner?.GetType().Name, result);
        return result;
    }

    public override bool HitTest(Vector2 point)
    {
        Log.Debug("[AdornerLayer] HitTest(point={Point}) entering", point);
        if (!IsVisible || !IsEnabled || !IsHitTestVisible)
        {
            Log.Debug("[AdornerLayer] HitTest early return false - not visible/enabled/hit-testable");
            return false;
        }

        if (!IsPointVisibleThroughClipChain(point))
        {
            Log.Debug("[AdornerLayer] HitTest early return false - point clipped");
            return false;
        }

        foreach (var child in Children)
        {
            Log.Debug("[AdornerLayer] HitTest testing child {ChildType}", child.GetType().Name);
            if (child.HitTest(point))
            {
                Log.Debug("[AdornerLayer] HitTest child {ChildType} hit, returning true", child.GetType().Name);
                return true;
            }
        }

        // Pass through when no interactive adorner child is hit.
        Log.Debug("[AdornerLayer] HitTest no child hit, returning false");
        return false;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[AdornerLayer] ArrangeOverride(finalSize={FinalSize}) entering", finalSize);
        Log.Debug("[AdornerLayer] ArrangeOverride pruning detached adorners");
        PruneDetachedAdorners();
        Log.Debug("[AdornerLayer] ArrangeOverride arranging adorners with forceArrange=true");
        ArrangeAdorners(forceArrange: true);
        Log.Debug("[AdornerLayer] ArrangeOverride(finalSize={FinalSize}) exiting with {FinalSize}", finalSize, finalSize);
        return finalSize;
    }

    public override void Update(GameTime gameTime)
    {
        Log.Debug("[AdornerLayer] Update(gameTime={GameTime}) entering", gameTime?.TotalGameTime);
        Log.Debug("[AdornerLayer] Update calling UpdateAdornersForFrame");
        UpdateAdornersForFrame();
        Log.Debug("[AdornerLayer] Update calling base.Update");
        base.Update(gameTime);
        Log.Debug("[AdornerLayer] Update(gameTime={GameTime}) exiting", gameTime?.TotalGameTime);
    }

    bool IUiRootUpdateParticipant.IsFrameUpdateActive => Children.Count > 0;

    void IUiRootUpdateParticipant.UpdateFromUiRoot(GameTime gameTime)
    {
        Log.Debug("[AdornerLayer] UpdateFromUiRoot(gameTime={GameTime}) entering", gameTime?.TotalGameTime);
        _ = gameTime;
        Log.Debug("[AdornerLayer] UpdateFromUiRoot recording update call from UI root");
        RecordUpdateCallFromUiRoot();
        Log.Debug("[AdornerLayer] UpdateFromUiRoot calling UpdateAdornersForFrame");
        UpdateAdornersForFrame();
        Log.Debug("[AdornerLayer] UpdateFromUiRoot(gameTime={GameTime}) exiting", gameTime?.TotalGameTime);
    }

    private void UpdateAdornersForFrame()
    {
        Log.Debug("[AdornerLayer] UpdateAdornersForFrame entering");
        Log.Debug("[AdornerLayer] UpdateAdornersForFrame pruning detached adorners");
        PruneDetachedAdorners();
        Log.Debug("[AdornerLayer] UpdateAdornersForFrame arranging adorners with forceArrange=false");
        ArrangeAdorners(forceArrange: false);
        Log.Debug("[AdornerLayer] UpdateAdornersForFrame exiting");
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[AdornerLayer] TryGetClipRect entering");
        clipRect = LayoutSlot;
        var hasClip = clipRect.Width > 0f && clipRect.Height > 0f;
        Log.Debug("[AdornerLayer] TryGetClipRect clipRect={ClipRect}, hasClip={HasClip}", clipRect, hasClip);
        Log.Debug("[AdornerLayer] TryGetClipRect exiting with {HasClip}", hasClip);
        return hasClip;
    }

    private bool ContainsAdorner(Adorner adorner)
    {
        Log.Debug("[AdornerLayer] ContainsAdorner(adorner={AdornerType}) entering", adorner?.GetType().Name);
        foreach (var child in Children)
        {
            Log.Debug("[AdornerLayer] ContainsAdorner checking child {ChildType}", child.GetType().Name);
            if (ReferenceEquals(child, adorner))
            {
                Log.Debug("[AdornerLayer] ContainsAdorner found match, returning true");
                return true;
            }
        }

        Log.Debug("[AdornerLayer] ContainsAdorner no match found, returning false");
        return false;
    }

    private void EnsureTrackingRegistration(UIElement adornedElement, Adorner adorner)
    {
        Log.Debug("[AdornerLayer] EnsureTrackingRegistration(adornedElement={AdornedElementType}, adorner={AdornerType}) entering",
            adornedElement?.GetType().Name, adorner?.GetType().Name);
        if (!_adornersByElement.TryGetValue(adornedElement, out var list))
        {
            Log.Debug("[AdornerLayer] EnsureTrackingRegistration creating new list for element");
            list = new List<Adorner>();
            _adornersByElement[adornedElement] = list;
            Log.Debug("[AdornerLayer] EnsureTrackingRegistration subscribing to adorned element");
            SubscribeToAdornedElement(adornedElement);
        }

        if (!list.Contains(adorner))
        {
            Log.Debug("[AdornerLayer] EnsureTrackingRegistration adding adorner, count before={Count}", list.Count);
            list.Add(adorner);
            Log.Debug("[AdornerLayer] EnsureTrackingRegistration adorner added, count after={Count}", list.Count);
        }
        Log.Debug("[AdornerLayer] EnsureTrackingRegistration(adornedElement={AdornedElementType}, adorner={AdornerType}) exiting",
            adornedElement?.GetType().Name, adorner?.GetType().Name);
    }

    private void PruneDetachedAdorners()
    {
        Log.Debug("[AdornerLayer] PruneDetachedAdorners entering, childCount={ChildCount}", Children.Count);
        if (Children.Count == 0)
        {
            Log.Debug("[AdornerLayer] PruneDetachedAdorners early return - no children");
            return;
        }

        var layerRoot = GetVisualRoot();
        Log.Debug("[AdornerLayer] PruneDetachedAdorners layerRoot={LayerRootType}", layerRoot?.GetType().Name);
        var stale = new List<Adorner>();
        foreach (var child in Children)
        {
            if (child is not Adorner adorner)
            {
                Log.Debug("[AdornerLayer] PruneDetachedAdorners skipping non-Adorner child {ChildType}", child.GetType().Name);
                continue;
            }

            Log.Debug("[AdornerLayer] PruneDetachedAdorners checking adorner {AdornerType} against layerRoot", adorner.GetType().Name);
            if (!ReferenceEquals(layerRoot, adorner.AdornedElement.GetVisualRoot()))
            {
                Log.Debug("[AdornerLayer] PruneDetachedAdorners adorner is stale, adding to prune list");
                stale.Add(adorner);
            }
        }

        Log.Debug("[AdornerLayer] PruneDetachedAdorners stale count={StaleCount}", stale.Count);
        foreach (var adorner in stale)
        {
            Log.Debug("[AdornerLayer] PruneDetachedAdorners removing stale adorner {AdornerType}", adorner.GetType().Name);
            RemoveAdorner(adorner);
        }
        Log.Debug("[AdornerLayer] PruneDetachedAdorners exiting");
    }

    private void ArrangeAdorners(bool forceArrange)
    {
        Log.Debug("[AdornerLayer] ArrangeAdorners(forceArrange={ForceArrange}) entering", forceArrange);
        foreach (var child in Children)
        {
            if (child is not Adorner adorner)
            {
                Log.Debug("[AdornerLayer] ArrangeAdorners skipping non-Adorner child {ChildType}", child.GetType().Name);
                continue;
            }

            Log.Debug("[AdornerLayer] ArrangeAdorners arranging adorner {AdornerType}", adorner.GetType().Name);
            var rect = adorner.GetAdornerLayoutRect();
            Log.Debug("[AdornerLayer] ArrangeAdorners adorner rect={Rect}", rect);
            if (!forceArrange &&
                _arrangedRects.TryGetValue(adorner, out var previous) &&
                AreRectsEqual(previous, rect))
            {
                Log.Debug("[AdornerLayer] ArrangeAdorners skipping adorner - rect unchanged (forceArrange=false)");
                continue;
            }

            Log.Debug("[AdornerLayer] ArrangeAdorners calling Arrange on adorner with rect={Rect}", rect);
            adorner.Arrange(rect);
            _arrangedRects[adorner] = rect;
            Log.Debug("[AdornerLayer] ArrangeAdorners stored arranged rect for adorner");
        }
        Log.Debug("[AdornerLayer] ArrangeAdorners(forceArrange={ForceArrange}) exiting", forceArrange);
    }

    private static bool AreRectsEqual(LayoutRect left, LayoutRect right)
    {
        Log.Debug("[AdornerLayer] AreRectsEqual(left={Left}, right={Right}) entering", left, right);
        const float epsilon = 0.0001f;
        var result = MathF.Abs(left.X - right.X) <= epsilon &&
               MathF.Abs(left.Y - right.Y) <= epsilon &&
               MathF.Abs(left.Width - right.Width) <= epsilon &&
               MathF.Abs(left.Height - right.Height) <= epsilon;
        Log.Debug("[AdornerLayer] AreRectsEqual(left={Left}, right={Right}) exiting with {Result}", left, right, result);
        return result;
    }

    private void SubscribeToAdornedElement(UIElement element)
    {
        Log.Debug("[AdornerLayer] SubscribeToAdornedElement(element={ElementType}) entering", element?.GetType().Name);
        EventHandler<DependencyPropertyChangedEventArgs> propertyHandler = (_, _) => InvalidateArrange();
        element.DependencyPropertyChanged += propertyHandler;
        _propertyHandlers[element] = propertyHandler;
        Log.Debug("[AdornerLayer] SubscribeToAdornedElement registered property handler");

        if (element is FrameworkElement frameworkElement)
        {
            Log.Debug("[AdornerLayer] SubscribeToAdornedElement element is FrameworkElement, registering layout handler");
            EventHandler layoutHandler = (_, _) => InvalidateArrange();
            frameworkElement.LayoutUpdated += layoutHandler;
            _layoutHandlers[frameworkElement] = layoutHandler;
        }
        Log.Debug("[AdornerLayer] SubscribeToAdornedElement(element={ElementType}) exiting", element?.GetType().Name);
    }

    private void UnsubscribeFromAdornedElement(UIElement element)
    {
        Log.Debug("[AdornerLayer] UnsubscribeFromAdornedElement(element={ElementType}) entering", element?.GetType().Name);
        if (_propertyHandlers.TryGetValue(element, out var propertyHandler))
        {
            Log.Debug("[AdornerLayer] UnsubscribeFromAdornedElement removing property handler");
            element.DependencyPropertyChanged -= propertyHandler;
            _propertyHandlers.Remove(element);
        }

        if (element is FrameworkElement frameworkElement &&
            _layoutHandlers.TryGetValue(frameworkElement, out var layoutHandler))
        {
            Log.Debug("[AdornerLayer] UnsubscribeFromAdornedElement removing layout handler");
            frameworkElement.LayoutUpdated -= layoutHandler;
            _layoutHandlers.Remove(frameworkElement);
        }
        Log.Debug("[AdornerLayer] UnsubscribeFromAdornedElement(element={ElementType}) exiting", element?.GetType().Name);
    }
}
