using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class GroupBox : ContentControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<GroupBox>();

    public static readonly DependencyProperty HeaderProperty =
        DependencyProperty.Register(
            nameof(Header),
            typeof(object),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                propertyChangedCallback: static (d, args) =>
                {
                    if (d is GroupBox groupBox)
                    {
                        Log.Debug("[GroupBox] HeaderProperty changed: oldValue={OldValue}, newValue={NewValue}", args.OldValue, args.NewValue);
                        groupBox.UpdateHeaderElement(args.OldValue, args.NewValue);
                    }
                }));

    public static readonly DependencyProperty HeaderTemplateProperty =
        DependencyProperty.Register(
            nameof(HeaderTemplate),
            typeof(DataTemplate),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HeaderTemplateSelectorProperty =
        DependencyProperty.Register(
            nameof(HeaderTemplateSelector),
            typeof(DataTemplateSelector),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(new Color(18, 26, 38), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(new Color(67, 96, 130), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) =>
                {
                    if (value is float v && v >= 0f)
                    {
                        return v;
                    }
                    Log.Warning("[GroupBox] BorderThickness coercion clamped negative value to 0f: value={Value}", value);
                    return 0f;
                }));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(
                new Thickness(8f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty HeaderPaddingProperty =
        DependencyProperty.Register(
            nameof(HeaderPadding),
            typeof(Thickness),
            typeof(GroupBox),
            new FrameworkPropertyMetadata(
                new Thickness(10f, 0f, 10f, 0f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    private UIElement? _headerElement;
    private LayoutRect _headerRect;
    private LayoutRect _contentRect;

    public object? Header
    {
        get => GetValue(HeaderProperty);
        set
        {
            Log.Debug("[GroupBox] Header set: value={Value}", value);
            SetValue(HeaderProperty, value);
        }
    }

    public DataTemplate? HeaderTemplate
    {
        get => GetValue<DataTemplate>(HeaderTemplateProperty);
        set
        {
            Log.Debug("[GroupBox] HeaderTemplate set: value={Value}", value);
            SetValue(HeaderTemplateProperty, value);
        }
    }

    public DataTemplateSelector? HeaderTemplateSelector
    {
        get => GetValue<DataTemplateSelector>(HeaderTemplateSelectorProperty);
        set
        {
            Log.Debug("[GroupBox] HeaderTemplateSelector set: value={Value}", value);
            SetValue(HeaderTemplateSelectorProperty, value);
        }
    }

    public new Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set
        {
            Log.Debug("[GroupBox] Foreground set: value={Value}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color Background
    {
        get => GetValue<Color>(BackgroundProperty);
        set
        {
            Log.Debug("[GroupBox] Background set: value={Value}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get => GetValue<Color>(BorderBrushProperty);
        set
        {
            Log.Debug("[GroupBox] BorderBrush set: value={Value}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get => GetValue<float>(BorderThicknessProperty);
        set
        {
            Log.Debug("[GroupBox] BorderThickness set: value={Value}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Thickness Padding
    {
        get => GetValue<Thickness>(PaddingProperty);
        set
        {
            Log.Debug("[GroupBox] Padding set: value={Value}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public Thickness HeaderPadding
    {
        get => GetValue<Thickness>(HeaderPaddingProperty);
        set
        {
            Log.Debug("[GroupBox] HeaderPadding set: value={Value}", value);
            SetValue(HeaderPaddingProperty, value);
        }
    }

    public override IEnumerable<UIElement> GetVisualChildren()
    {
        Log.Debug("[GroupBox] GetVisualChildren entry");
        foreach (var child in base.GetVisualChildren())
        {
            yield return child;
        }

        if (_headerElement != null && !ReferenceEquals(_headerElement, ContentElement))
        {
            Log.Debug("[GroupBox] GetVisualChildren returning header element: {HeaderElement}", _headerElement);
            yield return _headerElement;
        }
        Log.Debug("[GroupBox] GetVisualChildren exiting, no header element to return");
    }

    internal override int GetVisualChildCountForTraversal()
    {
        Log.Debug("[GroupBox] GetVisualChildCountForTraversal entry");
        var baseCount = base.GetVisualChildCountForTraversal();
        var result = baseCount + (_headerElement != null && !ReferenceEquals(_headerElement, ContentElement) ? 1 : 0);
        Log.Debug("[GroupBox] GetVisualChildCountForTraversal result: {Result}, baseCount={BaseCount}, hasHeaderElement={HasHeaderElement}", result, baseCount, _headerElement != null && !ReferenceEquals(_headerElement, ContentElement));
        return result;
    }

    internal override UIElement GetVisualChildAtForTraversal(int index)
    {
        Log.Debug("[GroupBox] GetVisualChildAtForTraversal entry: index={Index}", index);
        var baseCount = base.GetVisualChildCountForTraversal();
        if (index < baseCount)
        {
            Log.Debug("[GroupBox] GetVisualChildAtForTraversal returning base child at index={Index}", index);
            return base.GetVisualChildAtForTraversal(index);
        }

        if (index == baseCount && _headerElement != null && !ReferenceEquals(_headerElement, ContentElement))
        {
            Log.Debug("[GroupBox] GetVisualChildAtForTraversal returning header element at index={Index}", index);
            return _headerElement;
        }

        Log.Error("[GroupBox] GetVisualChildAtForTraversal index out of range: index={Index}, baseCount={BaseCount}", index, baseCount);
        throw new ArgumentOutOfRangeException(nameof(index));
    }

    public override IEnumerable<UIElement> GetLogicalChildren()
    {
        Log.Debug("[GroupBox] GetLogicalChildren entry");
        foreach (var child in base.GetLogicalChildren())
        {
            yield return child;
        }

        if (_headerElement != null && !ReferenceEquals(_headerElement, ContentElement))
        {
            Log.Debug("[GroupBox] GetLogicalChildren returning header element: {HeaderElement}", _headerElement);
            yield return _headerElement;
        }
        Log.Debug("[GroupBox] GetLogicalChildren exiting, no header element to return");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[GroupBox] MeasureOverride entry: availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        if (HasTemplateRoot)
        {
            Log.Debug("[GroupBox] MeasureOverride early exit - HasTemplateRoot=true, returning desired={Desired}", desired);
            return desired;
        }

        var border = BorderThickness;
        var padding = Padding;
        var headerPadding = HeaderPadding;
        Log.Debug("[GroupBox] MeasureOverride border={Border}, padding={Padding}, headerPadding={HeaderPadding}", border, padding, headerPadding);

        var headerSize = MeasureHeader(availableSize);
        var headerHeight = MathF.Max(0f, headerSize.Y);
        Log.Debug("[GroupBox] MeasureOverride headerSize={HeaderSize}, headerHeight={HeaderHeight}", headerSize, headerHeight);

        var contentAvailable = new Vector2(
            MathF.Max(0f, availableSize.X - (border * 2f) - padding.Horizontal),
            MathF.Max(0f, availableSize.Y - (border * 2f) - padding.Vertical - headerHeight));
        Log.Debug("[GroupBox] MeasureOverride contentAvailable={ContentAvailable}", contentAvailable);

        var contentDesired = Vector2.Zero;
        if (ContentElement is FrameworkElement content)
        {
            content.Measure(contentAvailable);
            contentDesired = content.DesiredSize;
            Log.Debug("[GroupBox] MeasureOverride measured content: contentDesired={ContentDesired}", contentDesired);
        }
        else
        {
            Log.Debug("[GroupBox] MeasureOverride no FrameworkElement content, contentDesired=Zero");
        }

        var desiredWidth = MathF.Max(
            contentDesired.X + (border * 2f) + padding.Horizontal,
            headerSize.X + (border * 2f) + headerPadding.Horizontal);
        var desiredHeight = headerHeight + contentDesired.Y + (border * 2f) + padding.Vertical;

        var result = new Vector2(desiredWidth, desiredHeight);
        Log.Debug("[GroupBox] MeasureOverride exit: result={Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[GroupBox] ArrangeOverride entry: finalSize={FinalSize}", finalSize);
        base.ArrangeOverride(finalSize);
        if (HasTemplateRoot)
        {
            Log.Debug("[GroupBox] ArrangeOverride early exit - HasTemplateRoot=true, returning finalSize={FinalSize}", finalSize);
            return finalSize;
        }

        var border = BorderThickness;
        var padding = Padding;
        Log.Debug("[GroupBox] ArrangeOverride border={Border}, padding={Padding}", border, padding);

        var headerSize = MeasureHeader(finalSize);
        var headerHeight = MathF.Max(0f, headerSize.Y);
        Log.Debug("[GroupBox] ArrangeOverride headerSize={HeaderSize}, headerHeight={HeaderHeight}", headerSize, headerHeight);

        _headerRect = new LayoutRect(
            LayoutSlot.X + border + HeaderPadding.Left,
            LayoutSlot.Y,
            MathF.Max(0f, headerSize.X),
            headerHeight);
        Log.Debug("[GroupBox] ArrangeOverride _headerRect={HeaderRect}", _headerRect);

        if (_headerElement is FrameworkElement header)
        {
            header.Arrange(_headerRect);
            Log.Debug("[GroupBox] ArrangeOverride arranged header element: {HeaderRect}", _headerRect);
        }
        else
        {
            Log.Debug("[GroupBox] ArrangeOverride no FrameworkElement header to arrange");
        }

        _contentRect = new LayoutRect(
            LayoutSlot.X + border + padding.Left,
            LayoutSlot.Y + border + padding.Top + headerHeight,
            MathF.Max(0f, finalSize.X - (border * 2f) - padding.Horizontal),
            MathF.Max(0f, finalSize.Y - (border * 2f) - padding.Vertical - headerHeight));
        Log.Debug("[GroupBox] ArrangeOverride _contentRect={ContentRect}", _contentRect);

        if (ContentElement is FrameworkElement content)
        {
            content.Arrange(_contentRect);
            Log.Debug("[GroupBox] ArrangeOverride arranged content element: {ContentRect}", _contentRect);
        }
        else
        {
            Log.Debug("[GroupBox] ArrangeOverride no FrameworkElement content to arrange");
        }

        Log.Debug("[GroupBox] ArrangeOverride exit: finalSize={FinalSize}", finalSize);
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[GroupBox] OnRender entry: HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot);
        base.OnRender(spriteBatch);
        if (HasTemplateRoot)
        {
            Log.Debug("[GroupBox] OnRender early exit - HasTemplateRoot=true");
            return;
        }

        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);
        Log.Debug("[GroupBox] OnRender drew background: LayoutSlot={LayoutSlot}, Background={Background}, Opacity={Opacity}", LayoutSlot, Background, Opacity);

        if (BorderThickness > 0f)
        {
            Log.Debug("[GroupBox] OnRender drawing border: BorderThickness={BorderThickness}", BorderThickness);
            var topY = LayoutSlot.Y;
            var leftX = LayoutSlot.X;
            var rightX = LayoutSlot.X + LayoutSlot.Width - BorderThickness;
            var bottomY = LayoutSlot.Y + LayoutSlot.Height - BorderThickness;

            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(leftX, topY, BorderThickness, LayoutSlot.Height), BorderBrush, Opacity);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(rightX, topY, BorderThickness, LayoutSlot.Height), BorderBrush, Opacity);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(leftX, bottomY, LayoutSlot.Width, BorderThickness), BorderBrush, Opacity);

            var topLineLeft = leftX;
            var topLineRight = leftX + LayoutSlot.Width;
            if (_headerRect.Width > 0f)
            {
                Log.Debug("[GroupBox] OnRender drawing border with header gap: _headerRect.Width={HeaderRectWidth}", _headerRect.Width);
                var gapStart = _headerRect.X - 4f;
                var gapEnd = _headerRect.X + _headerRect.Width + 4f;
                var leftSegmentWidth = MathF.Max(0f, gapStart - topLineLeft);
                if (leftSegmentWidth > 0f)
                {
                    UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(topLineLeft, topY, leftSegmentWidth, BorderThickness), BorderBrush, Opacity);
                    Log.Debug("[GroupBox] OnRender drew left border segment: width={LeftSegmentWidth}", leftSegmentWidth);
                }

                var rightSegmentX = MathF.Max(gapEnd, topLineLeft);
                var rightSegmentWidth = MathF.Max(0f, topLineRight - rightSegmentX);
                if (rightSegmentWidth > 0f)
                {
                    UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(rightSegmentX, topY, rightSegmentWidth, BorderThickness), BorderBrush, Opacity);
                    Log.Debug("[GroupBox] OnRender drew right border segment: width={RightSegmentWidth}", rightSegmentWidth);
                }
            }
            else
            {
                Log.Debug("[GroupBox] OnRender drawing border without header gap (full width top line)");
                UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(topLineLeft, topY, LayoutSlot.Width, BorderThickness), BorderBrush, Opacity);
            }
        }
        else
        {
            Log.Debug("[GroupBox] OnRender skipping border - BorderThickness=0");
        }

        if (_headerElement == null && Header is string text && !string.IsNullOrWhiteSpace(text))
        {
            Log.Debug("[GroupBox] OnRender drawing header text: text={Text}", text);
            var textY = LayoutSlot.Y;
            UiTextRenderer.DrawString(spriteBatch, this, text, new Vector2(_headerRect.X, textY), Foreground * Opacity, FontSize);
        }
        else if (_headerElement != null)
        {
            Log.Debug("[GroupBox] OnRender skipping text header - _headerElement exists: {_headerElement}", _headerElement);
        }
        else if (Header is string headerText && string.IsNullOrWhiteSpace(headerText))
        {
            Log.Debug("[GroupBox] OnRender skipping text header - Header is null or whitespace");
        }
    }

    protected override void OnDependencyPropertyChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[GroupBox] OnDependencyPropertyChanged entry: Property={Property}", args.Property);
        base.OnDependencyPropertyChanged(args);

        if (args.Property == HeaderTemplateProperty || args.Property == HeaderTemplateSelectorProperty)
        {
            Log.Debug("[GroupBox] OnDependencyPropertyChanged triggering UpdateHeaderElement for template change: Property={Property}, Header={Header}", args.Property, Header);
            UpdateHeaderElement(Header, Header);
        }
        else
        {
            Log.Debug("[GroupBox] OnDependencyPropertyChanged ignoring property change: {Property}", args.Property);
        }
    }

    private Vector2 MeasureHeader(Vector2 availableSize)
    {
        Log.Debug("[GroupBox] MeasureHeader entry: availableSize={AvailableSize}", availableSize);
        if (_headerElement is FrameworkElement header)
        {
            header.Measure(availableSize);
            var result = header.DesiredSize;
            Log.Debug("[GroupBox] MeasureHeader FrameworkElement result: {Result}", result);
            return result;
        }

        if (Header is string text && !string.IsNullOrWhiteSpace(text))
        {
            var width = UiTextRenderer.MeasureWidth(this, text, FontSize);
            var height = UiTextRenderer.GetLineHeight(this, FontSize);
            var result = new Vector2(width, height);
            Log.Debug("[GroupBox] MeasureHeader string text result: {Result}, text={Text}", result, text);
            return result;
        }

        Log.Debug("[GroupBox] MeasureHeader no header content, returning Zero");
        return Vector2.Zero;
    }

    private void UpdateHeaderElement(object? oldHeader, object? newHeader)
    {
        Log.Debug("[GroupBox] UpdateHeaderElement entry: oldHeader={OldHeader}, newHeader={NewHeader}", oldHeader, newHeader);
        if (_headerElement != null)
        {
            Log.Debug("[GroupBox] UpdateHeaderElement clearing existing _headerElement: {_headerElement}", _headerElement);
            _headerElement.SetVisualParent(null);
            _headerElement.SetLogicalParent(null);
            _headerElement = null;
        }
        else
        {
            Log.Debug("[GroupBox] UpdateHeaderElement no existing _headerElement to clear");
        }

        if (newHeader is UIElement headerElement)
        {
            Log.Debug("[GroupBox] UpdateHeaderElement using newHeader as UIElement: {HeaderElement}", headerElement);
            _headerElement = headerElement;
        }
        else
        {
            Log.Debug("[GroupBox] UpdateHeaderElement resolving template for newHeader: {NewHeader}", newHeader);
            var template = DataTemplateResolver.ResolveTemplateForContent(
                this,
                newHeader,
                HeaderTemplate,
                HeaderTemplateSelector,
                this);
            if (template != null)
            {
                _headerElement = template.Build(newHeader, this);
                Log.Debug("[GroupBox] UpdateHeaderElement built template, _headerElement: {_headerElement}", _headerElement);
            }
            else
            {
                Log.Debug("[GroupBox] UpdateHeaderElement no template resolved for newHeader");
            }
        }

        if (_headerElement != null)
        {
            Log.Debug("[GroupBox] UpdateHeaderElement parenting _headerElement to this: {_headerElement}", _headerElement);
            _headerElement.SetVisualParent(this);
            _headerElement.SetLogicalParent(this);
        }
        else
        {
            Log.Debug("[GroupBox] UpdateHeaderElement _headerElement is null after update");
        }
        Log.Debug("[GroupBox] UpdateHeaderElement exit");
    }
}
