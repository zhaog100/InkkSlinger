using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class CheckBox : ToggleButton
{
    private static readonly Lazy<Style> DefaultCheckBoxStyle = new(BuildDefaultCheckBoxStyle);
    private static readonly Serilog.ILogger Log = Logger.GetFor<CheckBox>();

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[CheckBox] MeasureOverride entry: availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[CheckBox] MeasureOverride base result: desired={Desired}", desired);

        if (HasTemplateRoot)
        {
            Log.Debug("[CheckBox] MeasureOverride early exit: HasTemplateRoot=true, returning desired={Desired}", desired);
            return desired;
        }

        var glyphSize = GetGlyphSize();
        Log.Debug("[CheckBox] MeasureOverride glyphSize={GlyphSize}", glyphSize);

        var textSize = MeasureText(availableSize.X, glyphSize);
        Log.Debug("[CheckBox] MeasureOverride textSize={TextSize}", textSize);

        var padding = Padding;
        Log.Debug("[CheckBox] MeasureOverride padding={Padding}", padding);

        var width = padding.Horizontal + glyphSize + (textSize.X > 0f ? GetGlyphSpacing() + textSize.X : 0f);
        var height = padding.Vertical + MathF.Max(glyphSize, textSize.Y);

        Log.Debug("[CheckBox] MeasureOverride calculated dimensions: width={Width}, height={Height}", width, height);

        desired.X = MathF.Max(desired.X, width);
        desired.Y = MathF.Max(desired.Y, height);

        Log.Debug("[CheckBox] MeasureOverride exit: returning desired={Desired}", desired);
        return desired;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[CheckBox] OnRender entry: HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot);

        base.OnRender(spriteBatch);

        if (HasTemplateRoot)
        {
            Log.Debug("[CheckBox] OnRender early exit: HasTemplateRoot=true");
            return;
        }

        var slot = LayoutSlot;
        var opacity = Opacity;
        Log.Debug("[CheckBox] OnRender slot={Slot}, opacity={Opacity}", slot, opacity);

        var padding = Padding;
        var glyphSize = GetGlyphSize();
        Log.Debug("[CheckBox] OnRender padding={Padding}, glyphSize={GlyphSize}", padding, glyphSize);

        var glyphX = slot.X + padding.Left;
        var glyphY = slot.Y + ((slot.Height - glyphSize) / 2f);
        var glyphRect = new LayoutRect(glyphX, glyphY, glyphSize, glyphSize);
        Log.Debug("[CheckBox] OnRender glyphRect={GlyphRect}", glyphRect);

        var borderColor = IsEnabled ? BorderBrush : new Color(112, 112, 112);
        var fillColor = IsEnabled ? Background : new Color(56, 56, 56);
        var checkColor = IsEnabled ? Foreground : new Color(170, 170, 170);
        Log.Debug("[CheckBox] OnRender colors: borderColor={BorderColor}, fillColor={FillColor}, checkColor={CheckColor}", borderColor, fillColor, checkColor);

        UiDrawing.DrawFilledRect(spriteBatch, glyphRect, fillColor, opacity);
        UiDrawing.DrawRectStroke(spriteBatch, glyphRect, 1f, borderColor, opacity);

        if (IsChecked == true)
        {
            Log.Debug("[CheckBox] OnRender rendering checked state: IsChecked={IsChecked}", IsChecked);
            var inset = MathF.Max(2f, glyphSize * 0.25f);
            var innerRect = new LayoutRect(
                glyphRect.X + inset,
                glyphRect.Y + inset,
                MathF.Max(0f, glyphRect.Width - (inset * 2f)),
                MathF.Max(0f, glyphRect.Height - (inset * 2f)));
            Log.Debug("[CheckBox] OnRender checked innerRect={InnerRect}, inset={Inset}", innerRect, inset);
            UiDrawing.DrawFilledRect(spriteBatch, innerRect, checkColor, opacity);
        }
        else if (IsChecked == null)
        {
            Log.Debug("[CheckBox] OnRender rendering indeterminate state: IsChecked={IsChecked}", IsChecked);
            var insetY = MathF.Max(2f, glyphSize * 0.4f);
            var insetX = MathF.Max(2f, glyphSize * 0.22f);
            var lineRect = new LayoutRect(
                glyphRect.X + insetX,
                glyphRect.Y + insetY,
                MathF.Max(0f, glyphRect.Width - (insetX * 2f)),
                MathF.Max(1f, glyphRect.Height - (insetY * 2f)));
            Log.Debug("[CheckBox] OnRender indeterminate lineRect={LineRect}, insetX={InsetX}, insetY={InsetY}", lineRect, insetX, insetY);
            UiDrawing.DrawFilledRect(spriteBatch, lineRect, checkColor, opacity);
        }
        else
        {
            Log.Debug("[CheckBox] OnRender rendering unchecked state: IsChecked={IsChecked}", IsChecked);
        }

        DrawText(spriteBatch, slot, glyphSize);
        Log.Debug("[CheckBox] OnRender exit");
    }

    protected override Style? GetFallbackStyle()
    {
        Log.Debug("[CheckBox] GetFallbackStyle entry");
        var result = DefaultCheckBoxStyle.Value;
        Log.Information("[CheckBox] GetFallbackStyle returning default style");
        return result;
    }

    protected virtual float GetGlyphSize()
    {
        Log.Debug("[CheckBox] GetGlyphSize returning {GlyphSize}", 14f);
        return 14f;
    }

    protected virtual float GetGlyphSpacing()
    {
        Log.Debug("[CheckBox] GetGlyphSpacing returning {GlyphSpacing}", 8f);
        return 8f;
    }

    private Vector2 MeasureText(float availableWidth, float glyphSize)
    {
        Log.Debug("[CheckBox] MeasureText entry: availableWidth={AvailableWidth}, glyphSize={GlyphSize}", availableWidth, glyphSize);

        var text = GetDisplayContentText();
        Log.Debug("[CheckBox] MeasureText text={Text}", text);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[CheckBox] MeasureText early exit: text is null or empty, returning Vector2.Zero");
            return Vector2.Zero;
        }

        var maxTextWidth = MathF.Max(0f, availableWidth - Padding.Horizontal - glyphSize - GetGlyphSpacing());
        Log.Debug("[CheckBox] MeasureText maxTextWidth={MaxTextWidth}", maxTextWidth);

        var textAvailableWidth = TextWrapping == TextWrapping.NoWrap
            ? float.PositiveInfinity
            : maxTextWidth;
        Log.Debug("[CheckBox] MeasureText textAvailableWidth={TextAvailableWidth}, TextWrapping={TextWrapping}", textAvailableWidth, TextWrapping);

        var result = TextLayout.LayoutForElement(text, this, FontSize, textAvailableWidth, TextWrapping).Size;
        Log.Debug("[CheckBox] MeasureText exit: result={Result}", result);
        return result;
    }

    private void DrawText(SpriteBatch spriteBatch, LayoutRect slot, float glyphSize)
    {
        Log.Debug("[CheckBox] DrawText entry: slot={Slot}, glyphSize={GlyphSize}", slot, glyphSize);

        var text = GetDisplayContentText();
        Log.Debug("[CheckBox] DrawText text={Text}", text);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[CheckBox] DrawText early exit: text is null or empty");
            return;
        }

        var padding = Padding;
        var left = slot.X + padding.Left + glyphSize + GetGlyphSpacing();
        var right = slot.X + slot.Width - padding.Right;
        var top = slot.Y + padding.Top;
        var bottom = slot.Y + slot.Height - padding.Bottom;
        Log.Debug("[CheckBox] DrawText text bounds: left={Left}, right={Right}, top={Top}, bottom={Bottom}", left, right, top, bottom);

        var maxTextWidth = MathF.Max(0f, right - left);
        var maxTextHeight = MathF.Max(0f, bottom - top);
        Log.Debug("[CheckBox] DrawText maxTextWidth={MaxTextWidth}, maxTextHeight={MaxTextHeight}", maxTextWidth, maxTextHeight);

        if (maxTextWidth <= 0f || maxTextHeight <= 0f)
        {
            Log.Debug("[CheckBox] DrawText early exit: maxTextWidth={MaxTextWidth} or maxTextHeight={MaxTextHeight} is zero/negative", maxTextWidth, maxTextHeight);
            return;
        }

        var textAvailableWidth = TextWrapping == TextWrapping.NoWrap
            ? float.PositiveInfinity
            : maxTextWidth;
        Log.Debug("[CheckBox] DrawText textAvailableWidth={TextAvailableWidth}, TextWrapping={TextWrapping}", textAvailableWidth, TextWrapping);

        var layout = TextLayout.LayoutForElement(text, this, FontSize, textAvailableWidth, TextWrapping);
        Log.Debug("[CheckBox] DrawText layout computed: lineCount={LineCount}", layout.Lines.Count);

        var textY = top + ((maxTextHeight - layout.Size.Y) / 2f);
        var foreground = (IsEnabled ? Foreground : new Color(170, 170, 170)) * Opacity;
        var lineSpacing = UiTextRenderer.GetLineHeight(this, FontSize);
        Log.Debug("[CheckBox] DrawText textY={TextY}, foreground={Foreground}, lineSpacing={LineSpacing}", textY, foreground, lineSpacing);

        for (var i = 0; i < layout.Lines.Count; i++)
        {
            Log.Debug("[CheckBox] DrawText processing line index={LineIndex}, totalLines={TotalLines}", i, layout.Lines.Count);

            var line = layout.Lines[i];
            if (line.Length == 0)
            {
                Log.Debug("[CheckBox] DrawText skipping empty line at index={LineIndex}", i);
                continue;
            }

            var linePosition = new Vector2(left, textY + (i * lineSpacing));
            Log.Debug("[CheckBox] DrawText rendering line index={LineIndex}: line={Line}, linePosition={LinePosition}", i, line, linePosition);
            UiTextRenderer.DrawString(spriteBatch, this, line, linePosition, foreground, FontSize, opaqueBackground: true);
        }

        Log.Debug("[CheckBox] DrawText exit");
    }

    private static Style BuildDefaultCheckBoxStyle()
    {
        Log.Debug("[CheckBox] BuildDefaultCheckBoxStyle entry");
        var style = new Style(typeof(CheckBox));
        Log.Debug("[CheckBox] BuildDefaultCheckBoxStyle created style for CheckBox type");

        style.Setters.Add(new Setter(BackgroundProperty, new Color(36, 36, 36)));
        style.Setters.Add(new Setter(BorderBrushProperty, new Color(186, 186, 186)));
        style.Setters.Add(new Setter(ForegroundProperty, Color.White));
        Log.Debug("[CheckBox] BuildDefaultCheckBoxStyle added color setters");

        var hoverTrigger = new Trigger(IsMouseOverProperty, true);
        hoverTrigger.Setters.Add(new Setter(BorderBrushProperty, new Color(220, 220, 220)));
        Log.Debug("[CheckBox] BuildDefaultCheckBoxStyle added hover trigger: IsMouseOver=true");

        var disabledTrigger = new Trigger(IsEnabledProperty, false);
        disabledTrigger.Setters.Add(new Setter(BorderBrushProperty, new Color(112, 112, 112)));
        disabledTrigger.Setters.Add(new Setter(ForegroundProperty, new Color(170, 170, 170)));
        Log.Debug("[CheckBox] BuildDefaultCheckBoxStyle added disabled trigger: IsEnabled=false");

        style.Triggers.Add(hoverTrigger);
        style.Triggers.Add(disabledTrigger);
        Log.Debug("[CheckBox] BuildDefaultCheckBoxStyle added triggers to style, totalTriggers={TriggerCount}", style.Triggers.Count);

        Log.Information("[CheckBox] BuildDefaultCheckBoxStyle exit: returning constructed Style");
        return style;
    }
}