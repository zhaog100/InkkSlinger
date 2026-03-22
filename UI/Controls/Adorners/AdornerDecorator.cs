using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class AdornerDecorator : Decorator
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<AdornerDecorator>();

    private readonly AdornerLayer _adornerLayer;

    public AdornerDecorator()
    {
        Log.Debug("[AdornerDecorator] Constructor entry");
        _adornerLayer = new AdornerLayer();
        _adornerLayer.SetVisualParent(this);
        _adornerLayer.SetLogicalParent(this);
        Panel.SetZIndex(_adornerLayer, 1000);
        Log.Debug("[AdornerDecorator] Constructor exit, AdornerLayer created with ZIndex=1000");
    }

    public AdornerLayer AdornerLayer => _adornerLayer;

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[AdornerDecorator] GetVisualChildren entry, Child={ChildIsNull}", Child == null);
        if (Child != null)
        {
            Log.Debug("[AdornerDecorator] GetVisualChildren yielding Child");
            yield return Child;
        }

        Log.Debug("[AdornerDecorator] GetVisualChildren yielding AdornerLayer");
        yield return _adornerLayer;
    }

    internal override int GetVisualChildCountForTraversal()
    {
        var childCount = (Child != null ? 1 : 0) + 1;
        Log.Debug("[AdornerDecorator] GetVisualChildCountForTraversal returning {ChildCount}, Child={ChildIsNull}", childCount, Child == null);
        return childCount;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[AdornerDecorator] GetVisualChildAtForTraversal entry, index={Index}, Child={ChildIsNull}", index, Child == null);
        if (Child != null)
        {
            if (index == 0)
            {
                Log.Debug("[AdornerDecorator] GetVisualChildAtForTraversal returning Child at index 0");
                return Child;
            }

            if (index == 1)
            {
                Log.Debug("[AdornerDecorator] GetVisualChildAtForTraversal returning AdornerLayer at index 1");
                return _adornerLayer;
            }
        }
        else if (index == 0)
        {
            Log.Debug("[AdornerDecorator] GetVisualChildAtForTraversal returning AdornerLayer at index 0 (no child)");
            return _adornerLayer;
        }

        Log.Error("[AdornerDecorator] GetVisualChildAtForTraversal threw ArgumentOutOfRangeException for index={Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[AdornerDecorator] GetLogicalChildren entry, Child={ChildIsNull}", Child == null);
        if (Child != null)
        {
            Log.Debug("[AdornerDecorator] GetLogicalChildren yielding Child");
            yield return Child;
        }

        Log.Debug("[AdornerDecorator] GetLogicalChildren yielding AdornerLayer");
        yield return _adornerLayer;
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[AdornerDecorator] MeasureOverride entry, availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[AdornerDecorator] MeasureOverride base.MeasureOverride returned desired={Desired}", desired);
        _adornerLayer.Measure(availableSize);
        Log.Debug("[AdornerDecorator] MeasureOverride AdornerLayer measured, DesiredSize={AdornerDesiredSize}", _adornerLayer.DesiredSize);
        desired.X = MathF.Max(desired.X, _adornerLayer.DesiredSize.X);
        desired.Y = MathF.Max(desired.Y, _adornerLayer.DesiredSize.Y);
        Log.Debug("[AdornerDecorator] MeasureOverride exit, returning desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[AdornerDecorator] ArrangeOverride entry, finalSize={FinalSize}", finalSize);
        base.ArrangeOverride(finalSize);
        Log.Debug("[AdornerDecorator] ArrangeOverride base.ArrangeOverride completed");
        var layoutRect = new LayoutRect(LayoutSlot.X, LayoutSlot.Y, finalSize.X, finalSize.Y);
        Log.Debug("[AdornerDecorator] ArrangeOverride AdornerLayer arranging with layoutRect={LayoutRect}", layoutRect);
        _adornerLayer.Arrange(layoutRect);
        Log.Debug("[AdornerDecorator] ArrangeOverride exit, returning finalSize={FinalSize}", finalSize);
        return finalSize;
    }
}
