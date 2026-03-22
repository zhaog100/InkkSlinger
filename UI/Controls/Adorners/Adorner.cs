using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class Adorner : FrameworkElement
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Adorner>();

    protected Adorner(UIElement adornedElement)
    {
        Log.Debug("[Adorner] Constructor entry with adornedElement={AdornedElementType}", adornedElement?.GetType().Name ?? "null");
        AdornedElement = adornedElement;
        IsHitTestVisible = false;
        Log.Information("[Adorner] Adorner constructed with IsHitTestVisible=false, adornedElement={AdornedElementType}", adornedElement?.GetType().Name ?? "null");
    }

    public UIElement AdornedElement { get; }

    internal AdornerLayer? Layer { get; set; }

    internal LayoutRect LastAdornerRectForTesting { get; private set; }

    internal LayoutRect GetAdornerLayoutRect()
    {
        Log.Debug("[Adorner] GetAdornerLayoutRect entry");
        var rect = GetAdornedBounds();
        LastAdornerRectForTesting = rect;
        Log.Debug("[Adorner] GetAdornerLayoutRect exit with rect={Rect}", rect);
        return rect;
    }

    protected virtual LayoutRect GetAdornedBounds()
    {
        Log.Debug("[Adorner] GetAdornedBounds entry");
        if (AdornedElement.TryGetRenderBoundsInRootSpace(out var renderBounds))
        {
            Log.Debug("[Adorner] GetAdornedBounds early exit - using renderBounds={RenderBounds}", renderBounds);
            return renderBounds;
        }

        var slot = AdornedElement.LayoutSlot;
        Log.Debug("[Adorner] GetAdornedBounds exit - using LayoutSlot={LayoutSlot}", slot);
        return slot;
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[Adorner] TryGetClipRect entry");
        if (TryFindAncestorScrollViewer(AdornedElement, out var scrollViewer) &&
            scrollViewer != null &&
            scrollViewer.TryGetContentViewportClipRect(out clipRect))
        {
            var hasClip = clipRect.Width > 0f && clipRect.Height > 0f;
            Log.Debug("[Adorner] TryGetClipRect exit - found clip, hasClip={HasClip}, clipRect={ClipRect}", hasClip, clipRect);
            return hasClip;
        }

        clipRect = default;
        Log.Debug("[Adorner] TryGetClipRect exit - no clip found, returning default");
        return false;
    }

    private static bool TryFindAncestorScrollViewer(UIElement start, out ScrollViewer? scrollViewer)
    {
        Log.Debug("[Adorner] TryFindAncestorScrollViewer entry with start={StartType}", start.GetType().Name);
        for (var current = start.VisualParent ?? start.LogicalParent; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            Log.Debug("[Adorner] TryFindAncestorScrollViewer loop iteration, current={CurrentType}", current.GetType().Name);
            if (current is ScrollViewer found)
            {
                scrollViewer = found;
                Log.Information("[Adorner] TryFindAncestorScrollViewer exit - found ScrollViewer");
                return true;
            }
        }

        scrollViewer = null;
        Log.Debug("[Adorner] TryFindAncestorScrollViewer exit - no ScrollViewer found, returning null");
        return false;
    }
}
