using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public abstract class AnchoredAdorner : Adorner
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<AnchoredAdorner>();

    protected AnchoredAdorner(UIElement adornedElement)
        : base(adornedElement)
    {
        Log.Debug("[AnchoredAdorner] Constructor called with adornedElement={AdornedElementType}", adornedElement?.GetType().Name ?? "null");
    }

    public AdornerTrackingMode TrackingMode { get; set; } = AdornerTrackingMode.RenderBounds;

    protected override LayoutRect GetAdornedBounds()
    {
        Log.Debug("[AnchoredAdorner] GetAdornedBounds called, TrackingMode={TrackingMode}", TrackingMode);

        LayoutRect targetBounds;
        switch (TrackingMode)
        {
            case AdornerTrackingMode.LayoutSlot:
                Log.Debug("[AnchoredAdorner] GetAdornedBounds tracking LayoutSlot");
                targetBounds = AdornedElement.LayoutSlot;
                break;
            case AdornerTrackingMode.RenderBounds:
            default:
                Log.Debug("[AnchoredAdorner] GetAdornedBounds tracking RenderBounds");
                targetBounds = AdornedElement.TryGetRenderBoundsInRootSpace(out var renderBounds)
                    ? renderBounds
                    : AdornedElement.LayoutSlot;
                break;
        }

        var result = GetAnchorRect(targetBounds);
        Log.Debug("[AnchoredAdorner] GetAdornedBounds returning bounds={Bounds}", result);
        return result;
    }

    protected virtual LayoutRect GetAnchorRect(LayoutRect targetBounds)
    {
        Log.Debug("[AnchoredAdorner] GetAnchorRect called with targetBounds={TargetBounds}", targetBounds);
        Log.Debug("[AnchoredAdorner] GetAnchorRect returning targetBounds unchanged={TargetBounds}", targetBounds);
        return targetBounds;
    }

    protected sealed override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[AnchoredAdorner] OnRender called with spriteBatch={SpriteBatch}, LayoutSlot={LayoutSlot}", spriteBatch != null, LayoutSlot);
        OnRenderAdorner(spriteBatch, LayoutSlot);
        Log.Debug("[AnchoredAdorner] OnRender completed");
    }

    protected virtual void OnRenderAdorner(SpriteBatch spriteBatch, LayoutRect rect)
    {
        Log.Debug("[AnchoredAdorner] OnRenderAdorner called with spriteBatch={SpriteBatch}, rect={Rect}", spriteBatch != null, rect);
    }
}
