using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class StatusBar : ItemsControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<StatusBar>();

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(StatusBar),
            new FrameworkPropertyMetadata(new Color(18, 27, 40), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(StatusBar),
            new FrameworkPropertyMetadata(new Color(61, 89, 121), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(StatusBar),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(StatusBar),
            new FrameworkPropertyMetadata(
                new Thickness(6f, 2f, 6f, 2f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty ItemSpacingProperty =
        DependencyProperty.Register(
            nameof(ItemSpacing),
            typeof(float),
            typeof(StatusBar),
            new FrameworkPropertyMetadata(
                6f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    protected override bool IsItemItsOwnContainerOverride(object item)
    {
        Log.Debug("[StatusBar] IsItemItsOwnContainerOverride called with item={ItemType}", item?.GetType().Name ?? "null");
        var result = item is StatusBarItem;
        Log.Debug("[StatusBar] IsItemItsOwnContainerOverride returning={Result}", result);
        return result;
    }

    protected override UIElement CreateContainerForItemOverride(object item)
    {
        Log.Debug("[StatusBar] CreateContainerForItemOverride called with item={ItemType}", item?.GetType().Name ?? "null");
        var container = new StatusBarItem
        {
            Content = item
        };
        Log.Debug("[StatusBar] CreateContainerForItemOverride returning StatusBarItem for item={ItemType}", item?.GetType().Name ?? "null");
        return container;
    }

    protected override void PrepareContainerForItemOverride(UIElement element, object item, int index)
    {
        Log.Debug("[StatusBar] PrepareContainerForItemOverride called with element={ElementType}, item={ItemType}, index={Index}", element?.GetType().Name ?? "null", item?.GetType().Name ?? "null", index);
        base.PrepareContainerForItemOverride(element, item, index);

        if (element is not StatusBarItem statusBarItem)
        {
            Log.Debug("[StatusBar] PrepareContainerForItemOverride early return: element is not StatusBarItem, element={ElementType}", element?.GetType().Name ?? "null");
            return;
        }

        var foregroundSource = statusBarItem.GetValueSource(StatusBarItem.ForegroundProperty);
        Log.Debug("[StatusBar] PrepareContainerForItemOverride ForegroundValueSource={ForegroundSource}", foregroundSource);

        if (foregroundSource == DependencyPropertyValueSource.Default)
        {
            statusBarItem.Foreground = Foreground;
            Log.Debug("[StatusBar] PrepareContainerForItemOverride applied Foreground from StatusBar to StatusBarItem");
        }

        Log.Debug("[StatusBar] PrepareContainerForItemOverride completed for index={Index}", index);
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[StatusBar] Background getter returning={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBar] Background setter called with value={Value}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[StatusBar] BorderBrush getter returning={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBar] BorderBrush setter called with value={Value}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get
        {
            var value = GetValue<float>(BorderThicknessProperty);
            Log.Debug("[StatusBar] BorderThickness getter returning={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBar] BorderThickness setter called with value={Value}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Thickness Padding
    {
        get
        {
            var value = GetValue<Thickness>(PaddingProperty);
            Log.Debug("[StatusBar] Padding getter returning={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBar] Padding setter called with value={Value}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public float ItemSpacing
    {
        get
        {
            var value = GetValue<float>(ItemSpacingProperty);
            Log.Debug("[StatusBar] ItemSpacing getter returning={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBar] ItemSpacing setter called with value={Value}", value);
            SetValue(ItemSpacingProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[StatusBar] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var padding = Padding;
        var border = BorderThickness;
        var innerWidth = MathF.Max(0f, availableSize.X - (border * 2f) - padding.Horizontal);
        var innerHeight = MathF.Max(0f, availableSize.Y - (border * 2f) - padding.Vertical);

        Log.Debug("[StatusBar] MeasureOverride innerDimensions innerWidth={InnerWidth}, innerHeight={InnerHeight}", innerWidth, innerHeight);

        var leftWidth = 0f;
        var rightWidth = 0f;
        var maxHeight = 0f;
        var leftCount = 0;
        var rightCount = 0;

        var items = GetStatusItems();
        Log.Debug("[StatusBar] MeasureOverride iterating {ItemCount} status items", items.Count);

        foreach (var item in items)
        {
            item.Measure(new Vector2(innerWidth, innerHeight));
            maxHeight = MathF.Max(maxHeight, item.DesiredSize.Y);

            if (item.HorizontalContentAlignment == HorizontalAlignment.Right)
            {
                if (rightCount > 0)
                {
                    rightWidth += ItemSpacing;
                    Log.Debug("[StatusBar] MeasureOverride added right ItemSpacing, running rightWidth={RightWidth}", rightWidth);
                }

                rightWidth += item.DesiredSize.X;
                rightCount++;
                Log.Debug("[StatusBar] MeasureOverride right item desiredSize={DesiredSize}, rightCount={RightCount}", item.DesiredSize.X, rightCount);
            }
            else
            {
                if (leftCount > 0)
                {
                    leftWidth += ItemSpacing;
                    Log.Debug("[StatusBar] MeasureOverride added left ItemSpacing, running leftWidth={LeftWidth}", leftWidth);
                }

                leftWidth += item.DesiredSize.X;
                leftCount++;
                Log.Debug("[StatusBar] MeasureOverride left item desiredSize={DesiredSize}, leftCount={LeftCount}", item.DesiredSize.X, leftCount);
            }
        }

        var totalWidth = leftWidth + rightWidth;
        if (leftCount > 0 && rightCount > 0)
        {
            totalWidth += ItemSpacing;
            Log.Debug("[StatusBar] MeasureOverride added separator ItemSpacing between left/right, totalWidth={TotalWidth}", totalWidth);
        }

        var result = new Vector2(
            totalWidth + (border * 2f) + padding.Horizontal,
            maxHeight + (border * 2f) + padding.Vertical);

        Log.Information("[StatusBar] MeasureOverride completed with measureSize={MeasureSize}, leftCount={LeftCount}, rightCount={RightCount}", result, leftCount, rightCount);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[StatusBar] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        var items = GetStatusItems();
        var padding = Padding;
        var border = BorderThickness;
        var contentX = LayoutSlot.X + border + padding.Left;
        var contentY = LayoutSlot.Y + border + padding.Top;
        var contentWidth = MathF.Max(0f, finalSize.X - (border * 2f) - padding.Horizontal);
        var contentHeight = MathF.Max(0f, finalSize.Y - (border * 2f) - padding.Vertical);

        Log.Debug("[StatusBar] ArrangeOverride contentRect contentX={ContentX}, contentY={ContentY}, contentWidth={ContentWidth}, contentHeight={ContentHeight}", contentX, contentY, contentWidth, contentHeight);

        var rightStart = contentX + contentWidth;
        for (var i = items.Count - 1; i >= 0; i--)
        {
            var item = items[i];
            if (item.HorizontalContentAlignment != HorizontalAlignment.Right)
            {
                Log.Debug("[StatusBar] ArrangeOverride skipping non-right item at index={Index}", i);
                continue;
            }

            rightStart -= item.DesiredSize.X;
            item.Arrange(new LayoutRect(rightStart, contentY, item.DesiredSize.X, contentHeight));
            rightStart -= ItemSpacing;
            Log.Debug("[StatusBar] ArrangeOverride arranged right item at index={Index}, rightStart={RightStart}", i, rightStart);
        }

        var leftX = contentX;
        var leftArrangedCount = 0;
        for (var leftIndex = 0; leftIndex < items.Count; leftIndex++)
        {
            var item = items[leftIndex];
            if (item.HorizontalContentAlignment == HorizontalAlignment.Right)
            {
                Log.Debug("[StatusBar] ArrangeOverride skipping right item during left pass at index={Index}", leftIndex);
                continue;
            }

            var width = item.DesiredSize.X;
            item.Arrange(new LayoutRect(leftX, contentY, width, contentHeight));
            leftX += width + ItemSpacing;
            leftArrangedCount++;
            Log.Debug("[StatusBar] ArrangeOverride arranged left item at index={Index}, leftX={LeftX}, leftArrangedCount={LeftArrangedCount}", leftIndex, leftX, leftArrangedCount);
        }

        Log.Information("[StatusBar] ArrangeOverride completed with finalSize={FinalSize}, leftArrangedCount={LeftArrangedCount}, rightArrangedCount={RightArrangedCount}", finalSize, leftArrangedCount, items.Count - leftArrangedCount);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[StatusBar] OnRender called with LayoutSlot={LayoutSlot}, Background={Background}, Opacity={Opacity}", LayoutSlot, Background, Opacity);
        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);

        if (BorderThickness > 0f)
        {
            Log.Debug("[StatusBar] OnRender drawing border with thickness={BorderThickness}, BorderBrush={BorderBrush}", BorderThickness, BorderBrush);
            UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, BorderThickness, BorderBrush, Opacity);
        }
        else
        {
            Log.Debug("[StatusBar] OnRender skipping border draw, BorderThickness={BorderThickness}", BorderThickness);
        }

        Log.Information("[StatusBar] OnRender completed");
    }

    private IReadOnlyList<StatusBarItem> GetStatusItems()
    {
        Log.Debug("[StatusBar] GetStatusItems called");
        var result = new List<StatusBarItem>();
        var childCount = ItemContainers.Count;
        Log.Debug("[StatusBar] GetStatusItems iterating {ChildCount} ItemContainers", childCount);

        foreach (var child in ItemContainers)
        {
            if (child is StatusBarItem item)
            {
                result.Add(item);
                Log.Debug("[StatusBar] GetStatusItems added StatusBarItem, running count={Count}", result.Count);
            }
        }

        Log.Information("[StatusBar] GetStatusItems returning {ItemCount} StatusBarItems from {ChildCount} children", result.Count, childCount);
        return result;
    }
}
