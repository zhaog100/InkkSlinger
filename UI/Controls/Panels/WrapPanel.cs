using System;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class WrapPanel : Panel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<WrapPanel>();

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(WrapPanel),
            new FrameworkPropertyMetadata(Orientation.Horizontal, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemWidthProperty =
        DependencyProperty.Register(
            nameof(ItemWidth),
            typeof(float),
            typeof(WrapPanel),
            new FrameworkPropertyMetadata(float.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemHeightProperty =
        DependencyProperty.Register(
            nameof(ItemHeight),
            typeof(float),
            typeof(WrapPanel),
            new FrameworkPropertyMetadata(float.NaN, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public Orientation Orientation
    {
        get
        {
            var value = GetValue<Orientation>(OrientationProperty);
            Log.Debug("[WrapPanel] Orientation getter returning {Orientation}", value);
            return value;
        }
        set
        {
            Log.Debug("[WrapPanel] Orientation setter called with {Orientation}", value);
            SetValue(OrientationProperty, value);
        }
    }

    public float ItemWidth
    {
        get
        {
            var value = GetValue<float>(ItemWidthProperty);
            Log.Debug("[WrapPanel] ItemWidth getter returning {ItemWidth}", value);
            return value;
        }
        set
        {
            Log.Debug("[WrapPanel] ItemWidth setter called with {ItemWidth}", value);
            SetValue(ItemWidthProperty, value);
        }
    }

    public float ItemHeight
    {
        get
        {
            var value = GetValue<float>(ItemHeightProperty);
            Log.Debug("[WrapPanel] ItemHeight getter returning {ItemHeight}", value);
            return value;
        }
        set
        {
            Log.Debug("[WrapPanel] ItemHeight setter called with {ItemHeight}", value);
            SetValue(ItemHeightProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[WrapPanel] MeasureOverride entered with availableSize={AvailableSize}", availableSize);

        var horizontal = Orientation == Orientation.Horizontal;
        Log.Debug("[WrapPanel] MeasureOverride orientation={Orientation}, horizontal={IsHorizontal}", Orientation, horizontal);

        var lineLimit = horizontal ? availableSize.X : availableSize.Y;
        if (float.IsInfinity(lineLimit) || float.IsNaN(lineLimit) || lineLimit <= 0f)
        {
            Log.Debug("[WrapPanel] MeasureOverride lineLimit={LineLimit} was invalid (infinite/NaN/negative), setting to infinity", lineLimit);
            lineLimit = float.PositiveInfinity;
        }
        Log.Debug("[WrapPanel] MeasureOverride final lineLimit={LineLimit}", lineLimit);

        var lineMain = 0f;
        var lineCross = 0f;
        var desiredMain = 0f;
        var desiredCross = 0f;

        var childIndex = 0;
        foreach (var child in Children)
        {
            Log.Debug("[WrapPanel] MeasureOverride processing child index={ChildIndex}", childIndex);

            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[WrapPanel] MeasureOverride child index={ChildIndex} is not a FrameworkElement, skipping", childIndex);
                childIndex++;
                continue;
            }

            var itemAvailable = new Vector2(
                float.IsNaN(ItemWidth) ? availableSize.X : ItemWidth,
                float.IsNaN(ItemHeight) ? availableSize.Y : ItemHeight);
            Log.Debug("[WrapPanel] MeasureOverride child index={ChildIndex} itemAvailable={ItemAvailable}, ItemWidth={ItemWidth}, ItemHeight={ItemHeight}",
                childIndex, itemAvailable, ItemWidth, ItemHeight);

            frameworkChild.Measure(itemAvailable);

            var childSize = GetChildSize(frameworkChild);
            var childMain = horizontal ? childSize.X : childSize.Y;
            var childCross = horizontal ? childSize.Y : childSize.X;
            Log.Debug("[WrapPanel] MeasureOverride child index={ChildIndex} childSize={ChildSize}, childMain={ChildMain}, childCross={ChildCross}",
                childIndex, childSize, childMain, childCross);

            if (lineMain > 0f && lineMain + childMain > lineLimit)
            {
                Log.Debug("[WrapPanel] MeasureOverride line overflow at child index={ChildIndex}, lineMain={LineMain}, childMain={ChildMain}, lineLimit={LineLimit}",
                    childIndex, lineMain, childMain, lineLimit);
                desiredMain = MathF.Max(desiredMain, lineMain);
                desiredCross += lineCross;
                Log.Debug("[WrapPanel] MeasureOverride updated desiredMain={DesiredMain}, desiredCross={DesiredCross}", desiredMain, desiredCross);
                lineMain = 0f;
                lineCross = 0f;
            }

            lineMain += childMain;
            lineCross = MathF.Max(lineCross, childCross);
            Log.Debug("[WrapPanel] MeasureOverride updated lineMain={LineMain}, lineCross={LineCross}", lineMain, lineCross);
            childIndex++;
        }

        desiredMain = MathF.Max(desiredMain, lineMain);
        desiredCross += lineCross;
        Log.Debug("[WrapPanel] MeasureOverride final desiredMain={DesiredMain}, desiredCross={DesiredCross}", desiredMain, desiredCross);

        var result = horizontal
            ? new Vector2(desiredMain, desiredCross)
            : new Vector2(desiredCross, desiredMain);
        Log.Information("[WrapPanel] MeasureOverride exiting with result={Result}", result);

        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[WrapPanel] ArrangeOverride entered with finalSize={FinalSize}", finalSize);

        var horizontal = Orientation == Orientation.Horizontal;
        Log.Debug("[WrapPanel] ArrangeOverride orientation={Orientation}, horizontal={IsHorizontal}", Orientation, horizontal);

        var lineLimit = horizontal ? finalSize.X : finalSize.Y;
        Log.Debug("[WrapPanel] ArrangeOverride lineLimit={LineLimit}", lineLimit);

        var lineMain = 0f;
        var lineCross = 0f;
        var crossOffset = 0f;

        var childIndex = 0;
        foreach (var child in Children)
        {
            Log.Debug("[WrapPanel] ArrangeOverride processing child index={ChildIndex}", childIndex);

            if (child is not FrameworkElement frameworkChild)
            {
                Log.Debug("[WrapPanel] ArrangeOverride child index={ChildIndex} is not a FrameworkElement, skipping", childIndex);
                childIndex++;
                continue;
            }

            var childSize = GetChildSize(frameworkChild);
            var childMain = horizontal ? childSize.X : childSize.Y;
            var childCross = horizontal ? childSize.Y : childSize.X;
            Log.Debug("[WrapPanel] ArrangeOverride child index={ChildIndex} childSize={ChildSize}, childMain={ChildMain}, childCross={ChildCross}",
                childIndex, childSize, childMain, childCross);

            if (lineMain > 0f && lineMain + childMain > lineLimit)
            {
                Log.Debug("[WrapPanel] ArrangeOverride line overflow at child index={ChildIndex}, lineMain={LineMain}, childMain={ChildMain}, lineLimit={LineLimit}",
                    childIndex, lineMain, childMain, lineLimit);
                lineMain = 0f;
                crossOffset += lineCross;
                lineCross = 0f;
                Log.Debug("[WrapPanel] ArrangeOverride after overflow: lineMain={LineMain}, crossOffset={CrossOffset}, lineCross={LineCross}",
                    lineMain, crossOffset, lineCross);
            }

            var x = LayoutSlot.X + (horizontal ? lineMain : crossOffset);
            var y = LayoutSlot.Y + (horizontal ? crossOffset : lineMain);
            var width = horizontal ? childMain : childCross;
            var height = horizontal ? childCross : childMain;

            Log.Debug("[WrapPanel] ArrangeOverride child index={ChildIndex} arranging at x={X}, y={Y}, width={Width}, height={Height}",
                childIndex, x, y, width, height);

            frameworkChild.Arrange(new LayoutRect(x, y, width, height));
            lineMain += childMain;
            lineCross = MathF.Max(lineCross, childCross);
            Log.Debug("[WrapPanel] ArrangeOverride updated lineMain={LineMain}, lineCross={LineCross}", lineMain, lineCross);
            childIndex++;
        }

        Log.Information("[WrapPanel] ArrangeOverride exiting with finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    private Vector2 GetChildSize(FrameworkElement element)
    {
        Log.Debug("[WrapPanel] GetChildSize entered with element={Element}", element);

        var width = float.IsNaN(ItemWidth) ? element.DesiredSize.X : ItemWidth;
        var height = float.IsNaN(ItemHeight) ? element.DesiredSize.Y : ItemHeight;

        if (float.IsNaN(ItemWidth))
        {
            Log.Debug("[WrapPanel] GetChildSize ItemWidth is NaN, using element.DesiredSize.X={DesiredWidth}", element.DesiredSize.X);
        }
        if (float.IsNaN(ItemHeight))
        {
            Log.Debug("[WrapPanel] GetChildSize ItemHeight is NaN, using element.DesiredSize.Y={DesiredHeight}", element.DesiredSize.Y);
        }

        var result = new Vector2(width, height);
        Log.Debug("[WrapPanel] GetChildSize exiting with result={Result}", result);
        return result;
    }
}
