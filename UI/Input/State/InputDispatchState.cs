using InkkSlinger.Logging;
using Microsoft.Xna.Framework;

namespace InkkSlinger;

public sealed class InputDispatchState
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<InputDispatchState>();

    public UIElement? FocusedElement
    {
        get => _focusedElement;
        set
        {
            Log.Debug("[InputDispatchState] FocusedElement changing from {OldFocusedElement} to {NewFocusedElement}", _focusedElement, value);
            _focusedElement = value;
        }
    }

    public UIElement? HoveredElement
    {
        get => _hoveredElement;
        set
        {
            Log.Debug("[InputDispatchState] HoveredElement changing from {OldHoveredElement} to {NewHoveredElement}", _hoveredElement, value);
            _hoveredElement = value;
        }
    }

    public UIElement? CapturedPointerElement
    {
        get => _capturedPointerElement;
        set
        {
            Log.Debug("[InputDispatchState] CapturedPointerElement changing from {OldCapturedPointerElement} to {NewCapturedPointerElement}", _capturedPointerElement, value);
            _capturedPointerElement = value;
        }
    }

    public Vector2 LastPointerPosition
    {
        get => _lastPointerPosition;
        set
        {
            Log.Debug("[InputDispatchState] LastPointerPosition changing from {OldLastPointerPosition} to {NewLastPointerPosition}", _lastPointerPosition, value);
            _lastPointerPosition = value;
        }
    }

    public ModifierKeys CurrentModifiers
    {
        get => _currentModifiers;
        set
        {
            Log.Debug("[InputDispatchState] CurrentModifiers changing from {OldCurrentModifiers} to {NewCurrentModifiers}", _currentModifiers, value);
            _currentModifiers = value;
        }
    }

    private UIElement? _focusedElement;
    private UIElement? _hoveredElement;
    private UIElement? _capturedPointerElement;
    private Vector2 _lastPointerPosition;
    private ModifierKeys _currentModifiers;
}
