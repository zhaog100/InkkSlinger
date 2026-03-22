using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class Separator : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<Separator>();

    public static readonly DependencyProperty OrientationProperty =
        DependencyProperty.Register(
            nameof(Orientation),
            typeof(Orientation),
            typeof(Separator),
            new FrameworkPropertyMetadata(
                Orientation.Horizontal,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ThicknessProperty =
        DependencyProperty.Register(
            nameof(Thickness),
            typeof(float),
            typeof(Separator),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float thickness && thickness >= 1f ? thickness : 1f));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(Separator),
            new FrameworkPropertyMetadata(new Color(112, 112, 112), FrameworkPropertyMetadataOptions.AffectsRender));

    public Separator()
    {
        Log.Debug("[Separator] Constructor entry");
        IsHitTestVisible = false;
        Log.Debug("[Separator] Constructor exit, IsHitTestVisible={IsHitTestVisible}", IsHitTestVisible);
    }

    public Orientation Orientation
    {
        get => GetValue<Orientation>(OrientationProperty);
        set => SetValue(OrientationProperty, value);
    }

    public float Thickness
    {
        get => GetValue<float>(ThicknessProperty);
        set => SetValue(ThicknessProperty, value);
    }

    public new Color Foreground
    {
        get => GetValue<Color>(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[Separator] MeasureOverride entry, availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[Separator] MeasureOverride base desired={Desired}", desired);
        if (Orientation == Orientation.Horizontal)
        {
            Log.Debug("[Separator] MeasureOverride Orientation=Horizontal, Thickness={Thickness}", Thickness);
            desired.Y = MathF.Max(desired.Y, Thickness);
            desired.X = MathF.Max(desired.X, 8f);
            Log.Debug("[Separator] MeasureOverride Horizontal exit, desired={Desired}", desired);
        }
        else
        {
            Log.Debug("[Separator] MeasureOverride Orientation=Vertical, Thickness={Thickness}", Thickness);
            desired.X = MathF.Max(desired.X, Thickness);
            desired.Y = MathF.Max(desired.Y, 8f);
            Log.Debug("[Separator] MeasureOverride Vertical exit, desired={Desired}", desired);
        }

        return desired;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[Separator] OnRender entry, spriteBatch is not null={SpriteBatchNotNull}", spriteBatch != null);
        var hasStyleDrivenForeground = GetValueSource(ForegroundProperty) != DependencyPropertyValueSource.Default;
        var hasStyleDrivenBackground = GetValueSource(BackgroundProperty) != DependencyPropertyValueSource.Default;
        Log.Debug("[Separator] OnRender style driven state, hasStyleDrivenForeground={HasStyleDrivenForeground}, hasStyleDrivenBackground={HasStyleDrivenBackground}", hasStyleDrivenForeground, hasStyleDrivenBackground);
        var lineColor = hasStyleDrivenForeground
            ? Foreground
            : (hasStyleDrivenBackground ? Background : Foreground);

        Log.Debug("[Separator] OnRender lineColor determined, hasStyleDrivenForeground={HasStyleDrivenForeground}", hasStyleDrivenForeground);
        var slot = LayoutSlot;
        Log.Debug("[Separator] OnRender layout slot={Slot}", slot);
        if (Orientation == Orientation.Horizontal)
        {
            Log.Debug("[Separator] OnRender Orientation=Horizontal, Thickness={Thickness}", Thickness);
            var y = slot.Y + ((slot.Height - Thickness) / 2f);
            Log.Debug("[Separator] OnRender drawing horizontal line at y={Y}, slotWidth={SlotWidth}, thickness={Thickness}", y, slot.Width, Thickness);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, y, slot.Width, Thickness), lineColor, Opacity);
            Log.Debug("[Separator] OnRender Horizontal exit");
            return;
        }

        Log.Debug("[Separator] OnRender Orientation=Vertical, Thickness={Thickness}", Thickness);
        var x = slot.X + ((slot.Width - Thickness) / 2f);
        Log.Debug("[Separator] OnRender drawing vertical line at x={X}, slotHeight={SlotHeight}, thickness={Thickness}", x, slot.Height, Thickness);
        UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(x, slot.Y, Thickness, slot.Height), lineColor, Opacity);
        Log.Debug("[Separator] OnRender Vertical exit");
    }
}
