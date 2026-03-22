using System.Collections.Generic;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class InputManager
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<InputManager>();

    private readonly List<char> _queuedText = new(32);
    private readonly List<char> _frameText = new(32);
    private readonly List<Keys> _pressedKeys = new(16);
    private readonly List<Keys> _releasedKeys = new(16);

    private KeyboardState _currentKeyboard;
    private KeyboardState _previousKeyboard;
    private MouseState _currentMouse;
    private MouseState _previousMouse;
    private bool _initialized;

    public void EnqueueTextInput(char character)
    {
        Log.Debug("[InputManager] EnqueueTextInput called with character={Character}", character);
        if (character == '\0')
        {
            Log.Debug("[InputManager] EnqueueTextInput early return: character is null terminator");
            return;
        }

        Log.Debug("[InputManager] Adding character to queue: {Character}", character);
        _queuedText.Add(character);
    }

    public InputDelta Capture()
    {
        Log.Debug("[InputManager] Capture called");
        _previousKeyboard = _currentKeyboard;
        _previousMouse = _currentMouse;
        _currentKeyboard = Keyboard.GetState();
        _currentMouse = Mouse.GetState();
        if (!_initialized)
        {
            Log.Debug("[InputManager] First capture, initializing previous state");
            _previousKeyboard = _currentKeyboard;
            _previousMouse = _currentMouse;
            _initialized = true;
        }

        Log.Debug("[InputManager] Clearing per-frame collections: pressedKeys={PressedKeysCount}, releasedKeys={ReleasedKeysCount}, frameText={FrameTextCount}",
            _pressedKeys.Count, _releasedKeys.Count, _frameText.Count);
        _pressedKeys.Clear();
        _releasedKeys.Clear();
        _frameText.Clear();

        var keyboardChanged = !_currentKeyboard.Equals(_previousKeyboard);
        Log.Debug("[InputManager] Keyboard state changed={KeyboardChanged}", keyboardChanged);
        if (keyboardChanged)
        {
            var currentKeys = _currentKeyboard.GetPressedKeys();
            var previousKeys = _previousKeyboard.GetPressedKeys();
            Log.Debug("[InputManager] Processing key changes: currentKeys={CurrentKeysCount}, previousKeys={PreviousKeysCount}",
                currentKeys.Length, previousKeys.Length);
            for (var i = 0; i < currentKeys.Length; i++)
            {
                if (!ContainsKey(previousKeys, currentKeys[i]))
                {
                    Log.Debug("[InputManager] Key pressed: {Key}", currentKeys[i]);
                    _pressedKeys.Add(currentKeys[i]);
                }
            }

            for (var i = 0; i < previousKeys.Length; i++)
            {
                if (!ContainsKey(currentKeys, previousKeys[i]))
                {
                    Log.Debug("[InputManager] Key released: {Key}", previousKeys[i]);
                    _releasedKeys.Add(previousKeys[i]);
                }
            }
        }

        if (_queuedText.Count > 0)
        {
            Log.Debug("[InputManager] Transferring queued text to frame: count={QueuedTextCount}", _queuedText.Count);
            _frameText.AddRange(_queuedText);
            Log.Debug("[InputManager] Clearing queued text");
            _queuedText.Clear();
        }

        var currentPointer = new Vector2(_currentMouse.X, _currentMouse.Y);
        var previousPointer = new Vector2(_previousMouse.X, _previousMouse.Y);
        Log.Debug("[InputManager] Capture complete: pointer={PointerX},{PointerY}, pressedKeys={PressedKeysCount}, releasedKeys={ReleasedKeysCount}, textInput={TextInputCount}",
            currentPointer.X, currentPointer.Y, _pressedKeys.Count, _releasedKeys.Count, _frameText.Count);
        return new InputDelta
        {
            Previous = new InputSnapshot(_previousKeyboard, _previousMouse, previousPointer),
            Current = new InputSnapshot(_currentKeyboard, _currentMouse, currentPointer),
            PressedKeys = _pressedKeys,
            ReleasedKeys = _releasedKeys,
            TextInput = _frameText,
            PointerMoved = _currentMouse.X != _previousMouse.X || _currentMouse.Y != _previousMouse.Y,
            WheelDelta = _currentMouse.ScrollWheelValue - _previousMouse.ScrollWheelValue,
            LeftPressed = _currentMouse.LeftButton == ButtonState.Pressed && _previousMouse.LeftButton != ButtonState.Pressed,
            LeftReleased = _currentMouse.LeftButton != ButtonState.Pressed && _previousMouse.LeftButton == ButtonState.Pressed,
            RightPressed = _currentMouse.RightButton == ButtonState.Pressed && _previousMouse.RightButton != ButtonState.Pressed,
            RightReleased = _currentMouse.RightButton != ButtonState.Pressed && _previousMouse.RightButton == ButtonState.Pressed,
            MiddlePressed = _currentMouse.MiddleButton == ButtonState.Pressed && _previousMouse.MiddleButton != ButtonState.Pressed,
            MiddleReleased = _currentMouse.MiddleButton != ButtonState.Pressed && _previousMouse.MiddleButton == ButtonState.Pressed
        };
    }

    private static bool ContainsKey(Keys[] keys, Keys key)
    {
        Log.Debug("[InputManager] ContainsKey searching for key={Key} in keys array of length={KeysLength}", key, keys.Length);
        for (var i = 0; i < keys.Length; i++)
        {
            if (keys[i] == key)
            {
                Log.Debug("[InputManager] ContainsKey found key={Key} at index={Index}", key, i);
                return true;
            }
        }

        Log.Debug("[InputManager] ContainsKey did not find key={Key}", key);
        return false;
    }
}
