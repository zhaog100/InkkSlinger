using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class StackPanel : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<StackPanel>();

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(StackPanel),
            new FrameworkPropertyMetadata(Orientation.Vertical, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public Orientation Orientation
    {
        get
        {
            var value = GetValue<Orientation>(OrientationProperty);
            Log.Debug("[StackPanel] Orientation getter returning {Orientation}", value);
            return value;
        }
        set
        {
            Log.Debug("[StackPanel] Orientation setter called with {Orientation}, previous value was {PreviousOrientation}", value, Orientation);
            SetValue(OrientationProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[StackPanel] MeasureOverride entered with availableSize={AvailableSize}", availableSize);

        var desired = Vector2.Zero;
        var childAvailable = Orientation == Orientation.Vertical
            ? new Vector2(availableSize.X, float.PositiveInfinity)
            : new Vector2(float.PositiveInfinity, availableSize.Y);

        Log.Debug("[StackPanel] MeasureOverride using childAvailable={ChildAvailable}", childAvailable);

        var childCount = 0;
        var skippedCount = 0;

        foreach (var child in Children)
        {
            childCount++;
            if (child is not FrameworkElement frameworkChild)
            {
                skippedCount++;
                Log.Debug("[StackPanel] MeasureOverride skipping non-FrameworkElement child at index {Index}", childCount - 1);
                continue;
            }

            frameworkChild.Measure(childAvailable);
            var childDesired = frameworkChild.DesiredSize;
            Log.Debug("[StackPanel] MeasureOverride child[{Index}] measured desired={ChildDesired}", childCount - 1, childDesired);

            if (Orientation == Orientation.Vertical)
            {
                desired.X = System.MathF.Max(desired.X, childDesired.X);
                desired.Y += childDesired.Y;
                Log.Debug("[StackPanel] MeasureOverride vertical accumulation desired={Desired}", desired);
                continue;
            }

            desired.X += childDesired.X;
            desired.Y = System.MathF.Max(desired.Y, childDesired.Y);
            Log.Debug("[StackPanel] MeasureOverride horizontal accumulation desired={Desired}", desired);
        }

        Log.Information("[StackPanel] MeasureOverride completed: desired={Desired}, children={ChildCount}, skipped={SkippedCount}", desired, childCount, skippedCount);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[StackPanel] ArrangeOverride entered with finalSize={FinalSize}", finalSize);

        var currentX = LayoutSlot.X;
        var currentY = LayoutSlot.Y;

        Log.Debug("[StackPanel] ArrangeOverride starting position: currentX={CurrentX}, currentY={CurrentY}", currentX, currentY);

        var childCount = 0;
        var skippedCount = 0;

        foreach (var child in Children)
        {
            childCount++;
            if (child is not FrameworkElement frameworkChild)
            {
                skippedCount++;
                Log.Debug("[StackPanel] ArrangeOverride skipping non-FrameworkElement child at index {Index}", childCount - 1);
                continue;
            }

            if (Orientation == Orientation.Vertical)
            {
                var height = frameworkChild.DesiredSize.Y;
                var arrangeRect = new LayoutRect(LayoutSlot.X, currentY, finalSize.X, height);
                frameworkChild.Arrange(arrangeRect);
                currentY += height;
                Log.Debug("[StackPanel] ArrangeOverride vertical child[{Index}] arranged at {Rect}, currentY now {CurrentY}", childCount - 1, arrangeRect, currentY);
                continue;
            }

            var width = frameworkChild.DesiredSize.X;
            var horizontalArrangeRect = new LayoutRect(currentX, LayoutSlot.Y, width, finalSize.Y);
            frameworkChild.Arrange(horizontalArrangeRect);
            currentX += width;
            Log.Debug("[StackPanel] ArrangeOverride horizontal child[{Index}] arranged at {Rect}, currentX now {CurrentX}", childCount - 1, horizontalArrangeRect, currentX);
        }

        Log.Information("[StackPanel] ArrangeOverride completed: finalSize={FinalSize}, children={ChildCount}, skipped={SkippedCount}", finalSize, childCount, skippedCount);
        return finalSize;
    }
}
