using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class CalendarDayButton : Button
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CalendarDayButton>();

    public static readonly DependencyProperty DayTextProperty =
        DependencyProperty.Register(
            nameof(DayText),
            typeof(string),
            typeof(CalendarDayButton),
            new FrameworkPropertyMetadata(
                string.Empty,
                FrameworkPropertyMetadataOptions.AffectsRender));

    public string DayText
    {
        get => GetValue<string>(DayTextProperty) ?? string.Empty;
        set => SetValue(DayTextProperty, value);
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[CalendarDayButton] OnRender entry - HasTemplateRoot={HasTemplateRoot}, HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot, HasTemplateRoot);

        if (HasTemplateRoot)
        {
            Log.Debug("[CalendarDayButton] OnRender - using template visual tree");
            DrawTemplateVisualTree(spriteBatch);
        }
        else
        {
            Log.Debug("[CalendarDayButton] OnRender - falling back to base rendering");
            base.OnRender(spriteBatch);
        }

        if (string.IsNullOrEmpty(DayText))
        {
            Log.Debug("[CalendarDayButton] OnRender early exit - DayText is null or empty");
            return;
        }

        Log.Debug("[CalendarDayButton] OnRender - rendering DayText={DayText}", DayText);

        var slot = LayoutSlot;
        var padding = Padding;
        var left = slot.X + padding.Left + BorderThickness;
        var right = slot.X + slot.Width - padding.Right - BorderThickness;
        var top = slot.Y + padding.Top + BorderThickness;
        var bottom = slot.Y + slot.Height - padding.Bottom - BorderThickness;
        var maxTextWidth = MathF.Max(0f, right - left);
        var maxTextHeight = MathF.Max(0f, bottom - top);

        Log.Debug("[CalendarDayButton] OnRender - layout computed: maxTextWidth={MaxTextWidth}, maxTextHeight={MaxTextHeight}", maxTextWidth, maxTextHeight);

        if (maxTextWidth <= 0f || maxTextHeight <= 0f)
        {
            Log.Debug("[CalendarDayButton] OnRender early exit - text area has zero dimensions maxTextWidth={MaxTextWidth}, maxTextHeight={MaxTextHeight}", maxTextWidth, maxTextHeight);
            return;
        }

        var textWidth = UiTextRenderer.MeasureWidth(this, DayText, FontSize);
        var lineHeight = UiTextRenderer.GetLineHeight(this, FontSize);
        var position = new Vector2(
            left + ((maxTextWidth - textWidth) / 2f),
            top + ((maxTextHeight - lineHeight) / 2f));

        Log.Debug("[CalendarDayButton] OnRender - text dimensions: textWidth={TextWidth}, lineHeight={LineHeight}, position={Position}", textWidth, lineHeight, position);

        UiTextRenderer.DrawString(spriteBatch, this, DayText, position, Foreground * Opacity, FontSize, opaqueBackground: true);

        Log.Debug("[CalendarDayButton] OnRender exit");
    }

    protected override bool ShouldAutoDrawVisualChildren => !HasTemplateRoot;

    internal override IEnumerable<UIElement> GetRetainedRenderChildren()
    {
        Log.Debug("[CalendarDayButton] GetRetainedRenderChildren entry - HasTemplateRoot={HasTemplateRoot}", HasTemplateRoot);

        if (HasTemplateRoot)
        {
            Log.Debug("[CalendarDayButton] GetRetainedRenderChildren early exit - has template root, no children to retain");
            yield break;
        }

        var childCount = 0;
        foreach (var child in base.GetRetainedRenderChildren())
        {
            childCount++;
            Log.Debug("[CalendarDayButton] GetRetainedRenderChildren - yielding child {ChildIndex}", childCount);
            yield return child;
        }

        Log.Debug("[CalendarDayButton] GetRetainedRenderChildren exit - yielded {TotalChildren} children", childCount);
    }

    private void DrawTemplateVisualTree(SpriteBatch spriteBatch)
    {
        Log.Debug("[CalendarDayButton] DrawTemplateVisualTree entry");

        var childIndex = 0;
        foreach (var child in base.GetVisualChildren())
        {
            childIndex++;
            Log.Debug("[CalendarDayButton] DrawTemplateVisualTree - drawing child {ChildIndex}", childIndex);
            child.Draw(spriteBatch);
        }

        Log.Debug("[CalendarDayButton] DrawTemplateVisualTree exit - drew {ChildCount} children", childIndex);
    }
}
