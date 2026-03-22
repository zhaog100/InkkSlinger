using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class DataGridRowHeader : Control
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridRowHeader>();

    public static readonly DependencyProperty TextProperty =
        DependencyProperty.Register(
            nameof(Text),
            typeof(string),
            typeof(DataGridRowHeader),
            new FrameworkPropertyMetadata(string.Empty, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty ForegroundProperty =
        DependencyProperty.Register(
            nameof(Foreground),
            typeof(Color),
            typeof(DataGridRowHeader),
            new FrameworkPropertyMetadata(Color.White, FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BackgroundProperty =
        DependencyProperty.Register(
            nameof(Background),
            typeof(Color),
            typeof(DataGridRowHeader),
            new FrameworkPropertyMetadata(new Color(30, 41, 58), FrameworkPropertyMetadataOptions.AffectsRender));

    public new static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(DataGridRowHeader),
            new FrameworkPropertyMetadata(new Color(57, 80, 111), FrameworkPropertyMetadataOptions.AffectsRender));

    public string Text
    {
        get
        {
            var value = GetValue<string>(TextProperty) ?? string.Empty;
            Log.Debug("[DataGridRowHeader] Text getter returning value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DataGridRowHeader] Text setter called with value={Value}", value);
            SetValue(TextProperty, value);
        }
    }

    public new Color Foreground
    {
        get
        {
            var value = GetValue<Color>(ForegroundProperty);
            Log.Debug("[DataGridRowHeader] Foreground getter returning value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DataGridRowHeader] Foreground setter called with value={Value}", value);
            SetValue(ForegroundProperty, value);
        }
    }

    public new Color Background
    {
        get
        {
            var value = GetValue<Color>(BackgroundProperty);
            Log.Debug("[DataGridRowHeader] Background getter returning value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DataGridRowHeader] Background setter called with value={Value}", value);
            SetValue(BackgroundProperty, value);
        }
    }

    public new Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[DataGridRowHeader] BorderBrush getter returning value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[DataGridRowHeader] BorderBrush setter called with value={Value}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[DataGridRowHeader] MeasureOverride entered with availableSize={AvailableSize}", availableSize);

        if (float.IsFinite(availableSize.X) && float.IsFinite(availableSize.Y))
        {
            Log.Debug("[DataGridRowHeader] MeasureOverride both dimensions finite, using availableSize");
            var result = new Vector2(
                System.MathF.Max(0f, availableSize.X),
                System.MathF.Max(0f, availableSize.Y));
            Log.Debug("[DataGridRowHeader] MeasureOverride exiting with result={Result}", result);
            return result;
        }

        Log.Debug("[DataGridRowHeader] MeasureOverride non-finite dimension(s), computing from text");
        var textResult = new Vector2(
            UiTextRenderer.MeasureWidth(this, Text, FontSize) + 10f,
            UiTextRenderer.GetLineHeight(this, FontSize) + 8f);
        Log.Debug("[DataGridRowHeader] MeasureOverride exiting with textResult={Result}", textResult);
        return textResult;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[DataGridRowHeader] OnRender entered with spriteBatch={SpriteBatch}, LayoutSlot={LayoutSlot}, Background={Background}, Opacity={Opacity}", spriteBatch, LayoutSlot, Background, Opacity);

        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);
        Log.Debug("[DataGridRowHeader] OnRender drew filled rect at LayoutSlot={LayoutSlot}", LayoutSlot);

        UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, 1f, BorderBrush, Opacity);
        Log.Debug("[DataGridRowHeader] OnRender drew rect stroke at LayoutSlot={LayoutSlot}", LayoutSlot);

        if (string.IsNullOrWhiteSpace(Text))
        {
            Log.Debug("[DataGridRowHeader] OnRender early exit: Text is null or whitespace");
            return;
        }

        Log.Debug("[DataGridRowHeader] OnRender proceeding to render text, Text={Text}", Text);
        var x = LayoutSlot.X + 4f;
        var y = LayoutSlot.Y + ((LayoutSlot.Height - UiTextRenderer.GetLineHeight(this, FontSize)) / 2f);
        UiTextRenderer.DrawString(spriteBatch, this, Text, new Vector2(x, y), Foreground * Opacity, FontSize, opaqueBackground: true);
        Log.Debug("[DataGridRowHeader] OnRender completed text rendering at position=({X}, {Y})", x, y);
    }
}
