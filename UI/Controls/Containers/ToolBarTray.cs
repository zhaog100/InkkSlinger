using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ToolBarTray : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ToolBarTray>();

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(ToolBarTray),
            new FrameworkPropertyMetadata(Orientation.Vertical, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty BandSpacingProperty =
        DependencyProperty.Register(
            nameof(BandSpacing),
            typeof(float),
            typeof(ToolBarTray),
            new FrameworkPropertyMetadata(
                2f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public Orientation Orientation
    {
        get => GetValue<Orientation>(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    public float BandSpacing
    {
        get => GetValue<float>(BandSpacingProperty);
        set => SetValue(BandSpacingProperty, value);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ToolBarTray] MeasureOverride entered with availableSize={AvailableSize}", availableSize);

        var desired = Vector2.Zero;
        var first = true;

        var childCount = 0;
        foreach (var child in Children)
        {
            childCount++;
            Log.Debug("[ToolBarTray] MeasureOverride processing child {ChildIndex}", childCount);

            if (child is not FrameworkElement element)
            {
                Log.Debug("[ToolBarTray] MeasureOverride skipping non-FrameworkElement child at index {ChildIndex}", childCount);
                continue;
            }

            element.Measure(availableSize);
            var childSize = element.DesiredSize;
            Log.Debug("[ToolBarTray] MeasureOverride child {ChildIndex} desiredSize={DesiredSize}, orientation={Orientation}, isFirst={IsFirst}",
                childCount, childSize, Orientation, first);

            if (Orientation == Orientation.Vertical)
            {
                if (!first)
                {
                    Log.Debug("[ToolBarTray] MeasureOverride adding BandSpacing={BandSpacing} to Y (vertical, not first)", BandSpacing);
                    desired.Y += BandSpacing;
                }

                desired.Y += childSize.Y;
                desired.X = MathF.Max(desired.X, childSize.X);
                Log.Debug("[ToolBarTray] MeasureOverride vertical accumulation: desired={Desired}", desired);
            }
            else
            {
                if (!first)
                {
                    Log.Debug("[ToolBarTray] MeasureOverride adding BandSpacing={BandSpacing} to X (horizontal, not first)", BandSpacing);
                    desired.X += BandSpacing;
                }

                desired.X += childSize.X;
                desired.Y = MathF.Max(desired.Y, childSize.Y);
                Log.Debug("[ToolBarTray] MeasureOverride horizontal accumulation: desired={Desired}", desired);
            }

            first = false;
        }

        Log.Debug("[ToolBarTray] MeasureOverride exiting with desired={Desired}, totalChildren={TotalChildren}", desired, childCount);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[ToolBarTray] ArrangeOverride entered with finalSize={FinalSize}", finalSize);

        var x = LayoutSlot.X;
        var y = LayoutSlot.Y;
        var first = true;

        var childCount = 0;
        foreach (var child in Children)
        {
            childCount++;
            Log.Debug("[ToolBarTray] ArrangeOverride processing child {ChildIndex} at layout slot ({LayoutX}, {LayoutY})", childCount, x, y);

            if (child is not FrameworkElement element)
            {
                Log.Debug("[ToolBarTray] ArrangeOverride skipping non-FrameworkElement child at index {ChildIndex}", childCount);
                continue;
            }

            if (!first)
            {
                if (Orientation == Orientation.Vertical)
                {
                    Log.Debug("[ToolBarTray] ArrangeOverride adding BandSpacing={BandSpacing} to Y (vertical, not first)", BandSpacing);
                    y += BandSpacing;
                }
                else
                {
                    Log.Debug("[ToolBarTray] ArrangeOverride adding BandSpacing={BandSpacing} to X (horizontal, not first)", BandSpacing);
                    x += BandSpacing;
                }
            }

            if (Orientation == Orientation.Vertical)
            {
                var height = element.DesiredSize.Y;
                Log.Debug("[ToolBarTray] ArrangeOverride arranging vertical child {ChildIndex} at ({X}, {Y}) with width={Width}, height={Height}",
                    childCount, x, y, finalSize.X, height);
                element.Arrange(new LayoutRect(x, y, finalSize.X, height));
                y += height;
                Log.Debug("[ToolBarTray] ArrangeOverride vertical child {ChildIndex} arranged, next Y={NextY}", childCount, y);
            }
            else
            {
                var width = element.DesiredSize.X;
                Log.Debug("[ToolBarTray] ArrangeOverride arranging horizontal child {ChildIndex} at ({X}, {Y}) with width={Width}, height={Height}",
                    childCount, x, y, width, finalSize.Y);
                element.Arrange(new LayoutRect(x, y, width, finalSize.Y));
                x += width;
                Log.Debug("[ToolBarTray] ArrangeOverride horizontal child {ChildIndex} arranged, next X={NextX}", childCount, x);
            }

            first = false;
        }

        Log.Debug("[ToolBarTray] ArrangeOverride exiting with finalSize={FinalSize}, totalChildren={TotalChildren}", finalSize, childCount);
        return finalSize;
    }
}
