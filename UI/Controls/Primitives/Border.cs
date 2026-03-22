using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Border : Decorator
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Border>();

    public static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Brush),
            typeof(Border),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender,
                static (dependencyObject, args) =>
                {
                    Log.Debug("[Border] BackgroundProperty changed on {DependencyObject}", dependencyObject);
                    if (dependencyObject is Border border)
                    {
                        border.OnBackgroundBrushChanged(args);
                    }
                }));

    public static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Brush),
            typeof(Border),
            new FrameworkPropertyMetadata(
                null,
                FrameworkPropertyMetadataOptions.AffectsRender,
                static (dependencyObject, args) =>
                {
                    Log.Debug("[Border] BorderBrushProperty changed on {DependencyObject}", dependencyObject);
                    if (dependencyObject is Border border)
                    {
                        border.OnBorderBrushChanged(args);
                    }
                }));

    public static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(Thickness),
            typeof(Border),
            new FrameworkPropertyMetadata(Thickness.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(Border),
            new FrameworkPropertyMetadata(Thickness.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public static readonly DependencyProperty CornerRadiusProperty =
        DependencyProperty.Register(
            nameof(CornerRadius),
            typeof(CornerRadius),
            typeof(Border),
            new FrameworkPropertyMetadata(
                CornerRadius.Empty,
                FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) =>
                {
                    if (value is CornerRadius cornerRadius)
                    {
                        var clamped = cornerRadius.ClampNonNegative();
                        if (!clamped.Equals(cornerRadius))
                        {
                            Log.Warning("[Border] CornerRadius clamped from {OldCornerRadius} to {NewCornerRadius}", cornerRadius, clamped);
                        }
                        return clamped;
                    }
                    return CornerRadius.Empty;
                }));

    public Brush? Background
    {
        get => GetValue<Brush>(BackgroundProperty);
        set => SetValue(BackgroundProperty, value);
    }

    public Brush? BorderBrush
    {
        get => GetValue<Brush>(BorderBrushProperty);
        set => SetValue(BorderBrushProperty, value);
    }

    public Thickness BorderThickness
    {
        get => GetValue<Thickness>(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public Thickness Padding
    {
        get => GetValue<Thickness>(PaddingProperty);
        set => SetValue(PaddingProperty, value);
    }

    public CornerRadius CornerRadius
    {
        get => GetValue<CornerRadius>(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Border] MeasureOverride called with availableSize={AvailableSize}", availableSize);
        var chrome = GetChromeThickness();
        Log.Debug("[Border] Chrome thickness calculated: {Chrome}", chrome);
        var innerAvailable = new Vector2(
            MathF.Max(0f, availableSize.X - chrome.Horizontal),
            MathF.Max(0f, availableSize.Y - chrome.Vertical));
        Log.Debug("[Border] Inner available size: {InnerAvailable}", innerAvailable);

        if (Child is not FrameworkElement childElement)
        {
            Log.Debug("[Border] MeasureOverride early return - no child FrameworkElement, returning chrome size");
            return new Vector2(chrome.Horizontal, chrome.Vertical);
        }

        childElement.Measure(innerAvailable);
        var result = new Vector2(
            childElement.DesiredSize.X + chrome.Horizontal,
            childElement.DesiredSize.Y + chrome.Vertical);
        Log.Debug("[Border] MeasureOverride returning {Result}", result);
        return result;
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[Border] ArrangeOverride called with finalSize={FinalSize}", finalSize);
        if (Child is not FrameworkElement childElement)
        {
            Log.Debug("[Border] ArrangeOverride early return - no child FrameworkElement");
            return finalSize;
        }

        var border = BorderThickness;
        var padding = Padding;
        var left = border.Left + padding.Left;
        var top = border.Top + padding.Top;
        var right = border.Right + padding.Right;
        var bottom = border.Bottom + padding.Bottom;
        Log.Debug("[Border] ArrangeOverride calculated insets - left={Left}, top={Top}, right={Right}, bottom={Bottom}", left, top, right, bottom);

        var childRect = new LayoutRect(
            LayoutSlot.X + left,
            LayoutSlot.Y + top,
            MathF.Max(0f, finalSize.X - left - right),
            MathF.Max(0f, finalSize.Y - top - bottom));
        Log.Debug("[Border] ArrangeOverride child rect: {ChildRect}", childRect);

        childElement.Arrange(childRect);
        Log.Debug("[Border] ArrangeOverride completed");
        return finalSize;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Border] OnRender called");
        base.OnRender(spriteBatch);

        var slot = LayoutSlot;
        Log.Debug("[Border] OnRender LayoutSlot: {LayoutSlot}", slot);
        if (slot.Width <= 0f || slot.Height <= 0f)
        {
            Log.Debug("[Border] OnRender early return - slot has zero dimensions");
            return;
        }

        var backgroundColor = Background?.ToColor() ?? Color.Transparent;
        var borderColor = BorderBrush?.ToColor() ?? Color.Transparent;
        var borderThickness = GetRenderBorderThickness();
        var outerRadii = CreateOuterRadii(CornerRadius, slot.Width, slot.Height);
        Log.Debug("[Border] OnRender calculated - backgroundColor={BackgroundColor}, borderColor={BorderColor}, borderThickness={BorderThickness}, outerRadii has radius={HasRadius}",
            backgroundColor, borderColor, borderThickness, outerRadii.HasAnyRadius);

        if (!outerRadii.HasAnyRadius)
        {
            Log.Debug("[Border] OnRender drawing rectangular border");
            DrawRectangularBorder(spriteBatch, slot, borderThickness, backgroundColor, borderColor);
            return;
        }

        if (backgroundColor.A > 0)
        {
            Log.Debug("[Border] OnRender drawing rounded rect fill");
            DrawRoundedRectFill(spriteBatch, slot, outerRadii, backgroundColor);
        }

        if (!HasVisibleBorder(borderThickness, borderColor))
        {
            Log.Debug("[Border] OnRender early return - no visible border");
            return;
        }

        Log.Debug("[Border] OnRender drawing rounded border");
        DrawRoundedBorder(spriteBatch, slot, borderThickness, outerRadii, borderColor);
    }

    private Thickness GetChromeThickness()
    {
        Log.Debug("[Border] GetChromeThickness called");
        var border = BorderThickness;
        var padding = Padding;
        var result = new Thickness(
            border.Left + padding.Left,
            border.Top + padding.Top,
            border.Right + padding.Right,
            border.Bottom + padding.Bottom);
        Log.Debug("[Border] GetChromeThickness returning {Result}", result);
        return result;
    }

    private Thickness GetRenderBorderThickness()
    {
        Log.Debug("[Border] GetRenderBorderThickness called");
        var border = BorderThickness;
        var result = new Thickness(
            MathF.Max(0f, border.Left),
            MathF.Max(0f, border.Top),
            MathF.Max(0f, border.Right),
            MathF.Max(0f, border.Bottom));
        Log.Debug("[Border] GetRenderBorderThickness returning {Result}", result);
        return result;
    }

    private void OnBackgroundBrushChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[Border] OnBackgroundBrushChanged called with oldValue={OldValue}, newValue={NewValue}", args.OldValue, args.NewValue);
        if (args.OldValue is Brush oldBrush)
        {
            Log.Debug("[Border] Unsubscribing from old Background brush: {OldBrush}", oldBrush);
            oldBrush.Changed -= OnBackgroundBrushMutated;
        }

        if (args.NewValue is Brush newBrush)
        {
            Log.Debug("[Border] Subscribing to new Background brush: {NewBrush}", newBrush);
            newBrush.Changed += OnBackgroundBrushMutated;
        }
    }

    private void OnBorderBrushChanged(DependencyPropertyChangedEventArgs args)
    {
        Log.Debug("[Border] OnBorderBrushChanged called with oldValue={OldValue}, newValue={NewValue}", args.OldValue, args.NewValue);
        if (args.OldValue is Brush oldBrush)
        {
            Log.Debug("[Border] Unsubscribing from old BorderBrush: {OldBrush}", oldBrush);
            oldBrush.Changed -= OnBorderBrushMutated;
        }

        if (args.NewValue is Brush newBrush)
        {
            Log.Debug("[Border] Subscribing to new BorderBrush: {NewBrush}", newBrush);
            newBrush.Changed += OnBorderBrushMutated;
        }
    }

    private void OnBackgroundBrushMutated()
    {
        Log.Debug("[Border] OnBackgroundBrushMutated called - invalidating visual");
        InvalidateVisual();
    }

    private void OnBorderBrushMutated()
    {
        Log.Debug("[Border] OnBorderBrushMutated called - invalidating visual");
        InvalidateVisual();
    }

    private void DrawRectangularBorder(
        SpriteBatch spriteBatch,
        LayoutRect slot,
        Thickness borderThickness,
        Color backgroundColor,
        Color borderColor)
    {
        Log.Debug("[Border] DrawRectangularBorder called with slot={Slot}, borderThickness={BorderThickness}, backgroundColor={BackgroundColor}, borderColor={BorderColor}",
            slot, borderThickness, backgroundColor, borderColor);

        if (backgroundColor.A > 0)
        {
            Log.Debug("[Border] DrawRectangularBorder drawing background fill");
            UiDrawing.DrawFilledRect(spriteBatch, slot, backgroundColor, Opacity);
        }

        if (!HasVisibleBorder(borderThickness, borderColor))
        {
            Log.Debug("[Border] DrawRectangularBorder early return - no visible border");
            return;
        }

        if (borderThickness.Left > 0f)
        {
            Log.Debug("[Border] DrawRectangularBorder drawing left border edge");
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X, slot.Y, borderThickness.Left, slot.Height),
                borderColor,
                Opacity);
        }

        if (borderThickness.Right > 0f)
        {
            Log.Debug("[Border] DrawRectangularBorder drawing right border edge");
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X + slot.Width - borderThickness.Right, slot.Y, borderThickness.Right, slot.Height),
                borderColor,
                Opacity);
        }

        if (borderThickness.Top > 0f)
        {
            Log.Debug("[Border] DrawRectangularBorder drawing top border edge");
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X, slot.Y, slot.Width, borderThickness.Top),
                borderColor,
                Opacity);
        }

        if (borderThickness.Bottom > 0f)
        {
            Log.Debug("[Border] DrawRectangularBorder drawing bottom border edge");
            UiDrawing.DrawFilledRect(
                spriteBatch,
                new LayoutRect(slot.X, slot.Y + slot.Height - borderThickness.Bottom, slot.Width, borderThickness.Bottom),
                borderColor,
                Opacity);
        }
    }

    private void DrawRoundedRectFill(
        SpriteBatch spriteBatch,
        LayoutRect rect,
        RoundedRectRadii radii,
        Color color)
    {
        Log.Debug("[Border] DrawRoundedRectFill called with rect={Rect}, radii={Radii}, color={Color}", rect, radii, color);
        Span<Vector2> polygon = stackalloc Vector2[96];
        var pointCount = BuildRoundedRectPolygon(rect, radii, polygon);
        Log.Debug("[Border] DrawRoundedRectFill built polygon with {PointCount} points", pointCount);
        if (pointCount >= 3)
        {
            UiDrawing.DrawFilledPolygon(spriteBatch, polygon[..pointCount], color, Opacity);
        }
    }

    private void DrawRoundedBorder(
        SpriteBatch spriteBatch,
        LayoutRect outerRect,
        Thickness borderThickness,
        RoundedRectRadii outerRadii,
        Color borderColor)
    {
        Log.Debug("[Border] DrawRoundedBorder called with outerRect={OuterRect}, borderThickness={BorderThickness}, outerRadii={OuterRadii}, borderColor={BorderColor}",
            outerRect, borderThickness, outerRadii, borderColor);
        var innerRect = new LayoutRect(
            outerRect.X + borderThickness.Left,
            outerRect.Y + borderThickness.Top,
            MathF.Max(0f, outerRect.Width - borderThickness.Left - borderThickness.Right),
            MathF.Max(0f, outerRect.Height - borderThickness.Top - borderThickness.Bottom));
        Log.Debug("[Border] DrawRoundedBorder calculated innerRect: {InnerRect}", innerRect);

        if (innerRect.Width <= 0f || innerRect.Height <= 0f)
        {
            Log.Debug("[Border] DrawRoundedBorder inner rect has zero dimensions - drawing fill instead");
            DrawRoundedRectFill(spriteBatch, outerRect, outerRadii, borderColor);
            return;
        }

        var innerRadii = NormalizeRadii(
            new RoundedRectRadii(
                MathF.Max(0f, outerRadii.TopLeftX - borderThickness.Left),
                MathF.Max(0f, outerRadii.TopLeftY - borderThickness.Top),
                MathF.Max(0f, outerRadii.TopRightX - borderThickness.Right),
                MathF.Max(0f, outerRadii.TopRightY - borderThickness.Top),
                MathF.Max(0f, outerRadii.BottomRightX - borderThickness.Right),
                MathF.Max(0f, outerRadii.BottomRightY - borderThickness.Bottom),
                MathF.Max(0f, outerRadii.BottomLeftX - borderThickness.Left),
                MathF.Max(0f, outerRadii.BottomLeftY - borderThickness.Bottom)),
            innerRect.Width,
            innerRect.Height);
        Log.Debug("[Border] DrawRoundedBorder calculated innerRadii: {InnerRadii}", innerRadii);

        Log.Debug("[Border] DrawRoundedBorder drawing top border band");
        DrawBorderBand(
            spriteBatch,
            outerRect.X + outerRadii.TopLeftX,
            outerRect.Y,
            outerRect.Width - outerRadii.TopLeftX - outerRadii.TopRightX,
            borderThickness.Top,
            borderColor);
        Log.Debug("[Border] DrawRoundedBorder drawing bottom border band");
        DrawBorderBand(
            spriteBatch,
            outerRect.X + outerRadii.BottomLeftX,
            outerRect.Y + outerRect.Height - borderThickness.Bottom,
            outerRect.Width - outerRadii.BottomLeftX - outerRadii.BottomRightX,
            borderThickness.Bottom,
            borderColor);
        Log.Debug("[Border] DrawRoundedBorder drawing left border band");
        DrawBorderBand(
            spriteBatch,
            outerRect.X,
            outerRect.Y + outerRadii.TopLeftY,
            borderThickness.Left,
            outerRect.Height - outerRadii.TopLeftY - outerRadii.BottomLeftY,
            borderColor);
        Log.Debug("[Border] DrawRoundedBorder drawing right border band");
        DrawBorderBand(
            spriteBatch,
            outerRect.X + outerRect.Width - borderThickness.Right,
            outerRect.Y + outerRadii.TopRightY,
            borderThickness.Right,
            outerRect.Height - outerRadii.TopRightY - outerRadii.BottomRightY,
            borderColor);

        Log.Debug("[Border] DrawRoundedBorder drawing corner segments");
        DrawCornerBorderSegment(spriteBatch, BorderCorner.TopLeft, outerRect, innerRect, outerRadii, innerRadii, borderColor);
        DrawCornerBorderSegment(spriteBatch, BorderCorner.TopRight, outerRect, innerRect, outerRadii, innerRadii, borderColor);
        DrawCornerBorderSegment(spriteBatch, BorderCorner.BottomRight, outerRect, innerRect, outerRadii, innerRadii, borderColor);
        DrawCornerBorderSegment(spriteBatch, BorderCorner.BottomLeft, outerRect, innerRect, outerRadii, innerRadii, borderColor);
    }

    private void DrawBorderBand(SpriteBatch spriteBatch, float x, float y, float width, float height, Color color)
    {
        if (width <= 0f || height <= 0f || color.A == 0)
        {
            Log.Debug("[Border] DrawBorderBand early return - width={Width}, height={Height}, color.A={Alpha}", width, height, color.A);
            return;
        }

        Log.Debug("[Border] DrawBorderBand drawing band at x={X}, y={Y}, width={Width}, height={Height}", x, y, width, height);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(x, y, width, height), color, Opacity);
    }

    private void DrawCornerBorderSegment(
        SpriteBatch spriteBatch,
        BorderCorner corner,
        LayoutRect outerRect,
        LayoutRect innerRect,
        RoundedRectRadii outerRadii,
        RoundedRectRadii innerRadii,
        Color color)
    {
        Log.Debug("[Border] DrawCornerBorderSegment called with corner={Corner}, outerRect={OuterRect}, innerRect={InnerRect}, outerRadii={OuterRadii}, innerRadii={InnerRadii}, color={Color}",
            corner, outerRect, innerRect, outerRadii, innerRadii, color);
        Span<Vector2> polygon = stackalloc Vector2[64];
        var pointCount = BuildCornerBorderPolygon(corner, outerRect, innerRect, outerRadii, innerRadii, polygon);
        Log.Debug("[Border] DrawCornerBorderSegment built polygon with {PointCount} points for corner {Corner}", pointCount, corner);
        if (pointCount >= 3)
        {
            UiDrawing.DrawFilledPolygon(spriteBatch, polygon[..pointCount], color, Opacity);
        }
    }

    private static bool HasVisibleBorder(Thickness thickness, Color borderColor)
    {
        var result = borderColor.A > 0 &&
               (thickness.Left > 0f || thickness.Top > 0f || thickness.Right > 0f || thickness.Bottom > 0f);
        Log.Debug("[Border] HasVisibleBorder called with thickness={Thickness}, borderColor={BorderColor} - returning {Result}", thickness, borderColor, result);
        return result;
    }

    private static RoundedRectRadii CreateOuterRadii(CornerRadius cornerRadius, float width, float height)
    {
        Log.Debug("[Border] CreateOuterRadii called with cornerRadius={CornerRadius}, width={Width}, height={Height}", cornerRadius, width, height);
        var clamped = cornerRadius.ClampNonNegative();
        if (!clamped.Equals(cornerRadius))
        {
            Log.Warning("[Border] CreateOuterRadii clamped cornerRadius from {Old} to {New}", cornerRadius, clamped);
        }
        var result = NormalizeRadii(
            new RoundedRectRadii(
                clamped.TopLeft,
                clamped.TopLeft,
                clamped.TopRight,
                clamped.TopRight,
                clamped.BottomRight,
                clamped.BottomRight,
                clamped.BottomLeft,
                clamped.BottomLeft),
            width,
            height);
        Log.Debug("[Border] CreateOuterRadii returning {Result}", result);
        return result;
    }

    private static RoundedRectRadii NormalizeRadii(RoundedRectRadii radii, float width, float height)
    {
        Log.Debug("[Border] NormalizeRadii called with radii={Radii}, width={Width}, height={Height}", radii, width, height);
        if (width <= 0f || height <= 0f)
        {
            Log.Debug("[Border] NormalizeRadii early return - zero dimensions, returning Empty");
            return RoundedRectRadii.Empty;
        }

        var maxHorizontal = MathF.Max(radii.TopLeftX + radii.TopRightX, radii.BottomLeftX + radii.BottomRightX);
        var maxVertical = MathF.Max(radii.TopLeftY + radii.BottomLeftY, radii.TopRightY + radii.BottomRightY);
        var scaleX = maxHorizontal > width && maxHorizontal > 0f ? width / maxHorizontal : 1f;
        var scaleY = maxVertical > height && maxVertical > 0f ? height / maxVertical : 1f;
        Log.Debug("[Border] NormalizeRadii calculated maxHorizontal={MaxHorizontal}, maxVertical={MaxVertical}, scaleX={ScaleX}, scaleY={ScaleY}",
            maxHorizontal, maxVertical, scaleX, scaleY);

        if (scaleX >= 1f && scaleY >= 1f)
        {
            Log.Debug("[Border] NormalizeRadii no scaling needed, returning original radii");
            return radii;
        }

        var result = new RoundedRectRadii(
            radii.TopLeftX * scaleX,
            radii.TopLeftY * scaleY,
            radii.TopRightX * scaleX,
            radii.TopRightY * scaleY,
            radii.BottomRightX * scaleX,
            radii.BottomRightY * scaleY,
            radii.BottomLeftX * scaleX,
            radii.BottomLeftY * scaleY);
        Log.Debug("[Border] NormalizeRadii returning scaled result: {Result}", result);
        return result;
    }

    private static int BuildRoundedRectPolygon(LayoutRect rect, RoundedRectRadii radii, Span<Vector2> buffer)
    {
        Log.Debug("[Border] BuildRoundedRectPolygon called with rect={Rect}, radii={Radii}", rect, radii);
        if (!radii.HasAnyRadius)
        {
            Log.Debug("[Border] BuildRoundedRectPolygon no radius - building simple rectangle polygon");
            buffer[0] = new Vector2(rect.X, rect.Y);
            buffer[1] = new Vector2(rect.X + rect.Width, rect.Y);
            buffer[2] = new Vector2(rect.X + rect.Width, rect.Y + rect.Height);
            buffer[3] = new Vector2(rect.X, rect.Y + rect.Height);
            return 4;
        }

        var count = 0;
        count = AddPoint(buffer, count, new Vector2(rect.X + radii.TopLeftX, rect.Y));
        count = AddPoint(buffer, count, new Vector2(rect.X + rect.Width - radii.TopRightX, rect.Y));
        count = AppendArc(buffer, count, new Vector2(rect.X + rect.Width - radii.TopRightX, rect.Y + radii.TopRightY), radii.TopRightX, radii.TopRightY, -MathF.PI / 2f, 0f, includeStart: false);
        count = AddPoint(buffer, count, new Vector2(rect.X + rect.Width, rect.Y + rect.Height - radii.BottomRightY));
        count = AppendArc(buffer, count, new Vector2(rect.X + rect.Width - radii.BottomRightX, rect.Y + rect.Height - radii.BottomRightY), radii.BottomRightX, radii.BottomRightY, 0f, MathF.PI / 2f, includeStart: false);
        count = AddPoint(buffer, count, new Vector2(rect.X + radii.BottomLeftX, rect.Y + rect.Height));
        count = AppendArc(buffer, count, new Vector2(rect.X + radii.BottomLeftX, rect.Y + rect.Height - radii.BottomLeftY), radii.BottomLeftX, radii.BottomLeftY, MathF.PI / 2f, MathF.PI, includeStart: false);
        count = AddPoint(buffer, count, new Vector2(rect.X, rect.Y + radii.TopLeftY));
        count = AppendArc(buffer, count, new Vector2(rect.X + radii.TopLeftX, rect.Y + radii.TopLeftY), radii.TopLeftX, radii.TopLeftY, MathF.PI, MathF.PI * 1.5f, includeStart: false);
        Log.Debug("[Border] BuildRoundedRectPolygon returning point count: {Count}", count);
        return count;
    }

    private static int BuildCornerBorderPolygon(
        BorderCorner corner,
        LayoutRect outerRect,
        LayoutRect innerRect,
        RoundedRectRadii outerRadii,
        RoundedRectRadii innerRadii,
        Span<Vector2> buffer)
    {
        Log.Debug("[Border] BuildCornerBorderPolygon called with corner={Corner}, outerRect={OuterRect}, innerRect={InnerRect}, outerRadii={OuterRadii}, innerRadii={InnerRadii}",
            corner, outerRect, innerRect, outerRadii, innerRadii);
        var count = 0;

        switch (corner)
        {
            case BorderCorner.TopLeft:
                if (outerRadii.TopLeftX <= 0f && outerRadii.TopLeftY <= 0f)
                {
                    Log.Debug("[Border] BuildCornerBorderPolygon TopLeft early return - zero radii");
                    return 0;
                }

                count = AppendArc(buffer, count, new Vector2(outerRect.X + outerRadii.TopLeftX, outerRect.Y + outerRadii.TopLeftY), outerRadii.TopLeftX, outerRadii.TopLeftY, MathF.PI * 1.5f, MathF.PI, includeStart: true);
                count = AppendInnerBoundary(buffer, count, new Vector2(innerRect.X + innerRadii.TopLeftX, innerRect.Y + innerRadii.TopLeftY), innerRadii.TopLeftX, innerRadii.TopLeftY, MathF.PI, MathF.PI * 1.5f, new Vector2(innerRect.X, innerRect.Y));
                Log.Debug("[Border] BuildCornerBorderPolygon TopLeft returning count: {Count}", count);
                return count;

            case BorderCorner.TopRight:
                if (outerRadii.TopRightX <= 0f && outerRadii.TopRightY <= 0f)
                {
                    Log.Debug("[Border] BuildCornerBorderPolygon TopRight early return - zero radii");
                    return 0;
                }

                count = AppendArc(buffer, count, new Vector2(outerRect.X + outerRect.Width - outerRadii.TopRightX, outerRect.Y + outerRadii.TopRightY), outerRadii.TopRightX, outerRadii.TopRightY, -MathF.PI / 2f, 0f, includeStart: true);
                count = AppendInnerBoundary(buffer, count, new Vector2(innerRect.X + innerRect.Width - innerRadii.TopRightX, innerRect.Y + innerRadii.TopRightY), innerRadii.TopRightX, innerRadii.TopRightY, 0f, -MathF.PI / 2f, new Vector2(innerRect.X + innerRect.Width, innerRect.Y));
                Log.Debug("[Border] BuildCornerBorderPolygon TopRight returning count: {Count}", count);
                return count;

            case BorderCorner.BottomRight:
                if (outerRadii.BottomRightX <= 0f && outerRadii.BottomRightY <= 0f)
                {
                    Log.Debug("[Border] BuildCornerBorderPolygon BottomRight early return - zero radii");
                    return 0;
                }

                count = AppendArc(buffer, count, new Vector2(outerRect.X + outerRect.Width - outerRadii.BottomRightX, outerRect.Y + outerRect.Height - outerRadii.BottomRightY), outerRadii.BottomRightX, outerRadii.BottomRightY, 0f, MathF.PI / 2f, includeStart: true);
                count = AppendInnerBoundary(buffer, count, new Vector2(innerRect.X + innerRect.Width - innerRadii.BottomRightX, innerRect.Y + innerRect.Height - innerRadii.BottomRightY), innerRadii.BottomRightX, innerRadii.BottomRightY, MathF.PI / 2f, 0f, new Vector2(innerRect.X + innerRect.Width, innerRect.Y + innerRect.Height));
                Log.Debug("[Border] BuildCornerBorderPolygon BottomRight returning count: {Count}", count);
                return count;

            case BorderCorner.BottomLeft:
                if (outerRadii.BottomLeftX <= 0f && outerRadii.BottomLeftY <= 0f)
                {
                    Log.Debug("[Border] BuildCornerBorderPolygon BottomLeft early return - zero radii");
                    return 0;
                }

                count = AppendArc(buffer, count, new Vector2(outerRect.X + outerRadii.BottomLeftX, outerRect.Y + outerRect.Height - outerRadii.BottomLeftY), outerRadii.BottomLeftX, outerRadii.BottomLeftY, MathF.PI / 2f, MathF.PI, includeStart: true);
                count = AppendInnerBoundary(buffer, count, new Vector2(innerRect.X + innerRadii.BottomLeftX, innerRect.Y + innerRect.Height - innerRadii.BottomLeftY), innerRadii.BottomLeftX, innerRadii.BottomLeftY, MathF.PI, MathF.PI / 2f, new Vector2(innerRect.X, innerRect.Y + innerRect.Height));
                Log.Debug("[Border] BuildCornerBorderPolygon BottomLeft returning count: {Count}", count);
                return count;

            default:
                Log.Warning("[Border] BuildCornerBorderPolygon unknown corner: {Corner}", corner);
                return 0;
        }
    }

    private static int AppendInnerBoundary(
        Span<Vector2> buffer,
        int count,
        Vector2 center,
        float radiusX,
        float radiusY,
        float startAngle,
        float endAngle,
        Vector2 fallbackPoint)
    {
        Log.Debug("[Border] AppendInnerBoundary called with center={Center}, radiusX={RadiusX}, radiusY={RadiusY}", center, radiusX, radiusY);
        if (radiusX <= 0f || radiusY <= 0f)
        {
            Log.Debug("[Border] AppendInnerBoundary using fallback point due to zero radius");
            return AddPoint(buffer, count, fallbackPoint);
        }

        var result = AppendArc(buffer, count, center, radiusX, radiusY, startAngle, endAngle, includeStart: true);
        Log.Debug("[Border] AppendInnerBoundary returning count: {Count}", result);
        return result;
    }

    private static int AppendArc(
        Span<Vector2> buffer,
        int count,
        Vector2 center,
        float radiusX,
        float radiusY,
        float startAngle,
        float endAngle,
        bool includeStart)
    {
        Log.Debug("[Border] AppendArc called with center={Center}, radiusX={RadiusX}, radiusY={RadiusY}, startAngle={StartAngle}, endAngle={EndAngle}, includeStart={IncludeStart}",
            center, radiusX, radiusY, startAngle, endAngle, includeStart);
        if (radiusX <= 0f || radiusY <= 0f)
        {
            var fallbackPoint = new Vector2(
                center.X + (MathF.Cos(endAngle) * radiusX),
                center.Y + (MathF.Sin(endAngle) * radiusY));
            Log.Debug("[Border] AppendArc zero radius - using fallback point: {FallbackPoint}", fallbackPoint);
            return AddPoint(buffer, count, fallbackPoint);
        }

        var segmentCount = GetArcSegmentCount(MathF.Max(radiusX, radiusY));
        Log.Debug("[Border] AppendArc calculated segmentCount: {SegmentCount}", segmentCount);
        var startIndex = includeStart ? 0 : 1;
        for (var index = startIndex; index <= segmentCount; index++)
        {
            var progress = (float)index / segmentCount;
            var angle = startAngle + ((endAngle - startAngle) * progress);
            count = AddPoint(buffer, count, new Vector2(
                center.X + (MathF.Cos(angle) * radiusX),
                center.Y + (MathF.Sin(angle) * radiusY)));
        }

        Log.Debug("[Border] AppendArc returning final count: {Count}", count);
        return count;
    }

    private static int AddPoint(Span<Vector2> buffer, int count, Vector2 point)
    {
        Log.Debug("[Border] AddPoint called with count={Count}, point={Point}", count, point);
        if (count > 0)
        {
            var previous = buffer[count - 1];
            if (MathF.Abs(previous.X - point.X) < 0.01f && MathF.Abs(previous.Y - point.Y) < 0.01f)
            {
                Log.Debug("[Border] AddPoint skipping duplicate point (distance < 0.01)");
                return count;
            }
        }

        buffer[count] = point;
        Log.Debug("[Border] AddPoint added point, returning count: {Count}", count + 1);
        return count + 1;
    }

    private static int GetArcSegmentCount(float radius)
    {
        var result = Math.Clamp((int)MathF.Ceiling(radius / 4f), 2, 12);
        Log.Debug("[Border] GetArcSegmentCount called with radius={Radius} - returning {Result}", radius, result);
        return result;
    }

    private enum BorderCorner
    {
        TopLeft,
        TopRight,
        BottomRight,
        BottomLeft
    }

    private readonly struct RoundedRectRadii
    {
        public RoundedRectRadii(
            float topLeftX,
            float topLeftY,
            float topRightX,
            float topRightY,
            float bottomRightX,
            float bottomRightY,
            float bottomLeftX,
            float bottomLeftY)
        {
            TopLeftX = topLeftX;
            TopLeftY = topLeftY;
            TopRightX = topRightX;
            TopRightY = topRightY;
            BottomRightX = bottomRightX;
            BottomRightY = bottomRightY;
            BottomLeftX = bottomLeftX;
            BottomLeftY = bottomLeftY;
        }

        public float TopLeftX { get; }

        public float TopLeftY { get; }

        public float TopRightX { get; }

        public float TopRightY { get; }

        public float BottomRightX { get; }

        public float BottomRightY { get; }

        public float BottomLeftX { get; }

        public float BottomLeftY { get; }

        public bool HasAnyRadius =>
            TopLeftX > 0f ||
            TopLeftY > 0f ||
            TopRightX > 0f ||
            TopRightY > 0f ||
            BottomRightX > 0f ||
            BottomRightY > 0f ||
            BottomLeftX > 0f ||
            BottomLeftY > 0f;

        public static RoundedRectRadii Empty => new(0f, 0f, 0f, 0f, 0f, 0f, 0f, 0f);

        public override string ToString() =>
            $"RoundedRectRadii(TL={TopLeftX},{TopLeftY} TR={TopRightX},{TopRightY} BR={BottomRightX},{BottomRightY} BL={BottomLeftX},{BottomLeftY})";
    }
}
