using System;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;
using InkkSlinger.Logging;

namespace InkkSlinger;

internal sealed class DocumentViewerInteractionState
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<DocumentViewerInteractionState>();

    private const double MultiClickWindowMs = 450d;
    private DateTime _lastPointerDownUtc;
    private int _lastPointerDownIndex = -1;
    private int _pointerClickCount;

    public int RegisterPointerDown(int offset)
    {
        Log.Debug("[DocumentViewerInteractionState] RegisterPointerDown called with offset={Offset}", offset);

        var now = DateTime.UtcNow;
        var sameOffset = _lastPointerDownIndex == offset;
        var withinWindow = (now - _lastPointerDownUtc).TotalMilliseconds <= MultiClickWindowMs;

        Log.Debug("[DocumentViewerInteractionState] RegisterPointerDown decision: sameOffset={SameOffset}, withinWindow={WithinWindow}, lastPointerDownIndex={LastPointerDownIndex}, lastPointerDownUtc={LastPointerDownUtc}, now={Now}",
            sameOffset, withinWindow, _lastPointerDownIndex, _lastPointerDownUtc, now);

        if (sameOffset && withinWindow)
        {
            _pointerClickCount = Math.Clamp(_pointerClickCount + 1, 1, 3);
            Log.Debug("[DocumentViewerInteractionState] RegisterPointerDown: click count incremented to {PointerClickCount}", _pointerClickCount);
        }
        else
        {
            _pointerClickCount = 1;
            Log.Debug("[DocumentViewerInteractionState] RegisterPointerDown: click count reset to 1");
        }

        _lastPointerDownUtc = now;
        _lastPointerDownIndex = offset;
        Log.Debug("[DocumentViewerInteractionState] RegisterPointerDown returning {PointerClickCount}", _pointerClickCount);
        return _pointerClickCount;
    }

    public static (int Start, int Length) SelectWord(string text, int offset)
    {
        Log.Debug("[DocumentViewerInteractionState] SelectWord called with text={Text}, offset={Offset}", text ?? "(null)", offset);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[DocumentViewerInteractionState] SelectWord: text is null or empty, returning (0, 0)");
            return (0, 0);
        }

        var clamped = Math.Clamp(offset, 0, text.Length);
        Log.Debug("[DocumentViewerInteractionState] SelectWord: offset clamped from {Offset} to {Clamped}, text.Length={TextLength}", offset, clamped, text.Length);

        if (clamped == text.Length)
        {
            clamped = Math.Max(0, clamped - 1);
            Log.Debug("[DocumentViewerInteractionState] SelectWord: clamped adjusted to {Clamped} because it equals text.Length", clamped);
        }

        var start = clamped;
        Log.Debug("[DocumentViewerInteractionState] SelectWord: finding word start from position {Start}", start);
        while (start > 0 && !char.IsWhiteSpace(text[start - 1]))
        {
            start--;
        }
        Log.Debug("[DocumentViewerInteractionState] SelectWord: word start found at {Start}", start);

        var end = clamped;
        Log.Debug("[DocumentViewerInteractionState] SelectWord: finding word end from position {End}", end);
        while (end < text.Length && !char.IsWhiteSpace(text[end]))
        {
            end++;
        }
        Log.Debug("[DocumentViewerInteractionState] SelectWord: word end found at {End}", end);

        var length = Math.Max(0, end - start);
        Log.Debug("[DocumentViewerInteractionState] SelectWord returning (start={Start}, length={Length})", start, length);
        return (start, length);
    }

    public static (int Start, int Length) SelectParagraph(string text, int offset)
    {
        Log.Debug("[DocumentViewerInteractionState] SelectParagraph called with text={Text}, offset={Offset}", text ?? "(null)", offset);

        if (string.IsNullOrEmpty(text))
        {
            Log.Debug("[DocumentViewerInteractionState] SelectParagraph: text is null or empty, returning (0, 0)");
            return (0, 0);
        }

        var normalized = text.Replace("\r\n", "\n", StringComparison.Ordinal).Replace('\r', '\n');
        Log.Debug("[DocumentViewerInteractionState] SelectParagraph: text normalized, length={NormalizedLength}", normalized.Length);

        var clamped = Math.Clamp(offset, 0, normalized.Length);
        Log.Debug("[DocumentViewerInteractionState] SelectParagraph: offset clamped from {Offset} to {Clamped}, normalized.Length={NormalizedLength}", offset, clamped, normalized.Length);

        if (clamped == normalized.Length)
        {
            clamped = Math.Max(0, clamped - 1);
            Log.Debug("[DocumentViewerInteractionState] SelectParagraph: clamped adjusted to {Clamped} because it equals normalized.Length", clamped);
        }

        var start = clamped;
        Log.Debug("[DocumentViewerInteractionState] SelectParagraph: finding paragraph start from position {Start}", start);
        while (start > 0 && normalized[start - 1] != '\n')
        {
            start--;
        }
        Log.Debug("[DocumentViewerInteractionState] SelectParagraph: paragraph start found at {Start}", start);

        var end = clamped;
        Log.Debug("[DocumentViewerInteractionState] SelectParagraph: finding paragraph end from position {End}", end);
        while (end < normalized.Length && normalized[end] != '\n')
        {
            end++;
        }
        Log.Debug("[DocumentViewerInteractionState] SelectParagraph: paragraph end found at {End}", end);

        var length = Math.Max(0, end - start);
        Log.Debug("[DocumentViewerInteractionState] SelectParagraph returning (start={Start}, length={Length})", start, length);
        return (start, length);
    }

    public static float ResolveLineScrollAmount(FrameworkElement element)
    {
        Log.Debug("[DocumentViewerInteractionState] ResolveLineScrollAmount called with element={Element}", element);

        var lineHeight = UiTextRenderer.GetLineHeight(element);
        var result = MathF.Max(16f, lineHeight * 3f);
        Log.Debug("[DocumentViewerInteractionState] ResolveLineScrollAmount: lineHeight={LineHeight}, result={Result}", lineHeight, result);

        return result;
    }
}
