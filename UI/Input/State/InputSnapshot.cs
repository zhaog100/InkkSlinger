using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Input;
using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly struct InputSnapshot
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<InputSnapshot>();

    public InputSnapshot(KeyboardState keyboard, MouseState mouse, Vector2 pointerPosition)
    {
        Log.Debug("[InputSnapshot] Constructing InputSnapshot with keyboard={Keyboard}, mouse={Mouse}, pointerPosition={PointerPosition}",
            keyboard, mouse, pointerPosition);
        Keyboard = keyboard;
        Mouse = mouse;
        PointerPosition = pointerPosition;
        Log.Debug("[InputSnapshot] InputSnapshot constructed successfully");
    }

    public KeyboardState Keyboard { get; }

    public MouseState Mouse { get; }

    public Vector2 PointerPosition { get; }
}