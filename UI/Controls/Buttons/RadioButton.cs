using System;
using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

public class RadioButton : ToggleButton
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<RadioButton>();

    private static readonly Lazy<Style> DefaultRadioButtonStyle = new(BuildDefaultRadioButtonStyle);

    public static readonly DependencyProperty GroupNameProperty =
        DependencyProperty.Register(
            nameof(GroupName),
            typeof(string),
            typeof(RadioButton),
            new FrameworkPropertyMetadata(string.Empty));

    public string GroupName
    {
        get => GetValue<string>(GroupNameProperty) ?? string.Empty;
        set
        {
            Log.Debug("[RadioButton] GroupName set to value={Value}", value);
            SetValue(GroupNameProperty, value);
        }
    }

    protected override void OnToggle()
    {
        Log.Debug("[RadioButton] OnToggle entered, IsChecked={IsChecked}", IsChecked);
        if (IsChecked != true)
        {
            Log.Debug("[RadioButton] OnToggle setting IsChecked=true");
            IsChecked = true;
        }
        Log.Debug("[RadioButton] OnToggle exited");
    }

    protected override void OnIsCheckedChanged(bool? isChecked)
    {
        Log.Debug("[RadioButton] OnIsCheckedChanged entered with isChecked={IsChecked}", isChecked);
        base.OnIsCheckedChanged(isChecked);

        if (isChecked != true)
        {
            Log.Debug("[RadioButton] OnIsCheckedChanged early exit, isChecked != true");
            return;
        }

        foreach (var peer in EnumerateGroupPeers())
        {
            if (!ReferenceEquals(peer, this) && peer.IsChecked == true)
            {
                Log.Debug("[RadioButton] OnIsCheckedChanged unchecking peer, peer={Peer}", peer);
                peer.IsChecked = false;
            }
        }
        Log.Debug("[RadioButton] OnIsCheckedChanged exited");
    }

    protected override Vector2 MeasureOverride(Vector2 availableSize)
    {
        Log.Debug("[RadioButton] MeasureOverride entered with availableSize={AvailableSize}", availableSize);
        var desired = base.MeasureOverride(availableSize);
        Log.Debug("[RadioButton] MeasureOverride base measure result={Desired}", desired);

        if (HasTemplateRoot)
        {
            Log.Debug("[RadioButton] MeasureOverride early exit, HasTemplateRoot=true, returning {Desired}", desired);
            return desired;
        }

        var glyphSize = GetGlyphSize();
        var textSize = MeasureText(availableSize.X, glyphSize);
        var padding = Padding;

        var width = padding.Horizontal + glyphSize + (textSize.X > 0f ? GetGlyphSpacing() + textSize.X : 0f);
        var height = padding.Vertical + MathF.Max(glyphSize, textSize.Y);

        desired.X = MathF.Max(desired.X, width);
        desired.Y = MathF.Max(desired.Y, height);
        Log.Debug("[RadioButton] MeasureOverride exiting with desired={Desired}", desired);
        return desired;
    }

    protected override void OnRender(SpriteBatch spriteBatch)
    {
        Log.Debug("[RadioButton] OnRender entered");
        base.OnRender(spriteBatch);
        if (HasTemplateRoot)
        {
            Log.Debug("[RadioButton] OnRender early exit, HasTemplateRoot=true");
            return;
        }

        var slot = LayoutSlot;
        var opacity = Opacity;

        var padding = Padding;
        var glyphSize = GetGlyphSize();
        var radius = glyphSize / 2f;
        var center = new Vector2(
            slot.X + padding.Left + radius,
            slot.Y + (slot.Height / 2f));

        var borderColor = IsEnabled ? BorderBrush : new Color(112, 112, 112);
        var fillColor = IsEnabled ? Background : new Color(56, 56, 56);
        var dotColor = IsEnabled ? Foreground : new Color(170, 170, 170);

        UiDrawing.DrawFilledCircle(spriteBatch, center, radius, fillColor, opacity);
        UiDrawing.DrawCircleStroke(spriteBatch, center, radius, 1f, borderColor, opacity);

        if (IsChecked == true)
        {
            Log.Debug("[RadioButton] OnRender drawing checked dot at center={Center}, radius={Radius}", center, MathF.Max(2f, radius * 0.45f));
            UiDrawing.DrawFilledCircle(spriteBatch, center, MathF.Max(2f, radius * 0.45f), dotColor, opacity);
        }

        DrawText(spriteBatch, slot, glyphSize);
        Log.Debug("[RadioButton] OnRender exited");
    }

    protected override Style? GetFallbackStyle()
    {
        Log.Debug("[RadioButton] GetFallbackStyle entered");
        var result = DefaultRadioButtonStyle.Value;
        Log.Debug("[RadioButton] GetFallbackStyle exited with result={Result}", result != null);
        return result;
    }

    private IEnumerable<RadioButton> EnumerateGroupPeers()
    {
        Log.Debug("[RadioButton] EnumerateGroupPeers entered");
        var groupName = GroupName;
        Log.Debug("[RadioButton] EnumerateGroupPeers groupName={GroupName}, isNullOrWhiteSpace={IsNullOrWhiteSpace}",
            string.IsNullOrWhiteSpace(groupName) ? "<null/empty>" : groupName,
            string.IsNullOrWhiteSpace(groupName));

        if (!string.IsNullOrWhiteSpace(groupName))
        {
            var root = GetTreeRoot();
            Log.Debug("[RadioButton] EnumerateGroupPeers root={Root}", root != null);

            if (root == null)
            {
                Log.Debug("[RadioButton] EnumerateGroupPeers early exit, root is null");
                yield break;
            }

            var pending = new Stack<UIElement>();
            var visited = new HashSet<UIElement>();
            pending.Push(root);
            Log.Debug("[RadioButton] EnumerateGroupPeers starting traversal with root");

            while (pending.Count > 0)
            {
                var current = pending.Pop();
                Log.Debug("[RadioButton] EnumerateGroupPeers loop iteration, pending.Count={Count}, current={Current}", pending.Count, current);

                if (!visited.Add(current))
                {
                    Log.Debug("[RadioButton] EnumerateGroupPeers skipping already visited element");
                    continue;
                }

                if (current is RadioButton radio &&
                    string.Equals(radio.GroupName, groupName, StringComparison.Ordinal))
                {
                    Log.Debug("[RadioButton] EnumerateGroupPeers yielding peer radio={Radio}, groupName={GroupName}", radio, groupName);
                    yield return radio;
                }

                foreach (var child in current.GetVisualChildren())
                {
                    pending.Push(child);
                }

                foreach (var child in current.GetLogicalChildren())
                {
                    pending.Push(child);
                }
            }

            Log.Debug("[RadioButton] EnumerateGroupPeers traversal complete, yielding break");
            yield break;
        }

        var parent = LogicalParent ?? VisualParent;
        Log.Debug("[RadioButton] EnumerateGroupPeers using parent peers, parent={Parent}", parent);

        if (parent == null)
        {
            Log.Debug("[RadioButton] EnumerateGroupPeers yielding this as sole peer");
            yield return this;
            yield break;
        }

        foreach (var child in parent.GetLogicalChildren())
        {
            if (child is RadioButton radio)
            {
                Log.Debug("[RadioButton] EnumerateGroupPeers yielding parent peer radio={Radio}", radio);
                yield return radio;
            }
        }
        Log.Debug("[RadioButton] EnumerateGroupPeers exited");
    }

    private UIElement? GetTreeRoot()
    {
        Log.Debug("[RadioButton] GetTreeRoot entered");
        UIElement? root = this;
        var iterations = 0;
        while (root?.VisualParent != null)
        {
            iterations++;
            root = root.VisualParent;
            Log.Debug("[RadioButton] GetTreeRoot iteration {Iteration}, root={Root}", iterations, root);
        }

        Log.Debug("[RadioButton] GetTreeRoot exited with root={Root}, iterations={Iterations}", root, iterations);
        return root;
    }

    private static Style BuildDefaultRadioButtonStyle()
    {
        Log.Debug("[RadioButton] BuildDefaultRadioButtonStyle entered");
        var style = new Style(typeof(RadioButton));

        style.Setters.Add(new Setter(BackgroundProperty, new Color(36, 36, 36)));
        style.Setters.Add(new Setter(BorderBrushProperty, new Color(186, 186, 186)));
        style.Setters.Add(new Setter(ForegroundProperty, Color.White));

        var hoverTrigger = new Trigger(IsMouseOverProperty, true);
        hoverTrigger.Setters.Add(new Setter(BorderBrushProperty, new Color(220, 220, 220)));

        var disabledTrigger = new Trigger(IsEnabledProperty, false);
        disabledTrigger.Setters.Add(new Setter(BorderBrushProperty, new Color(112, 112, 112)));
        disabledTrigger.Setters.Add(new Setter(ForegroundProperty, new Color(170, 170, 170)));

        style.Triggers.Add(hoverTrigger);
        style.Triggers.Add(disabledTrigger);

        Log.Debug("[RadioButton] BuildDefaultRadioButtonStyle exited");
        return style;
    }

    private float GetGlyphSize() => 14f;

    private float GetGlyphSpacing() => 8f;

    private Vector2 MeasureText(float availableWidth, float glyphSize)
    {
        Log.Debug("[RadioButton] MeasureText entered with availableWidth={AvailableWidth}, glyphSize={GlyphSize}", availableWidth, glyphSize);
        var text = GetDisplayContentText();
        Log.Debug("[RadioButton] MeasureText text={Text}", string.IsNullOrEmpty(text) ? "<null/empty>" : text);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[RadioButton] MeasureText early exit, text is null or empty");
            return Vector2.Zero;
        }

        var maxTextWidth = MathF.Max(0f, availableWidth - Padding.Horizontal - glyphSize - GetGlyphSpacing());
        var textAvailableWidth = TextWrapping == TextWrapping.NoWrap
            ? float.PositiveInfinity
            : maxTextWidth;
        Log.Debug("[RadioButton] MeasureText textAvailableWidth={TextAvailableWidth}, TextWrapping={TextWrapping}", textAvailableWidth, TextWrapping);

        var result = TextLayout.LayoutForElement(text, this, FontSize, textAvailableWidth, TextWrapping).Size;
        Log.Debug("[RadioButton] MeasureText exiting with result={Result}", result);
        return result;
    }

    private void DrawText(SpriteBatch spriteBatch, LayoutRect slot, float glyphSize)
    {
        Log.Debug("[RadioButton] DrawText entered with slot={Slot}, glyphSize={GlyphSize}", slot, glyphSize);
        var text = GetDisplayContentText();
        Log.Debug("[RadioButton] DrawText text={Text}", string.IsNullOrEmpty(text) ? "<null/empty>" : text);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[RadioButton] DrawText early exit, text is null or empty");
            return;
        }

        var padding = Padding;
        var left = slot.X + padding.Left + glyphSize + GetGlyphSpacing();
        var right = slot.X + slot.Width - padding.Right;
        var top = slot.Y + padding.Top;
        var bottom = slot.Y + slot.Height - padding.Bottom;

        var maxTextWidth = MathF.Max(0f, right - left);
        var maxTextHeight = MathF.Max(0f, bottom - top);
        Log.Debug("[RadioButton] DrawText maxTextWidth={MaxTextWidth}, maxTextHeight={MaxTextHeight}", maxTextWidth, maxTextHeight);

        if (maxTextWidth <= 0f || maxTextHeight <= 0f)
        {
            Log.Debug("[RadioButton] DrawText early exit, maxTextWidth <= 0 or maxTextHeight <= 0");
            return;
        }

        var textAvailableWidth = TextWrapping == TextWrapping.NoWrap
            ? float.PositiveInfinity
            : maxTextWidth;
        var layout = TextLayout.LayoutForElement(text, this, FontSize, textAvailableWidth, TextWrapping);

        var textY = top + ((maxTextHeight - layout.Size.Y) / 2f);
        var foreground = (IsEnabled ? Foreground : new Color(170, 170, 170)) * Opacity;
        var lineSpacing = UiTextRenderer.GetLineHeight(this, FontSize);
        Log.Debug("[RadioButton] DrawText textY={TextY}, lineCount={LineCount}", textY, layout.Lines.Count);

        for (var i = 0; i < layout.Lines.Count; i++)
        {
            var line = layout.Lines[i];
            Log.Debug("[RadioButton] DrawText processing line {Index}, length={Length}", i, line.Length);

            if (line.Length == 0)
            {
                Log.Debug("[RadioButton] DrawText skipping empty line {Index}", i);
                continue;
            }

            var linePosition = new Vector2(left, textY + (i * lineSpacing));
            UiTextRenderer.DrawString(spriteBatch, this, line, linePosition, foreground, FontSize, opaqueBackground: true);
        }
        Log.Debug("[RadioButton] DrawText exited");
    }
}
