using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class ToolBarOverflowPanel : ToolBarPanel
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ToolBarOverflowPanel>();

    public static readonly DependencyProperty BorderBrushProperty =
        DependencyProperty.Register(
            nameof(BorderBrush),
            typeof(Color),
            typeof(ToolBarOverflowPanel),
            new FrameworkPropertyMetadata(new Color(72, 103, 136), FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(float),
            typeof(ToolBarOverflowPanel),
            new FrameworkPropertyMetadata(
                1f,
                FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsArrange | FrameworkPropertyMetadataOptions.AffectsRender,
                coerceValueCallback: static (_, value) => value is float v && v >= 0f ? v : 0f));

    public ToolBarOverflowPanel()
    {
        Log.Debug("[ToolBarOverflowPanel] Constructor entry");
        Orientation = Orientation.Vertical;
        ItemSpacing = 1f;
        Background = new Color(24, 33, 47);
        Log.Debug("[ToolBarOverflowPanel] Constructor exit - Orientation={Orientation}, ItemSpacing={ItemSpacing}, Background={Background}", Orientation, ItemSpacing, Background);
    }

    public Color BorderBrush
    {
        get
        {
            var value = GetValue<Color>(BorderBrushProperty);
            Log.Debug("[ToolBarOverflowPanel] BorderBrush getter - value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[ToolBarOverflowPanel] BorderBrush setter - value={Value}", value);
            SetValue(BorderBrushProperty, value);
        }
    }

    public float BorderThickness
    {
        get
        {
            var value = GetValue<float>(BorderThicknessProperty);
            Log.Debug("[ToolBarOverflowPanel] BorderThickness getter - value={Value}", value);
            return value;
        }
        set
        {
            Log.Debug("[ToolBarOverflowPanel] BorderThickness setter - value={Value}", value);
            SetValue(BorderThicknessProperty, value);
        }
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[ToolBarOverflowPanel] OnRender entry - spriteBatch={SpriteBatch}, LayoutSlot={LayoutSlot}, Background={Background}, Opacity={Opacity}", spriteBatch, LayoutSlot, Background, Opacity);

        UiDrawing.DrawFilledRect(spriteBatch, LayoutSlot, Background, Opacity);

        if (BorderThickness > 0f)
        {
            Log.Debug("[ToolBarOverflowPanel] OnRender drawing border - BorderThickness={BorderThickness}, BorderBrush={BorderBrush}", BorderThickness, BorderBrush);
            UiDrawing.DrawRectStroke(spriteBatch, LayoutSlot, BorderThickness, BorderBrush, Opacity);
        }
        else
        {
            Log.Debug("[ToolBarOverflowPanel] OnRender skipping border - BorderThickness={BorderThickness}", BorderThickness);
        }

        Log.Debug("[ToolBarOverflowPanel] OnRender exit");
    }
}