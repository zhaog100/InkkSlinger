using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class DataGridColumnHeader : Button
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DataGridColumnHeader>();

    public new static readonly DependencyProperty BorderThicknessProperty =
        DependencyProperty.Register(
            nameof(BorderThickness),
            typeof(Thickness),
            typeof(DataGridColumnHeader),
            new FrameworkPropertyMetadata(Thickness.Empty, FrameworkPropertyMetadataOptions.AffectsMeasure | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty SortDirectionProperty =
        DependencyProperty.Register(
            nameof(SortDirection),
            typeof(DataGridSortDirection),
            typeof(DataGridColumnHeader),
            new FrameworkPropertyMetadata(DataGridSortDirection.None, FrameworkPropertyMetadataOptions.AffectsRender));

    public new Thickness BorderThickness
    {
        get => GetValue<Thickness>(BorderThicknessProperty);
        set => SetValue(BorderThicknessProperty, value);
    }

    public DataGridSortDirection SortDirection
    {
        get => GetValue<DataGridSortDirection>(SortDirectionProperty);
        set => SetValue(SortDirectionProperty, value);
    }

    internal DataGrid? Owner { get; set; }

    internal int ColumnIndex { get; set; }

    internal void BindState(DataGridColumnState columnState)
    {
        Log.Debug("[DataGridColumnHeader] BindState called with columnState={ColumnState}", columnState);
        ColumnIndex = columnState.DisplayIndex;
        Log.Debug("[DataGridColumnHeader] BindState set ColumnIndex={ColumnIndex}", ColumnIndex);
        Content = columnState.HeaderText;
        Log.Debug("[DataGridColumnHeader] BindState set Content={Content}", Content);
        SortDirection = columnState.SortDirection;
        Log.Debug("[DataGridColumnHeader] BindState set SortDirection={SortDirection}", SortDirection);
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[DataGridColumnHeader] MeasureOverride entry with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[DataGridColumnHeader] MeasureOverride base returned desired={Desired}", desired);
        if (HasTemplateRoot)
        {
            Log.Debug("[DataGridColumnHeader] MeasureOverride early exit - HasTemplateRoot=true, returning desired={Desired}", desired);
            return desired;
        }

        if (Owner != null &&
            float.IsFinite(availableSize.X) &&
            float.IsFinite(availableSize.Y))
        {
            desired.X = System.MathF.Max(desired.X, System.MathF.Max(0f, availableSize.X));
            desired.Y = System.MathF.Max(desired.Y, System.MathF.Max(0f, availableSize.Y));
            Log.Debug("[DataGridColumnHeader] MeasureOverride Owner-branch returning desired={Desired}", desired);
            return desired;
        }

        var padding = Padding;
        Log.Debug("[DataGridColumnHeader] MeasureOverride padding={Padding}", padding);
        var border = BorderThickness;
        Log.Debug("[DataGridColumnHeader] MeasureOverride border={Border}", border);
        var fontSize = ResolveFontSize();
        Log.Debug("[DataGridColumnHeader] MeasureOverride fontSize={FontSize}", fontSize);
        var text = GetDisplayContentText();
        Log.Debug("[DataGridColumnHeader] MeasureOverride text={Text}, IsNullOrEmpty={IsNullOrEmpty}", text, string.IsNullOrEmpty(text));
        var textWidth = string.IsNullOrEmpty(text)
            ? 0f
            : UiTextRenderer.MeasureWidth(this, text, fontSize);
        Log.Debug("[DataGridColumnHeader] MeasureOverride textWidth={TextWidth}", textWidth);
        var glyphWidth = SortDirection == DataGridSortDirection.None
            ? 0f
            : UiTextRenderer.MeasureWidth(this, "^", fontSize) + 6f;
        Log.Debug("[DataGridColumnHeader] MeasureOverride glyphWidth={GlyphWidth}, SortDirection={SortDirection}", glyphWidth, SortDirection);
        var textHeight = UiTextRenderer.GetLineHeight(this, fontSize);
        Log.Debug("[DataGridColumnHeader] MeasureOverride textHeight={TextHeight}", textHeight);

        desired.X = System.MathF.Max(desired.X, textWidth + glyphWidth + padding.Horizontal + border.Horizontal);
        desired.Y = System.MathF.Max(desired.Y, System.MathF.Max(16f, textHeight) + padding.Vertical + border.Vertical);
        Log.Debug("[DataGridColumnHeader] MeasureOverride final desired={Desired}", desired);
        return desired;
    }

    protected override bool TryGetClipRect(out LayoutRect clipRect)
    {
        Log.Debug("[DataGridColumnHeader] TryGetClipRect entry");
        if (Owner != null && Owner.TryGetScrollableHeaderClipRect(ColumnIndex, out clipRect))
        {
            Log.Debug("[DataGridColumnHeader] TryGetClipRect early exit - Owner found, returning true with clipRect={ClipRect}", clipRect);
            return true;
        }

        Log.Debug("[DataGridColumnHeader] TryGetClipRect falling back to base, returning false");
        return base.TryGetClipRect(out clipRect);
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[DataGridColumnHeader] OnRender entry with spriteBatch={SpriteBatch}", spriteBatch);
        if (HasTemplateRoot)
        {
            Log.Debug("[DataGridColumnHeader] OnRender HasTemplateRoot=true, calling base.OnRender then DrawSortGlyph");
            base.OnRender(spriteBatch);
            DrawSortGlyph(spriteBatch);
            Log.Debug("[DataGridColumnHeader] OnRender HasTemplateRoot path complete");
            return;
        }

        Log.Debug("[DataGridColumnHeader] OnRender using direct render path");
        var slot = LayoutSlot;
        Log.Debug("[DataGridColumnHeader] OnRender slot={Slot}", slot);
        UiDrawing.DrawFilledRect(spriteBatch, slot, Background, Opacity);
        Log.Debug("[DataGridColumnHeader] OnRender drew background slot={Slot}, Background={Background}, Opacity={Opacity}", slot, Background, Opacity);

        var border = BorderThickness;
        Log.Debug("[DataGridColumnHeader] OnRender border={Border}", border);
        if (border.Left > 0f)
        {
            Log.Debug("[DataGridColumnHeader] OnRender drawing left border, thickness={LeftThickness}", border.Left);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y, border.Left, slot.Height), BorderBrush, Opacity);
        }

        if (border.Right > 0f)
        {
            Log.Debug("[DataGridColumnHeader] OnRender drawing right border, thickness={RightThickness}", border.Right);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X + slot.Width - border.Right, slot.Y, border.Right, slot.Height), BorderBrush, Opacity);
        }

        if (border.Top > 0f)
        {
            Log.Debug("[DataGridColumnHeader] OnRender drawing top border, thickness={TopThickness}", border.Top);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y, slot.Width, border.Top), BorderBrush, Opacity);
        }

        if (border.Bottom > 0f)
        {
            Log.Debug("[DataGridColumnHeader] OnRender drawing bottom border, thickness={BottomThickness}", border.Bottom);
            UiDrawing.DrawFilledRect(spriteBatch, new LayoutRect(slot.X, slot.Y + slot.Height - border.Bottom, slot.Width, border.Bottom), BorderBrush, Opacity);
        }

        var padding = Padding;
        Log.Debug("[DataGridColumnHeader] OnRender padding={Padding}", padding);
        var fontSize = ResolveFontSize();
        Log.Debug("[DataGridColumnHeader] OnRender fontSize={FontSize}", fontSize);
        var text = GetDisplayContentText();
        Log.Debug("[DataGridColumnHeader] OnRender text={Text}, IsNullOrEmpty={IsNullOrEmpty}", text, string.IsNullOrEmpty(text));
        var glyph = SortDirection == DataGridSortDirection.None
            ? string.Empty
            : (SortDirection == DataGridSortDirection.Ascending ? "^" : "v");
        Log.Debug("[DataGridColumnHeader] OnRender glyph={Glyph}, SortDirection={SortDirection}", glyph, SortDirection);
        var glyphWidth = string.IsNullOrEmpty(glyph)
            ? 0f
            : UiTextRenderer.MeasureWidth(this, glyph, fontSize);
        Log.Debug("[DataGridColumnHeader] OnRender glyphWidth={GlyphWidth}", glyphWidth);

        var textLeft = slot.X + border.Left + padding.Left;
        var textRight = slot.X + slot.Width - border.Right - padding.Right - (glyphWidth > 0f ? glyphWidth + 6f : 0f);
        Log.Debug("[DataGridColumnHeader] OnRender textLeft={TextLeft}, textRight={TextRight}", textLeft, textRight);
        if (!string.IsNullOrEmpty(text) && textRight > textLeft)
        {
            Log.Debug("[DataGridColumnHeader] OnRender rendering text, condition: !IsNullOrEmpty(text) && textRight > textLeft");
            var lineHeight = UiTextRenderer.GetLineHeight(this, fontSize);
            var textY = slot.Y + ((slot.Height - lineHeight) / 2f);
            var textColor = Foreground * Opacity;
            Log.Debug("[DataGridColumnHeader] OnRender textY={TextY}, textColor={TextColor}", textY, textColor);
            DrawHeaderString(spriteBatch, text, new Vector2(textLeft, textY), textColor, fontSize);
        }
        else
        {
            Log.Debug("[DataGridColumnHeader] OnRender skipping text render, condition: IsNullOrEmpty(text)={IsNullOrEmpty} || textRight <= textLeft={TextRightLeqTextLeft}", string.IsNullOrEmpty(text), textRight <= textLeft);
        }

        DrawSortGlyph(spriteBatch);
        Log.Debug("[DataGridColumnHeader] OnRender complete");
    }

    private void DrawSortGlyph(SpriteBatch spriteBatch)
    {
        Log.Debug("[DataGridColumnHeader] DrawSortGlyph entry with spriteBatch={SpriteBatch}", spriteBatch);
        if (SortDirection == DataGridSortDirection.None)
        {
            Log.Debug("[DataGridColumnHeader] DrawSortGlyph early exit - SortDirection=None, nothing to draw");
            return;
        }

        var glyph = SortDirection == DataGridSortDirection.Ascending ? "^" : "v";
        Log.Debug("[DataGridColumnHeader] DrawSortGlyph glyph={Glyph}, SortDirection={SortDirection}", glyph, SortDirection);
        var fontSize = ResolveFontSize();
        Log.Debug("[DataGridColumnHeader] DrawSortGlyph fontSize={FontSize}", fontSize);
        var width = UiTextRenderer.MeasureWidth(this, glyph, fontSize);
        Log.Debug("[DataGridColumnHeader] DrawSortGlyph width={Width}", width);
        var x = LayoutSlot.X + LayoutSlot.Width - BorderThickness.Right - Padding.Right - width;
        var y = LayoutSlot.Y + ((LayoutSlot.Height - UiTextRenderer.GetLineHeight(this, fontSize)) / 2f);
        var color = Foreground * Opacity;
        Log.Debug("[DataGridColumnHeader] DrawSortGlyph position=({X},{Y}), color={Color}", x, y, color);
        DrawHeaderString(spriteBatch, glyph, new Vector2(x, y), color, fontSize);
        Log.Debug("[DataGridColumnHeader] DrawSortGlyph complete");
    }

    private void DrawHeaderString(SpriteBatch spriteBatch, string text, Vector2 position, Color color, float fontSize)
    {
        Log.Debug("[DataGridColumnHeader] DrawHeaderString entry with text={Text}, position={Position}, color={Color}, fontSize={FontSize}", text, position, color, fontSize);
        UiTextRenderer.DrawString(spriteBatch, this, text, position, color, fontSize, opaqueBackground: true);
        Log.Debug("[DataGridColumnHeader] DrawHeaderString complete");
    }

    private float ResolveFontSize()
    {
        Log.Debug("[DataGridColumnHeader] ResolveFontSize entry, FontSize={FontSize}", FontSize);
        var result = System.MathF.Max(8f, FontSize);
        Log.Debug("[DataGridColumnHeader] ResolveFontSize returning {Result}", result);
        return result;
    }
}
