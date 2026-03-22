using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class DockPanel : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DockPanel>();

    public static readonly DependencyProperty DockProperty =
        DependencyProperty.RegisterAttached(
            "Dock",
            typeof(Dock),
            typeof(DockPanel),
            new FrameworkPropertyMetadata(
                Dock.Left,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                static (dependencyObject, _) =>
                {
                    Log.Debug("[DockPanel] DockProperty changed on element={ElementType}", dependencyObject?.GetType().Name ?? "null");
                    if (dependencyObject is UIElement element && element.VisualParent is DockPanel panel)
                    {
                        Log.Debug("[DockPanel] DockProperty change triggering InvalidateMeasure on parent DockPanel");
                        panel.InvalidateMeasure();
                    }
                }));

    public static readonly DependencyProperty LastChildFillProperty =
        DependencyProperty.Register(
            nameof(LastChildFill),
            typeof(bool),
            typeof(DockPanel),
            new FrameworkPropertyMetadata(true, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static Dock GetDock(UIElement element)
    {
        Log.Debug("[DockPanel] GetDock called for element={ElementType}", element?.GetType().Name ?? "null");
        var dock = element.GetValue<Dock>(DockProperty);
        Log.Debug("[DockPanel] GetDock returning dock={Dock}", dock);
        return dock;
    }

    public static void SetDock(UIElement element, Dock value)
    {
        Log.Debug("[DockPanel] SetDock called for element={ElementType} value={Dock}", element?.GetType().Name ?? "null", value);
        element.SetValue(DockProperty, value);
        Log.Debug("[DockPanel] SetDock completed for element={ElementType} value={Dock}", element?.GetType().Name ?? "null", value);
    }

    public bool LastChildFill
    {
        get
        {
            Log.Debug("[DockPanel] LastChildFill getter called");
            var value = GetValue<bool>(LastChildFillProperty);
            Log.Debug("[DockPanel] LastChildFill getter returning={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DockPanel] LastChildFill setter called with value={Value}", value);
            SetValue(LastChildFillProperty, value);
            Log.Debug("[DockPanel] LastChildFill setter completed with value={Value}", value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[DockPanel] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var usedLeft = 0f;
        var usedTop = 0f;
        var usedRight = 0f;
        var usedBottom = 0f;
        var desired = Vector2.Zero;

        Log.Debug("[DockPanel] MeasureOverride iterating over {ChildCount} children", Children.Count);
        for (var i = 0; i < Children.Count; i++)
        {
            Log.Debug("[DockPanel] MeasureOverride child index={Index}", i);
            if (Children[i] is not FrameworkElement child)
            {
                Log.Debug("[DockPanel] MeasureOverride skipping non-FrameworkElement child at index={Index}", i);
                continue;
            }

            var isFillChild = LastChildFill && i == Children.Count - 1;
            Log.Debug("[DockPanel] MeasureOverride child index={Index} isFillChild={IsFillChild}", i, isFillChild);

            var remainingWidth = MathF.Max(0f, availableSize.X - usedLeft - usedRight);
            var remainingHeight = MathF.Max(0f, availableSize.Y - usedTop - usedBottom);
            Log.Debug("[DockPanel] MeasureOverride child index={Index} remainingWidth={RemainingWidth} remainingHeight={RemainingHeight}", i, remainingWidth, remainingHeight);

            child.Measure(new Vector2(remainingWidth, remainingHeight));
            var childDesired = child.DesiredSize;
            Log.Debug("[DockPanel] MeasureOverride child index={Index} childDesired={ChildDesired}", i, childDesired);

            if (isFillChild)
            {
                Log.Debug("[DockPanel] MeasureOverride isFillChild=true, accumulating fill child desired size");
                desired.X = MathF.Max(desired.X, usedLeft + usedRight + childDesired.X);
                desired.Y = MathF.Max(desired.Y, usedTop + usedBottom + childDesired.Y);
                Log.Debug("[DockPanel] MeasureOverride fill child accumulated desired={Desired}", desired);
                continue;
            }

            var dock = GetDock(child);
            Log.Debug("[DockPanel] MeasureOverride child index={Index} dock={Dock}", i, dock);
            switch (dock)
            {
                case Dock.Left:
                case Dock.Right:
                    usedLeft += GetDock(child) == Dock.Left ? childDesired.X : 0f;
                    usedRight += GetDock(child) == Dock.Right ? childDesired.X : 0f;
                    desired.X = MathF.Max(desired.X, usedLeft + usedRight);
                    desired.Y = MathF.Max(desired.Y, usedTop + usedBottom + childDesired.Y);
                    Log.Debug("[DockPanel] MeasureOverride Dock.Left/Right case: usedLeft={UsedLeft} usedRight={UsedRight} desired={Desired}", usedLeft, usedRight, desired);
                    break;
                case Dock.Top:
                case Dock.Bottom:
                    usedTop += GetDock(child) == Dock.Top ? childDesired.Y : 0f;
                    usedBottom += GetDock(child) == Dock.Bottom ? childDesired.Y : 0f;
                    desired.X = MathF.Max(desired.X, usedLeft + usedRight + childDesired.X);
                    desired.Y = MathF.Max(desired.Y, usedTop + usedBottom);
                    Log.Debug("[DockPanel] MeasureOverride Dock.Top/Bottom case: usedTop={UsedTop} usedBottom={UsedBottom} desired={Desired}", usedTop, usedBottom, desired);
                    break;
            }
        }

        Log.Debug("[DockPanel] MeasureOverride exiting with desired={Desired}", desired);
        return desired;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[DockPanel] ArrangeOverride entered with finalSize={FinalSize}", finalSize);
        var left = LayoutSlot.X;
        var top = LayoutSlot.Y;
        var right = LayoutSlot.X + finalSize.X;
        var bottom = LayoutSlot.Y + finalSize.Y;
        Log.Debug("[DockPanel] ArrangeOverride layout slot: left={Left} top={Top} right={Right} bottom={Bottom}", left, top, right, bottom);

        Log.Debug("[DockPanel] ArrangeOverride iterating over {ChildCount} children", Children.Count);
        for (var i = 0; i < Children.Count; i++)
        {
            Log.Debug("[DockPanel] ArrangeOverride child index={Index}", i);
            if (Children[i] is not FrameworkElement child)
            {
                Log.Debug("[DockPanel] ArrangeOverride skipping non-FrameworkElement child at index={Index}", i);
                continue;
            }

            var isFillChild = LastChildFill && i == Children.Count - 1;
            Log.Debug("[DockPanel] ArrangeOverride child index={Index} isFillChild={IsFillChild}", i, isFillChild);

            if (isFillChild)
            {
                var fillRect = new LayoutRect(left, top, MathF.Max(0f, right - left), MathF.Max(0f, bottom - top));
                Log.Debug("[DockPanel] ArrangeOverride isFillChild=true, arranging fill child at {FillRect}", fillRect);
                child.Arrange(fillRect);
                Log.Debug("[DockPanel] ArrangeOverride fill child arranged at index={Index}", i);
                continue;
            }

            var dock = GetDock(child);
            Log.Debug("[DockPanel] ArrangeOverride child index={Index} dock={Dock}", i, dock);
            switch (dock)
            {
                case Dock.Left:
                {
                    var width = MathF.Min(child.DesiredSize.X, MathF.Max(0f, right - left));
                    var arrRect = new LayoutRect(left, top, width, MathF.Max(0f, bottom - top));
                    Log.Debug("[DockPanel] ArrangeOverride Dock.Left: width={Width} arrRect={ArrRect}", width, arrRect);
                    child.Arrange(arrRect);
                    left += width;
                    Log.Debug("[DockPanel] ArrangeOverride Dock.Left arranged, new left={Left}", left);
                    break;
                }
                case Dock.Right:
                {
                    var width = MathF.Min(child.DesiredSize.X, MathF.Max(0f, right - left));
                    var arrRect = new LayoutRect(right - width, top, width, MathF.Max(0f, bottom - top));
                    Log.Debug("[DockPanel] ArrangeOverride Dock.Right: width={Width} arrRect={ArrRect}", width, arrRect);
                    child.Arrange(arrRect);
                    right -= width;
                    Log.Debug("[DockPanel] ArrangeOverride Dock.Right arranged, new right={Right}", right);
                    break;
                }
                case Dock.Top:
                {
                    var height = MathF.Min(child.DesiredSize.Y, MathF.Max(0f, bottom - top));
                    var arrRect = new LayoutRect(left, top, MathF.Max(0f, right - left), height);
                    Log.Debug("[DockPanel] ArrangeOverride Dock.Top: height={Height} arrRect={ArrRect}", height, arrRect);
                    child.Arrange(arrRect);
                    top += height;
                    Log.Debug("[DockPanel] ArrangeOverride Dock.Top arranged, new top={Top}", top);
                    break;
                }
                case Dock.Bottom:
                {
                    var height = MathF.Min(child.DesiredSize.Y, MathF.Max(0f, bottom - top));
                    var arrRect = new LayoutRect(left, bottom - height, MathF.Max(0f, right - left), height);
                    Log.Debug("[DockPanel] ArrangeOverride Dock.Bottom: height={Height} arrRect={ArrRect}", height, arrRect);
                    child.Arrange(arrRect);
                    bottom -= height;
                    Log.Debug("[DockPanel] ArrangeOverride Dock.Bottom arranged, new bottom={Bottom}", bottom);
                    break;
                }
            }
        }

        Log.Debug("[DockPanel] ArrangeOverride exiting with finalSize={FinalSize}", finalSize);
        return finalSize;
    }
}
