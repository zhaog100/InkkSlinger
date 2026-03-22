using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ResizeGrip : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ResizeGrip>();

    public static readonly DependencyProperty TargetProperty =
        DependencyProperty.Register(
            nameof(Target),
            typeof(FrameworkElement),
            typeof(ResizeGrip),
            new FrameworkPropertyMetadata(null));

    public static readonly DependencyProperty ResizeIncrementProperty =
        DependencyProperty.Register(
            nameof(ResizeIncrement),
            typeof(float),
            typeof(ResizeGrip),
            new FrameworkPropertyMetadata(
                1f,
                coerceValueCallback: static (_, value) => value is float step && step > 0f ? step : 1f));

    public static readonly DependencyProperty GripSizeProperty =
        DependencyProperty.Register(
            nameof(GripSize),
            typeof(float),
            typeof(ResizeGrip),
            new FrameworkPropertyMetadata(
                16f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float size && size >= 8f ? size : 8f));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(ResizeGrip),
            new FrameworkPropertyMetadata(new Color(0, 0, 0, 0), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(ResizeGrip),
            new FrameworkPropertyMetadata(new Color(196, 196, 196), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty IsMouseOverProperty =
        DependencyProperty.Register(
            nameof(IsMouseOver),
            typeof(bool),
            typeof(ResizeGrip),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsDraggingProperty =
        DependencyProperty.Register(
            nameof(IsDragging),
            typeof(bool),
            typeof(ResizeGrip),
            new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));


    public ResizeGrip()
    {
        Log.Debug("[ResizeGrip] ResizeGrip constructed");
    }

    public FrameworkElement? Target
    {
        get
        {
            var value = GetValue<FrameworkElement>(TargetProperty);
            Log.Debug("[ResizeGrip] Target getter returning {Target}", value);
            return value;
        }
        set
        {
            Log.Debug("[ResizeGrip] Target setter called with {Target}", value);
            SetValue(TargetProperty, value);
        }
    }

    public float ResizeIncrement
    {
        get
        {
            var value = GetValue<float>(ResizeIncrementProperty);
            Log.Debug("[ResizeGrip] ResizeIncrement getter returning {ResizeIncrement}", value);
            return value;
        }
        set
        {
            Log.Debug("[ResizeGrip] ResizeIncrement setter called with {ResizeIncrement}", value);
            SetValue(ResizeIncrementProperty, value);
        }
    }

    public float GripSize
    {
        get
        {
            var value = GetValue<float>(GripSizeProperty);
            Log.Debug("[ResizeGrip] GripSize getter returning {GripSize}", value);
            return value;
        }
        set
        {
            Log.Debug("[ResizeGrip] GripSize setter called with {GripSize}", value);
            SetValue(GripSizeProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[ResizeGrip] Background getter returning {Background}", value);
            return value;
        }
        set
        {
            Log.Debug("[ResizeGrip] Background setter called with {Background}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[ResizeGrip] Foreground getter returning {Foreground}", value);
            return value;
        }
        set
        {
            Log.Debug("[ResizeGrip] Foreground setter called with {Foreground}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new bool IsMouseOver
    {
        get
        {
            var value = GetValue<bool>(IsMouseOverProperty);
            Log.Debug("[ResizeGrip] IsMouseOver getter returning {IsMouseOver}", value);
            return value;
        }
        private set
        {
            Log.Debug("[ResizeGrip] IsMouseOver setter called with {IsMouseOver}", value);
            SetValue(IsMouseOverProperty, value);
        }
    }

    public bool IsDragging
    {
        get
        {
            var value = GetValue<bool>(IsDraggingProperty);
            Log.Debug("[ResizeGrip] IsDragging getter returning {IsDragging}", value);
            return value;
        }
        private set
        {
            Log.Debug("[ResizeGrip] IsDragging setter called with {IsDragging}", value);
            SetValue(IsDraggingProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[ResizeGrip] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[ResizeGrip] MeasureOverride base.MeasureOverride returned desired={Desired}", desired);
        var size = GripSize;
        Log.Debug("[ResizeGrip] MeasureOverride GripSize={GripSize}", size);
        desired.X = MathF.Max(desired.X, size);
        desired.Y = MathF.Max(desired.Y, size);
        Log.Debug("[ResizeGrip] MeasureOverride returning desired={Desired}", desired);
        return desired;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[ResizeGrip] OnRender entered with spriteBatch={SpriteBatch}", spriteBatch);
        var slot = LayoutSlot;
        Log.Debug("[ResizeGrip] OnRender LayoutSlot={LayoutSlot}, IsDragging={IsDragging}, IsMouseOver={IsMouseOver}", slot, IsDragging, IsMouseOver);
        var background = IsDragging
            ? Blend(Background, Color.White, 0.16f)
            : IsMouseOver ? Blend(Background, Color.White, 0.08f) : Background;
        Log.Debug("[ResizeGrip] OnRender computed background={Background}", background);
        UiDrawing.DrawFilledRect(spriteBatch, slot, background, Opacity);

        var dotColor = IsDragging
            ? Blend(Foreground, Color.White, 0.2f)
            : IsMouseOver ? Blend(Foreground, Color.White, 0.1f) : Foreground;
        Log.Debug("[ResizeGrip] OnRender computed dotColor={DotColor}", dotColor);

        var inset = 3f;
        var step = 4f;
        Log.Debug("[ResizeGrip] OnRender drawing grip dots with inset={Inset}, step={Step}", inset, step);
        for (var row = 0; row < 3; row++)
        {
            Log.Debug("[ResizeGrip] OnRender row loop row={Row}", row);
            for (var col = 0; col <= row; col++)
            {
                var x = slot.X + slot.Width - inset - (col * step) - 2f;
                var y = slot.Y + slot.Height - inset - ((2 - row) * step) - 2f;
                Log.Debug("[ResizeGrip] OnRender drawing dot at col={Col}, x={X}, y={Y}", col, x, y);
                UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(x, y, 2f, 2f), dotColor, Opacity);
            }
        }
        Log.Debug("[ResizeGrip] OnRender completed");
    }

    private FrameworkElement? ResolveTarget()
    {
        Log.Debug("[ResizeGrip] ResolveTarget entered");
        if (Target != null)
        {
            Log.Debug("[ResizeGrip] ResolveTarget early return: Target is set Target={Target}", Target);
            return Target;
        }

        Log.Debug("[ResizeGrip] ResolveTarget Target is null, traversing parent hierarchy");
        for (var current = VisualParent ?? LogicalParent; current != null; current = current.VisualParent ?? current.LogicalParent)
        {
            Log.Debug("[ResizeGrip] ResolveTarget traversing current={Current}", current);
            if (current is Popup popup)
            {
                Log.Debug("[ResizeGrip] ResolveTarget found Popup, returning popup={Popup}", popup);
                return popup;
            }
        }

        Log.Debug("[ResizeGrip] ResolveTarget returning null (no Popup found)");
        return null;
    }

    private static void ApplyResize(FrameworkElement target, float width, float height)
    {
        Log.Debug("[ResizeGrip] ApplyResize entered with target={Target}, width={Width}, height={Height}", target, width, height);
        var clampedWidth = Clamp(width, target.MinWidth, target.MaxWidth);
        var clampedHeight = Clamp(height, target.MinHeight, target.MaxHeight);
        Log.Debug("[ResizeGrip] ApplyResize clamped values: clampedWidth={ClampedWidth}, clampedHeight={ClampedHeight}", clampedWidth, clampedHeight);
        target.Width = MathF.Max(0f, clampedWidth);
        target.Height = MathF.Max(0f, clampedHeight);
        Log.Debug("[ResizeGrip] ApplyResize completed with target.Width={Width}, target.Height={Height}", target.Width, target.Height);
    }

    private void EndDrag(bool releaseCapture)
    {
        Log.Debug("[ResizeGrip] EndDrag entered with releaseCapture={ReleaseCapture}", releaseCapture);
        IsDragging = false;
        Log.Debug("[ResizeGrip] EndDrag IsDragging set to false");
        _ = releaseCapture;
        Log.Debug("[ResizeGrip] EndDrag completed");
    }

    private static float ResolveCurrentDimension(float explicitSize, float actual, float desired)
    {
        Log.Debug("[ResizeGrip] ResolveCurrentDimension entered with explicitSize={ExplicitSize}, actual={Actual}, desired={Desired}", explicitSize, actual, desired);
        if (!float.IsNaN(explicitSize) && explicitSize > 0f)
        {
            Log.Debug("[ResizeGrip] ResolveCurrentDimension returning explicitSize={ExplicitSize}", explicitSize);
            return explicitSize;
        }

        Log.Debug("[ResizeGrip] ResolveCurrentDimension explicitSize is NaN or <= 0, checking actual");
        if (actual > 0f)
        {
            Log.Debug("[ResizeGrip] ResolveCurrentDimension returning actual={Actual}", actual);
            return actual;
        }

        Log.Debug("[ResizeGrip] ResolveCurrentDimension actual <= 0, returning MathF.Max(0f, desired)={Result}", MathF.Max(0f, desired));
        return MathF.Max(0f, desired);
    }

    private static float Snap(float value, float increment)
    {
        Log.Debug("[ResizeGrip] Snap entered with value={Value}, increment={Increment}", value, increment);
        if (increment <= 0f)
        {
            Log.Debug("[ResizeGrip] Snap early return: increment <= 0, returning value={Value}", value);
            return value;
        }

        var result = MathF.Round(value / increment) * increment;
        Log.Debug("[ResizeGrip] Snap returning result={Result}", result);
        return result;
    }

    private static float Clamp(float value, float min, float max)
    {
        Log.Debug("[ResizeGrip] Clamp entered with value={Value}, min={Min}, max={Max}", value, min, max);
        if (value < min)
        {
            Log.Debug("[ResizeGrip] Clamp value < min, returning min={Min}", min);
            return min;
        }

        if (value > max)
        {
            Log.Debug("[ResizeGrip] Clamp value > max, returning max={Max}", max);
            return max;
        }

        Log.Debug("[ResizeGrip] Clamp returning value={Value}", value);
        return value;
    }

    private static Color Blend(Color from, Color to, float amount)
    {
        Log.Debug("[ResizeGrip] Blend entered with from={From}, to={To}, amount={Amount}", from, to, amount);
        var clamped = MathHelper.Clamp(amount, 0f, 1f);
        Log.Debug("[ResizeGrip] Blend clamped amount={Clamped}", clamped);
        var result = new Color(
            (byte)(from.R + ((to.R - from.R) * clamped)),
            (byte)(from.G + ((to.G - from.G) * clamped)),
            (byte)(from.B + ((to.B - from.B) * clamped)),
            (byte)(from.A + ((to.A - from.A) * clamped)));
        Log.Debug("[ResizeGrip] Blend returning result={Result}", result);
        return result;
    }
}
