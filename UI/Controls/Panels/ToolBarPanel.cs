using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ToolBarPanel : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ToolBarPanel>();

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(ToolBarPanel),
            new FrameworkPropertyMetadata(Orientation.Horizontal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemSpacingProperty =
        DependencyProperty.Register(
            nameof(ItemSpacing),
            typeof(float),
            typeof(ToolBarPanel),
            new FrameworkPropertyMetadata(
                2f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public Orientation Orientation
    {
        get => GetValue<Orientation>(OrientationProperty);
        set
        {
            Log.Debug("[ToolBarPanel] Orientation set to {Orientation}", value);
            SetValue(OrientationProperty, value);
        }
    }

    public float ItemSpacing
    {
        get => GetValue<float>(ItemSpacingProperty);
        set
        {
            Log.Debug("[ToolBarPanel] ItemSpacing set to {ItemSpacing}", value);
            SetValue(ItemSpacingProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ToolBarPanel] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var desired = Vector2.Zero;
        var first = true;

        foreach (var child in Children)
        {
            if (child is not FrameworkElement element)
            {
                Log.Debug("[ToolBarPanel] MeasureOverride skipping non-FrameworkElement child of type {ChildType}", child.GetType().Name);
                continue;
            }

            element.Measure(availableSize);
            var childSize = element.DesiredSize;
            if (Orientation == Orientation.Horizontal)
            {
                if (!first)
                {
                    desired.X += ItemSpacing;
                    Log.Debug("[ToolBarPanel] MeasureOverride added ItemSpacing={ItemSpacing}, desired={Desired}", ItemSpacing, desired);
                }

                desired.X += childSize.X;
                desired.Y = MathF.Max(desired.Y, childSize.Y);
                Log.Debug("[ToolBarPanel] MeasureOverride horizontal branch: childSize={ChildSize}, desired={Desired}", childSize, desired);
            }
            else
            {
                if (!first)
                {
                    desired.Y += ItemSpacing;
                    Log.Debug("[ToolBarPanel] MeasureOverride added ItemSpacing={ItemSpacing}, desired={Desired}", ItemSpacing, desired);
                }

                desired.Y += childSize.Y;
                desired.X = MathF.Max(desired.X, childSize.X);
                Log.Debug("[ToolBarPanel] MeasureOverride vertical branch: childSize={ChildSize}, desired={Desired}", childSize, desired);
            }

            first = false;
        }

        Log.Debug("[ToolBarPanel] MeasureOverride exiting with desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ToolBarPanel] ArrangeOverride entered with finalSize={FinalSize}", finalSize);
        var x = LayoutSlot.X;
        var y = LayoutSlot.Y;
        var first = true;

        foreach (var child in Children)
        {
            if (child is not FrameworkElement element)
            {
                Log.Debug("[ToolBarPanel] ArrangeOverride skipping non-FrameworkElement child of type {ChildType}", child.GetType().Name);
                continue;
            }

            if (!first)
            {
                if (Orientation == Orientation.Horizontal)
                {
                    x += ItemSpacing;
                    Log.Debug("[ToolBarPanel] ArrangeOverride added horizontal ItemSpacing={ItemSpacing}, x={X}", ItemSpacing, x);
                }
                else
                {
                    y += ItemSpacing;
                    Log.Debug("[ToolBarPanel] ArrangeOverride added vertical ItemSpacing={ItemSpacing}, y={Y}", ItemSpacing, y);
                }
            }

            if (Orientation == Orientation.Horizontal)
            {
                var width = element.DesiredSize.X;
                element.Arrange(new LayoutRect(x, y, width, finalSize.Y));
                x += width;
                Log.Debug("[ToolBarPanel] ArrangeOverride horizontal arranged child at x={X}, width={Width}, finalSize={FinalSize}", x, width, finalSize);
            }
            else
            {
                var height = element.DesiredSize.Y;
                element.Arrange(new LayoutRect(x, y, finalSize.X, height));
                y += height;
                Log.Debug("[ToolBarPanel] ArrangeOverride vertical arranged child at y={Y}, height={Height}, finalSize={FinalSize}", y, height, finalSize);
            }

            first = false;
        }

        Log.Debug("[ToolBarPanel] ArrangeOverride exiting with finalSize={FinalSize}", finalSize);
        return finalSize;
    }
}
