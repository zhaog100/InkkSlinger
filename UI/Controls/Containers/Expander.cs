using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Expander : ContentControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Expander>();

    public static readonly RoutedEvent ExpandedEvent =
        new(nameof(Expanded), RoutingStrategy.Bubble);

    public static readonly RoutedEvent CollapsedEvent =
        new(nameof(Collapsed), RoutingStrategy.Bubble);

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(object),
            typeof(Expander),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (d, args) =>
                {
                    if (d is Expander expander)
                    {
                        Log.Debug("[Expander] HeaderProperty changed: oldValue={OldValue}, newValue={NewValue}", args.OldValue, args.NewValue);
                        expander.UpdateHeaderElement(args.OldValue, args.NewValue);
                    }
                }));

    public static readonly DependencyProperty IsExpandedProperty =
        DependencyProperty.Register(
            nameof(IsExpanded),
            typeof(bool),
            typeof(Expander),
            new FrameworkPropertyMetadata(
                true,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (d, args) =>
                {
                    if (d is Expander expander && args.NewValue is bool expanded)
                    {
                        Log.Information("[Expander] IsExpanded changed to {IsExpanded}", expanded);
                        expander.RaiseRoutedEvent(
                            expanded ? ExpandedEvent : CollapsedEvent,
                            new RoutedSimpleEventArgs(expanded ? ExpandedEvent : CollapsedEvent));
                        UiRoot.Current?.NotifyVisualStructureChanged(expander, expander.VisualParent, expander.VisualParent);
                    }
                }));

    public static readonly DependencyProperty ExpandDirectionProperty =
        DependencyProperty.Register(
            nameof(ExpandDirection),
            typeof(ExpandDirection),
            typeof(Expander),
            new FrameworkPropertyMetadata(
                ExpandDirection.Down,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(Expander),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(Expander),
            new FrameworkPropertyMetadata(new Color(20, 20, 20), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HeaderBackgroundProperty =
        DependencyProperty.Register(
            nameof(HeaderBackground),
            typeof(Color),
            typeof(Expander),
            new FrameworkPropertyMetadata(new Color(38, 38, 38), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(Expander),
            new FrameworkPropertyMetadata(new Color(94, 94, 94), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(Expander),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float thickness && thickness >= 0f ? thickness : 0f));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(Expander),
            new FrameworkPropertyMetadata(
                new Thickness(8f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty HeaderPaddingProperty =
        DependencyProperty.Register(
            nameof(HeaderPadding),
            typeof(Thickness),
            typeof(Expander),
            new FrameworkPropertyMetadata(
                new Thickness(10f, 6f, 10f, 6f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    private UIElement? _headerElement;
    private LayoutRect _headerRect;
    private LayoutRect _contentRect;
    private bool _isHeaderPressed;

    public Expander()
    {
        Log.Debug("[Expander] Expander constructed");
    }

    public event EventHandler<RoutedSimpleEventArgs> Expanded
    {
        add
        {
            Log.Debug("[Expander] Expanded event handler added");
            AddHandler(ExpandedEvent, value);
        }
        remove
        {
            Log.Debug("[Expander] Expanded event handler removed");
            RemoveHandler(ExpandedEvent, value);
        }
    }

    public event EventHandler<RoutedSimpleEventArgs> Collapsed
    {
        add
        {
            Log.Debug("[Expander] Collapsed event handler added");
            AddHandler(CollapsedEvent, value);
        }
        remove
        {
            Log.Debug("[Expander] Collapsed event handler removed");
            RemoveHandler(CollapsedEvent, value);
        }
    }

    public object? Header
    {
        get
        {
            var value = GetValue(HeaderProperty);
            Log.Debug("[Expander] Header get: value={Header}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] Header set: value={Header}", value);
            SetValue(HeaderProperty, value);
        }
    }

    public bool IsExpanded
    {
        get
        {
            var value = GetValue<bool>(IsExpandedProperty);
            Log.Debug("[Expander] IsExpanded get: value={IsExpanded}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] IsExpanded set: value={IsExpanded}", value);
            SetValue(IsExpandedProperty, value);
        }
    }

    public ExpandDirection ExpandDirection
    {
        get
        {
            var value = GetValue<ExpandDirection>(ExpandDirectionProperty);
            Log.Debug("[Expander] ExpandDirection get: value={ExpandDirection}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] ExpandDirection set: value={ExpandDirection}", value);
            SetValue(ExpandDirectionProperty, value);
        }
    }

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[Expander] Foreground get: value={Foreground}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] Foreground set: value={Foreground}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[Expander] Background get: value={Background}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] Background set: value={Background}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public Color HeaderBackground
    {
        get
        {
            var value = GetValue<Color>(HeaderBackgroundProperty);
            Log.Debug("[Expander] HeaderBackground get: value={HeaderBackground}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] HeaderBackground set: value={HeaderBackground}", value);
            SetValue(HeaderBackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[Expander] BorderBrush get: value={BorderBrush}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] BorderBrush set: value={BorderBrush}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get
        {
            var value = GetValue<float>(BorderThicknessProperty);
            Log.Debug("[Expander] BorderThickness get: value={BorderThickness}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] BorderThickness set: value={BorderThickness}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Thickness Padding
    {
        get
        {
            var value = GetValue<Thickness>(PaddingProperty);
            Log.Debug("[Expander] Padding get: value={Padding}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] Padding set: value={Padding}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public Thickness HeaderPadding
    {
        get
        {
            var value = GetValue<Thickness>(HeaderPaddingProperty);
            Log.Debug("[Expander] HeaderPadding get: value={HeaderPadding}", value);
            return value;
        }
        set
        {
            Log.Debug("[Expander] HeaderPadding set: value={HeaderPadding}", value);
            SetValue(HeaderPaddingProperty, value);
        }
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[Expander] GetVisualChildren entry");
        foreach (var element in base.GetVisualChildren())
        {
            if (!IsExpanded && ContentElement != null && ReferenceEquals(element, ContentElement))
            {
                Log.Debug("[Expander] GetVisualChildren skipping content element (collapsed): element={Element}", element);
                continue;
            }

            Log.Debug("[Expander] GetVisualChildren yielding element={Element}", element);
            yield return element;
        }

        if (_headerElement != null && !ReferenceEquals(_headerElement, ContentElement))
        {
            Log.Debug("[Expander] GetVisualChildren yielding header element={HeaderElement}", _headerElement);
            yield return _headerElement;
        }
        Log.Debug("[Expander] GetVisualChildren exit");
    }

    internal override int GetVisualChildCountForTraversal()
    {
        Log.Debug("[Expander] GetVisualChildCountForTraversal entry");
        var count = 0;
        var baseCount = base.GetVisualChildCountForTraversal();
        Log.Debug("[Expander] GetVisualChildCountForTraversal baseCount={BaseCount}, IsExpanded={IsExpanded}", baseCount, IsExpanded);
        for (var i = 0; i < baseCount; i++)
        {
            var child = base.GetVisualChildAtForTraversal(i);
            if (!IsExpanded && ContentElement != null && ReferenceEquals(child, ContentElement))
            {
                Log.Debug("[Expander] GetVisualChildCountForTraversal skipping content (collapsed): i={Index}", i);
                continue;
            }

            count++;
            Log.Debug("[Expander] GetVisualChildCountForTraversal count incremented: i={Index}, count={Count}", i, count);
        }

        if (_headerElement != null && !ReferenceEquals(_headerElement, ContentElement))
        {
            count++;
            Log.Debug("[Expander] GetVisualChildCountForTraversal header element included, count={Count}", count);
        }

        Log.Debug("[Expander] GetVisualChildCountForTraversal exit: returning {Count}", count);
        return count;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[Expander] GetVisualChildAtForTraversal entry: index={Index}", index);
        var traversalIndex = 0;
        var baseCount = base.GetVisualChildCountForTraversal();
        for (var i = 0; i < baseCount; i++)
        {
            var child = base.GetVisualChildAtForTraversal(i);
            if (!IsExpanded && ContentElement != null && ReferenceEquals(child, ContentElement))
            {
                Log.Debug("[Expander] GetVisualChildAtForTraversal skipping content (collapsed): i={Index}", i);
                continue;
            }

            if (traversalIndex == index)
            {
                Log.Debug("[Expander] GetVisualChildAtForTraversal returning base child: i={Index}, child={Child}", i, child);
                return child;
            }

            traversalIndex++;
            Log.Debug("[Expander] GetVisualChildAtForTraversal traversalIndex={TraversalIndex}", traversalIndex);
        }

        if (_headerElement != null && !ReferenceEquals(_headerElement, ContentElement) && traversalIndex == index)
        {
            Log.Debug("[Expander] GetVisualChildAtForTraversal returning header element: child={Child}", _headerElement);
            return _headerElement;
        }

        Log.Error("[Expander] GetVisualChildAtForTraversal index out of range: index={Index}", index);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[Expander] GetLogicalChildren entry");
        foreach (var element in base.GetLogicalChildren())
        {
            Log.Debug("[Expander] GetLogicalChildren yielding base element={Element}", element);
            yield return element;
        }

        if (_headerElement != null && !ReferenceEquals(_headerElement, ContentElement))
        {
            Log.Debug("[Expander] GetLogicalChildren yielding header element={HeaderElement}", _headerElement);
            yield return _headerElement;
        }
        Log.Debug("[Expander] GetLogicalChildren exit");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Expander] MeasureOverride entry: availableSize={AvailableSize}", availableSize);
        var headerSize = MeasureHeader(availableSize);
        Log.Debug("[Expander] MeasureOverride headerSize={HeaderSize}", headerSize);
        var contentSize = Vector2.Zero;

        if (IsExpanded && ContentElement is FrameworkElement content)
        {
            Log.Debug("[Expander] MeasureOverride measuring content, IsExpanded={IsExpanded}", IsExpanded);
            var contentAvailable = GetContentAvailableSize(availableSize, headerSize);
            Log.Debug("[Expander] MeasureOverride contentAvailable={ContentAvailable}", contentAvailable);
            content.Measure(contentAvailable);
            contentSize = content.DesiredSize;
            Log.Debug("[Expander] MeasureOverride contentSize={ContentSize}", contentSize);
        }
        else
        {
            Log.Debug("[Expander] MeasureOverride content not measured: IsExpanded={IsExpanded}, ContentElement={ContentElement}", IsExpanded, ContentElement);
        }

        var result = ComposeDesiredSize(headerSize, contentSize);
        Log.Debug("[Expander] MeasureOverride exit: returning {Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[Expander] ArrangeOverride entry: finalSize={FinalSize}", finalSize);
        var headerSize = MeasureHeader(finalSize);
        Log.Debug("[Expander] ArrangeOverride headerSize={HeaderSize}", headerSize);
        var arrangedSize = IsExpanded
            ? finalSize
            : ExpandDirection switch
            {
                ExpandDirection.Down or ExpandDirection.Up => new Vector2(finalSize.X, headerSize.Y),
                _ => new Vector2(headerSize.X, finalSize.Y)
            };
        Log.Debug("[Expander] ArrangeOverride arrangedSize={ArrangedSize}, IsExpanded={IsExpanded}, ExpandDirection={ExpandDirection}", arrangedSize, IsExpanded, ExpandDirection);
        var slots = ComputeSlots(arrangedSize, headerSize);
        _headerRect = slots.HeaderRect;
        _contentRect = slots.ContentRect;
        Log.Debug("[Expander] ArrangeOverride slots assigned: HeaderRect={HeaderRect}, ContentRect={ContentRect}", _headerRect, _contentRect);

        if (_headerElement is FrameworkElement header)
        {
            Log.Debug("[Expander] ArrangeOverride arranging header element");
            header.Arrange(_headerRect);
        }
        else
        {
            Log.Debug("[Expander] ArrangeOverride no header element to arrange");
        }

        if (ContentElement is FrameworkElement content)
        {
            if (IsExpanded)
            {
                Log.Debug("[Expander] ArrangeOverride arranging expanded content");
                content.Arrange(_contentRect);
            }
            else
            {
                Log.Debug("[Expander] ArrangeOverride arranging collapsed content (zero size)");
                content.Arrange(new LayoutRect(_contentRect.X, _contentRect.Y, 0f, 0f));
            }
        }
        else
        {
            Log.Debug("[Expander] ArrangeOverride no content element to arrange");
        }

        Log.Debug("[Expander] ArrangeOverride exit: returning {ArrangedSize}", arrangedSize);
        return arrangedSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Expander] OnRender entry");
        var slot = LayoutSlot;
        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);
        Log.Debug("[Expander] OnRender background drawn: slot={Slot}, Background={Background}, Opacity={Opacity}", slot, Background, Opacity);
        if (BorderThickness > 0f)
        {
            UiDrawing.DrawRectStroke(spriteBatch, slot, BorderThickness, BorderBrush, Opacity);
            Log.Debug("[Expander] OnRender border drawn: thickness={BorderThickness}, BorderBrush={BorderBrush}", BorderThickness, BorderBrush);
        }
        else
        {
            Log.Debug("[Expander] OnRender border skipped (BorderThickness <= 0)");
        }

        var hasStyleDrivenHeaderBackground = GetValueSource(HeaderBackgroundProperty) != DependencyPropertyValueSource.Default;
        var headerFill = hasStyleDrivenHeaderBackground ? HeaderBackground : Background;
        Log.Debug("[Expander] OnRender headerFill determined: hasStyleDrivenHeaderBackground={HasStyleDriven}, HeaderBackground={HeaderBackground}, Background={Background}", hasStyleDrivenHeaderBackground, HeaderBackground, Background);
        UiDrawing.DrawFilledRect(spriteBatch, _headerRect, headerFill, Opacity);

        DrawChevron(spriteBatch, _headerRect);
        if (_headerElement == null)
        {
            Log.Debug("[Expander] OnRender _headerElement is null, drawing header text");
            DrawHeaderText(spriteBatch, _headerRect);
        }
        else
        {
            Log.Debug("[Expander] OnRender _headerElement exists, skipping header text");
        }
        Log.Debug("[Expander] OnRender exit");
    }

    private Vector2 MeasureHeader(Vector2 availableSize)
    {
        Log.Debug("[Expander] MeasureHeader entry: availableSize={AvailableSize}", availableSize);
        var padding = HeaderPadding;
        Log.Debug("[Expander] MeasureHeader padding={Padding}", padding);
        if (_headerElement is FrameworkElement header)
        {
            Log.Debug("[Expander] MeasureHeader measuring framework element header");
            header.Measure(availableSize);
            var result = new Vector2(
                header.DesiredSize.X + padding.Horizontal + 16f,
                MathF.Max(16f, header.DesiredSize.Y) + padding.Vertical);
            Log.Debug("[Expander] MeasureHeader framework element result: desiredSize={DesiredSize}, result={Result}", header.DesiredSize, result);
            return result;
        }

        Log.Debug("[Expander] MeasureHeader using text header");
        var text = Header?.ToString() ?? string.Empty;
        Log.Debug("[Expander] MeasureHeader header text: {Text}", text);
        var textWidth = UiTextRenderer.MeasureWidth(this, text, FontSize);
        var textHeight = UiTextRenderer.GetLineHeight(this, FontSize);
        var result2 = new Vector2(
            textWidth + padding.Horizontal + 16f,
            MathF.Max(16f, textHeight) + padding.Vertical);
        Log.Debug("[Expander] MeasureHeader text result: textWidth={TextWidth}, textHeight={TextHeight}, result={Result}", textWidth, textHeight, result2);
        return result2;
    }

    private Vector2 GetContentAvailableSize(Vector2 availableSize, Vector2 headerSize)
    {
        Log.Debug("[Expander] GetContentAvailableSize entry: availableSize={AvailableSize}, headerSize={HeaderSize}", availableSize, headerSize);
        var padding = Padding;
        var available = availableSize;
        switch (ExpandDirection)
        {
            case ExpandDirection.Down:
            case ExpandDirection.Up:
                available.Y = MathF.Max(0f, available.Y - headerSize.Y);
                available.X = MathF.Max(0f, available.X - padding.Horizontal);
                available.Y = MathF.Max(0f, available.Y - padding.Vertical);
                Log.Debug("[Expander] GetContentAvailableSize vertical expand: available={Available}", available);
                break;
            case ExpandDirection.Left:
            case ExpandDirection.Right:
                available.X = MathF.Max(0f, available.X - headerSize.X);
                available.X = MathF.Max(0f, available.X - padding.Horizontal);
                available.Y = MathF.Max(0f, available.Y - padding.Vertical);
                Log.Debug("[Expander] GetContentAvailableSize horizontal expand: available={Available}", available);
                break;
            default:
                Log.Warning("[Expander] GetContentAvailableSize unknown ExpandDirection: {ExpandDirection}", ExpandDirection);
                break;
        }

        Log.Debug("[Expander] GetContentAvailableSize exit: returning {Available}", available);
        return available;
    }

    private Vector2 ComposeDesiredSize(Vector2 headerSize, Vector2 contentSize)
    {
        Log.Debug("[Expander] ComposeDesiredSize entry: headerSize={HeaderSize}, contentSize={ContentSize}", headerSize, contentSize);
        var padding = Padding;
        var paddedContent = IsExpanded
            ? new Vector2(contentSize.X + padding.Horizontal, contentSize.Y + padding.Vertical)
            : Vector2.Zero;
        Log.Debug("[Expander] ComposeDesiredSize paddedContent={PaddedContent}, IsExpanded={IsExpanded}", paddedContent, IsExpanded);

        var result = ExpandDirection switch
        {
            ExpandDirection.Down or ExpandDirection.Up => new Vector2(
                MathF.Max(headerSize.X, paddedContent.X),
                headerSize.Y + paddedContent.Y),
            _ => new Vector2(
                headerSize.X + paddedContent.X,
                MathF.Max(headerSize.Y, paddedContent.Y))
        };
        Log.Debug("[Expander] ComposeDesiredSize exit: returning {Result}", result);
        return result;
    }

    private (LayoutRect HeaderRect, LayoutRect ContentRect) ComputeSlots(Vector2 finalSize, Vector2 headerSize)
    {
        Log.Debug("[Expander] ComputeSlots entry: finalSize={FinalSize}, headerSize={HeaderSize}", finalSize, headerSize);
        var slot = LayoutSlot;
        var padding = Padding;
        Log.Debug("[Expander] ComputeSlots slot={Slot}, padding={Padding}", slot, padding);
        switch (ExpandDirection)
        {
            case ExpandDirection.Up:
            {
                var contentHeight = MathF.Max(0f, finalSize.Y - headerSize.Y);
                var contentRect = new LayoutRect(
                    slot.X + padding.Left,
                    slot.Y + padding.Top,
                    MathF.Max(0f, finalSize.X - padding.Horizontal),
                    MathF.Max(0f, contentHeight - padding.Vertical));
                var headerRect = new LayoutRect(slot.X, slot.Y + contentHeight, finalSize.X, headerSize.Y);
                Log.Debug("[Expander] ComputeSlots Up case: contentHeight={ContentHeight}, HeaderRect={HeaderRect}, ContentRect={ContentRect}", contentHeight, headerRect, contentRect);
                return (headerRect, contentRect);
            }
            case ExpandDirection.Left:
            {
                var contentWidth = MathF.Max(0f, finalSize.X - headerSize.X);
                var contentRect = new LayoutRect(
                    slot.X + padding.Left,
                    slot.Y + padding.Top,
                    MathF.Max(0f, contentWidth - padding.Horizontal),
                    MathF.Max(0f, finalSize.Y - padding.Vertical));
                var headerRect = new LayoutRect(slot.X + contentWidth, slot.Y, headerSize.X, finalSize.Y);
                Log.Debug("[Expander] ComputeSlots Left case: contentWidth={ContentWidth}, HeaderRect={HeaderRect}, ContentRect={ContentRect}", contentWidth, headerRect, contentRect);
                return (headerRect, contentRect);
            }
            case ExpandDirection.Right:
            {
                var headerRect = new LayoutRect(slot.X, slot.Y, headerSize.X, finalSize.Y);
                var contentRect = new LayoutRect(
                    slot.X + headerSize.X + padding.Left,
                    slot.Y + padding.Top,
                    MathF.Max(0f, finalSize.X - headerSize.X - padding.Horizontal),
                    MathF.Max(0f, finalSize.Y - padding.Vertical));
                Log.Debug("[Expander] ComputeSlots Right case: HeaderRect={HeaderRect}, ContentRect={ContentRect}", headerRect, contentRect);
                return (headerRect, contentRect);
            }
            default:
            {
                var headerRect = new LayoutRect(slot.X, slot.Y, finalSize.X, headerSize.Y);
                var contentRect = new LayoutRect(
                    slot.X + padding.Left,
                    slot.Y + headerSize.Y + padding.Top,
                    MathF.Max(0f, finalSize.X - padding.Horizontal),
                    MathF.Max(0f, finalSize.Y - headerSize.Y - padding.Vertical));
                Log.Debug("[Expander] ComputeSlots default (Down) case: HeaderRect={HeaderRect}, ContentRect={ContentRect}", headerRect, contentRect);
                return (headerRect, contentRect);
            }
        }
    }

    private void DrawHeaderText(SpriteBatch spriteBatch, LayoutRect headerRect)
    {
        Log.Debug("[Expander] DrawHeaderText entry: headerRect={HeaderRect}", headerRect);
        var text = Header?.ToString() ?? string.Empty;
        Log.Debug("[Expander] DrawHeaderText text: {Text}", text);
        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[Expander] DrawHeaderText early exit - text is null or empty");
            return;
        }

        var padding = HeaderPadding;
        var textX = headerRect.X + padding.Left + 14f;
        var textY = headerRect.Y + padding.Top;
        Log.Debug("[Expander] DrawHeaderText drawing at: textX={TextX}, textY={TextY}", textX, textY);
        UiTextRenderer.DrawString(
            spriteBatch,
            this,
            text,
            new Vector2(textX, textY),
            Foreground * Opacity,
            FontSize);
        Log.Debug("[Expander] DrawHeaderText exit");
    }

    private void DrawChevron(SpriteBatch spriteBatch, LayoutRect headerRect)
    {
        Log.Debug("[Expander] DrawChevron entry: headerRect={HeaderRect}, ExpandDirection={ExpandDirection}, IsExpanded={IsExpanded}", headerRect, ExpandDirection, IsExpanded);
        var center = new Vector2(headerRect.X + 8f, headerRect.Y + (headerRect.Height / 2f));
        var color = Foreground;
        var arm = 3f;
        Log.Debug("[Expander] DrawChevron center={Center}, color={Color}, arm={Arm}", center, color, arm);
        switch (ExpandDirection)
        {
            case ExpandDirection.Down:
                if (IsExpanded)
                {
                    UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - arm, center.Y - 1f, arm * 2f, 2f), color, Opacity);
                    UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - 1f, center.Y - arm, 2f, arm), color, Opacity);
                    Log.Debug("[Expander] DrawChevron Down expanded - plus shape drawn");
                }
                else
                {
                    UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - arm, center.Y - 1f, arm * 2f, 2f), color, Opacity);
                    Log.Debug("[Expander] DrawChevron Down collapsed - horizontal line drawn");
                }

                break;
            case ExpandDirection.Up:
                if (IsExpanded)
                {
                    UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - arm, center.Y - 1f, arm * 2f, 2f), color, Opacity);
                    UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - 1f, center.Y, 2f, arm), color, Opacity);
                    Log.Debug("[Expander] DrawChevron Up expanded - minus shape drawn");
                }
                else
                {
                    UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - arm, center.Y - 1f, arm * 2f, 2f), color, Opacity);
                    Log.Debug("[Expander] DrawChevron Up collapsed - horizontal line drawn");
                }

                break;
            case ExpandDirection.Left:
            case ExpandDirection.Right:
                UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - 1f, center.Y - arm, 2f, arm * 2f), color, Opacity);
                UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(center.X - arm, center.Y - 1f, arm * 2f, 2f), color, Opacity);
                Log.Debug("[Expander] DrawChevron Left/Right - plus shape drawn");
                break;
            default:
                Log.Warning("[Expander] DrawChevron unknown ExpandDirection: {ExpandDirection}", ExpandDirection);
                break;
        }
        Log.Debug("[Expander] DrawChevron exit");
    }

    private void UpdateHeaderElement(object? oldHeader, object? newHeader)
    {
        Log.Debug("[Expander] UpdateHeaderElement entry: oldHeader={OldHeader}, newHeader={NewHeader}", oldHeader, newHeader);
        if (oldHeader is UIElement oldElement && ReferenceEquals(_headerElement, oldElement))
        {
            Log.Debug("[Expander] UpdateHeaderElement clearing old header element: oldElement={OldElement}", oldElement);
            oldElement.SetVisualParent(null);
            oldElement.SetLogicalParent(null);
            _headerElement = null;
            Log.Debug("[Expander] UpdateHeaderElement old header element cleared");
        }
        else
        {
            Log.Debug("[Expander] UpdateHeaderElement old header not an element or not matching: oldHeader={OldHeader}, _headerElement={HeaderElement}", oldHeader, _headerElement);
        }

        if (newHeader is UIElement newElement)
        {
            Log.Debug("[Expander] UpdateHeaderElement setting new header element: newElement={NewElement}", newElement);
            _headerElement = newElement;
            _headerElement.SetVisualParent(this);
            _headerElement.SetLogicalParent(this);
            Log.Debug("[Expander] UpdateHeaderElement new header element set");
        }
        else
        {
            Log.Debug("[Expander] UpdateHeaderElement new header is not a UIElement, clearing _headerElement");
            _headerElement = null;
        }
        Log.Debug("[Expander] UpdateHeaderElement exit");
    }

    private static bool Contains(LayoutRect rect, Vector2 point)
    {
        var result = point.X >= rect.X &&
               point.X <= rect.X + rect.Width &&
               point.Y >= rect.Y &&
               point.Y <= rect.Y + rect.Height;
        Log.Debug("[Expander] Contains: rect={Rect}, point={Point}, result={Result}", rect, point, result);
        return result;
    }

    internal bool HandlePointerDownFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[Expander] HandlePointerDownFromInput entry: pointerPosition={PointerPosition}", pointerPosition);
        _isHeaderPressed = Contains(_headerRect, pointerPosition);
        Log.Debug("[Expander] HandlePointerDownFromInput _isHeaderPressed={IsHeaderPressed}", _isHeaderPressed);
        Log.Debug("[Expander] HandlePointerDownFromInput exit: returning {Result}", _isHeaderPressed);
        return _isHeaderPressed;
    }

    internal bool HandlePointerUpFromInput(Vector2 pointerPosition)
    {
        Log.Debug("[Expander] HandlePointerUpFromInput entry: pointerPosition={PointerPosition}", pointerPosition);
        var shouldToggle = _isHeaderPressed && Contains(_headerRect, pointerPosition);
        Log.Debug("[Expander] HandlePointerUpFromInput shouldToggle={ShouldToggle}, _isHeaderPressed={IsHeaderPressed}", shouldToggle, _isHeaderPressed);
        _isHeaderPressed = false;
        Log.Debug("[Expander] HandlePointerUpFromInput _isHeaderPressed reset to false");
        if (!shouldToggle)
        {
            Log.Debug("[Expander] HandlePointerUpFromInput early exit - shouldToggle is false");
            return false;
        }

        Log.Information("[Expander] HandlePointerUpFromInput toggling IsExpanded from {OldValue} to {NewValue}", IsExpanded, !IsExpanded);
        IsExpanded = !IsExpanded;
        Log.Debug("[Expander] HandlePointerUpFromInput exit: returning true");
        return true;
    }
}
