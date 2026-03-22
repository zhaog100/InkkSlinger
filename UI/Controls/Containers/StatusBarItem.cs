using System;
using InkkSlinger.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace InkkSlinger;

public class StatusBarItem : ContentControl
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<StatusBarItem>();

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(StatusBarItem),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(StatusBarItem),
            new FrameworkPropertyMetadata(Color.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(StatusBarItem),
            new FrameworkPropertyMetadata(Color.Transparent, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(StatusBarItem),
            new FrameworkPropertyMetadata(
                0f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public new static readonly DependencyProperty PaddingProperty =
        DependencyProperty.Register(
            nameof(Padding),
            typeof(Thickness),
            typeof(StatusBarItem),
            new FrameworkPropertyMetadata(
                new Thickness(6f, 3f, 6f, 3f),
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange));

    public new static readonly DependencyProperty HorizontalContentAlignmentProperty =
        DependencyProperty.Register(
            nameof(HorizontalContentAlignment),
            typeof(HorizontalAlignment),
            typeof(StatusBarItem),
            new FrameworkPropertyMetadata(HorizontalAlignment.Left, FrameworkPropertyMetadataOptions.AffectsArrange));

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[StatusBarItem] Foreground get -> {Foreground}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBarItem] Foreground set <- {Foreground}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[StatusBarItem] Background get -> {Background}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBarItem] Background set <- {Background}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[StatusBarItem] BorderBrush get -> {BorderBrush}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBarItem] BorderBrush set <- {BorderBrush}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public new float BorderThickness
    {
        get
        {
            var value = GetValue<float>(BorderThicknessProperty);
            Log.Debug("[StatusBarItem] BorderThickness get -> {BorderThickness}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBarItem] BorderThickness set <- {BorderThickness}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    public new Thickness Padding
    {
        get
        {
            var value = GetValue<Thickness>(PaddingProperty);
            Log.Debug("[StatusBarItem] Padding get -> {Padding}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBarItem] Padding set <- {Padding}", value);
            SetValue(PaddingProperty, value);
        }
    }

    public new HorizontalAlignment HorizontalContentAlignment
    {
        get
        {
            var value = GetValue<HorizontalAlignment>(HorizontalContentAlignmentProperty);
            Log.Debug("[StatusBarItem] HorizontalContentAlignment get -> {HorizontalContentAlignment}", value);
            return value;
        }
        set
        {
            Log.Debug("[StatusBarItem] HorizontalContentAlignment set <- {HorizontalContentAlignment}", value);
            SetValue(HorizontalContentAlignmentProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[StatusBarItem] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        try
        {
            var contentDesired = base.MeasureOverride(availableSize);
            Log.Debug("[StatusBarItem] MeasureOverride contentDesired={ContentDesired}", contentDesired);

            var padding = Padding;
            var border = BorderThickness * 2f;
            Log.Debug("[StatusBarItem] MeasureOverride padding={Padding}, border={Border}", padding, border);

            if (ContentElement == null && Content is string text)
            {
                Log.Debug("[StatusBarItem] MeasureOverride text content detected: \"{Text}\", FontSize={FontSize}", text, FontSize);
                var width = UiTextRenderer.MeasureWidth(this, text, FontSize);
                var height = UiTextRenderer.GetLineHeight(this, FontSize);
                contentDesired = new Vector2(MathF.Max(contentDesired.X, width), MathF.Max(contentDesired.Y, height));
                Log.Debug("[StatusBarItem] MeasureOverride text-adjusted contentDesired={ContentDesired}, width={Width}, height={Height}", contentDesired, width, height);
            }

            var result = new Vector2(
                contentDesired.X + padding.Horizontal + border,
                contentDesired.Y + padding.Vertical + border);
            Log.Debug("[StatusBarItem] MeasureOverride exiting with result={Result}", result);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[StatusBarItem] MeasureOverride failed with availableSize={AvailableSize}", availableSize);
            throw;
        }
    }

    protected override Vector2 ArrangeOverride(Vector2 finalSize)
    {
        Log.Debug("[StatusBarItem] ArrangeOverride entered with finalSize={FinalSize}", finalSize);
        try
        {
            var padding = Padding;
            var border = BorderThickness;
            Log.Debug("[StatusBarItem] ArrangeOverride padding={Padding}, border={Border}", padding, border);

            if (ContentElement is FrameworkElement content)
            {
                Log.Debug("[StatusBarItem] ArrangeOverride arranging FrameworkElement content");

                var contentRect = new LayoutRect(
                    LayoutSlot.X + border + padding.Left,
                    LayoutSlot.Y + border + padding.Top,
                    MathF.Max(0f, finalSize.X - (border * 2f) - padding.Horizontal),
                    MathF.Max(0f, finalSize.Y - (border * 2f) - padding.Vertical));
                Log.Debug("[StatusBarItem] ArrangeOverride contentRect={ContentRect}", contentRect);

                content.Arrange(contentRect);
                Log.Debug("[StatusBarItem] ArrangeOverride FrameworkElement arranged successfully");
            }
            else
            {
                Log.Debug("[StatusBarItem] ArrangeOverride no FrameworkElement content to arrange, ContentElement={ContentElement}, Content={Content}", ContentElement, Content);
            }

            Log.Debug("[StatusBarItem] ArrangeOverride exiting with finalSize={FinalSize}", finalSize);
            return finalSize;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[StatusBarItem] ArrangeOverride failed with finalSize={FinalSize}", finalSize);
            throw;
        }
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[StatusBarItem] OnRender entered with Background={Background}, BorderThickness={BorderThickness}, Opacity={Opacity}", Background, BorderThickness, Opacity);
        try
        {
            if (Background.A > 0)
            {
                Log.Debug("[StatusBarItem] OnRender drawing background with alpha={Alpha}", Background.A);
                UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);
            }
            else
            {
                Log.Debug("[StatusBarItem] OnRender skipping background draw, Background.A={Alpha}", Background.A);
            }

            if (BorderThickness > 0f)
            {
                Log.Debug("[StatusBarItem] OnRender drawing border stroke");
                UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, BorderThickness, BorderBrush, Opacity);
            }
            else
            {
                Log.Debug("[StatusBarItem] OnRender skipping border stroke, BorderThickness={BorderThickness}", BorderThickness);
            }

            if (ContentElement == null && Content is string text && !string.IsNullOrEmpty(text))
            {
                Log.Debug("[StatusBarItem] OnRender drawing text content: \"{Text}\", FontSize={FontSize}", text, FontSize);
                var padding = Padding;
                var textX = LayoutSlot.X + BorderThickness + padding.Left;
                var textY = LayoutSlot.Y + ((LayoutSlot.Height - UiTextRenderer.GetLineHeight(this, FontSize)) / 2f);
                Log.Debug("[StatusBarItem] OnRender text position: ({TextX}, {TextY}), Foreground={Foreground}", textX, textY, Foreground * Opacity);
                UiTextRenderer.DrawString(spriteBatch, this, text, new Vector2(textX, textY), Foreground * Opacity, FontSize);
            }
            else
            {
                Log.Debug("[StatusBarItem] OnRender skipping text draw, ContentElement={ContentElement}, ContentIsString={IsString}, IsNullOrEmpty={IsNullOrEmpty}",
                    ContentElement, Content is string, Content is string s && !string.IsNullOrEmpty(s));
            }

            Log.Debug("[StatusBarItem] OnRender completed");
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[StatusBarItem] OnRender failed");
            throw;
        }
    }
}
