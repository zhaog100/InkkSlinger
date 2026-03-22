using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Canvas : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Canvas>();

    public static readonly DependencyProperty LeftProperty =
        DependencyProperty.RegisterAttached(
            "Left",
            typeof(float),
            typeof(Canvas),
            new FrameworkPropertyMetadata(float.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty TopProperty =
        DependencyProperty.RegisterAttached(
            "Top",
            typeof(float),
            typeof(Canvas),
            new FrameworkPropertyMetadata(float.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static float GetLeft(UIElement element)
    {
        Log.Debug("[Canvas] GetLeft called for element={Element}", element);
        var result = element.GetValue<float>(LeftProperty);
        Log.Debug("[Canvas] GetLeft returning value={Value}", result);
        return result;
    }

    public static void SetLeft(UIElement element, float value)
    {
        Log.Debug("[Canvas] SetLeft called for element={Element}, value={Value}", element, value);
        element.SetValue(LeftProperty, value);
        Log.Debug("[Canvas] SetLeft completed for element={Element}", element);
    }

    public static float GetTop(UIElement element)
    {
        Log.Debug("[Canvas] GetTop called for element={Element}", element);
        var result = element.GetValue<float>(TopProperty);
        Log.Debug("[Canvas] GetTop returning value={Value}", result);
        return result;
    }

    public static void SetTop(UIElement element, float value)
    {
        Log.Debug("[Canvas] SetTop called for element={Element}, value={Value}", element, value);
        element.SetValue(TopProperty, value);
        Log.Debug("[Canvas] SetTop completed for element={Element}", element);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Canvas] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var desired = Vector2.Zero;

        var childCount = Children.Count;
        Log.Debug("[Canvas] MeasureOverride processing {ChildCount} children", childCount);

        foreach (var child in Children)
        {
            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[Canvas] MeasureOverride skipping non-FrameworkElement child={Child}", child);
                continue;
            }

            Log.Debug("[Canvas] MeasureOverride measuring child={Child}", frameworkChild);
            frameworkChild.Measure(new Vector2(float.PositiveInfinity, float.PositiveInfinity));
            Log.Debug("[Canvas] MeasureOverride child={Child} desiredSize={DesiredSize}", frameworkChild, frameworkChild.DesiredSize);

            var left = GetLeft(frameworkChild);
            var top = GetTop(frameworkChild);
            Log.Debug("[Canvas] MeasureOverride child={Child} raw left={Left}, raw top={Top}", frameworkChild, left, top);

            if (float.IsNaN(left))
            {
                Log.Debug("[Canvas] MeasureOverride left is NaN, clamping to 0 for child={Child}", frameworkChild);
                left = 0f;
            }

            if (float.IsNaN(top))
            {
                Log.Debug("[Canvas] MeasureOverride top is NaN, clamping to 0 for child={Child}", frameworkChild);
                top = 0f;
            }

            var newDesiredX = left + frameworkChild.DesiredSize.X;
            var newDesiredY = top + frameworkChild.DesiredSize.Y;
            Log.Debug("[Canvas] MeasureOverride child={Child} computed desiredX={DesiredX}, desiredY={DesiredY}", frameworkChild, newDesiredX, newDesiredY);

            desired.X = MathF.Max(desired.X, newDesiredX);
            desired.Y = MathF.Max(desired.Y, newDesiredY);
            Log.Debug("[Canvas] MeasureOverride running desired={Desired}", desired);
        }

        Log.Debug("[Canvas] MeasureOverride exiting with desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[Canvas] ArrangeOverride entered with finalSize={FinalSize}", finalSize);

        var childCount = Children.Count;
        Log.Debug("[Canvas] ArrangeOverride processing {ChildCount} children", childCount);

        foreach (var child in Children)
        {
            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[Canvas] ArrangeOverride skipping non-FrameworkElement child={Child}", child);
                continue;
            }

            var left = GetLeft(frameworkChild);
            var top = GetTop(frameworkChild);
            Log.Debug("[Canvas] ArrangeOverride child={Child} raw left={Left}, raw top={Top}", frameworkChild, left, top);

            if (float.IsNaN(left))
            {
                Log.Debug("[Canvas] ArrangeOverride left is NaN, clamping to 0 for child={Child}", frameworkChild);
                left = 0f;
            }

            if (float.IsNaN(top))
            {
                Log.Debug("[Canvas] ArrangeOverride top is NaN, clamping to 0 for child={Child}", frameworkChild);
                top = 0f;
            }

            var arrangeRect = new LayoutRect(
                LayoutSlot.X + left,
                LayoutSlot.Y + top,
                frameworkChild.DesiredSize.X,
                frameworkChild.DesiredSize.Y);
            Log.Debug("[Canvas] ArrangeOverride arranging child={Child} at rect={Rect}", frameworkChild, arrangeRect);

            frameworkChild.Arrange(arrangeRect);
            Log.Debug("[Canvas] ArrangeOverride child={Child} arranged successfully", frameworkChild);
        }

        Log.Debug("[Canvas] ArrangeOverride exiting with finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[Canvas] TryGetClipRect entered");
        clipRect = LayoutSlot;
        Log.Debug("[Canvas] TryGetClipRect returning clipRect={ClipRect}, result=true", clipRect);
        return true;
    }
}
