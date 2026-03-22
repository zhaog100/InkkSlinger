using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class InputDelta
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<InputDelta>();

    public required InputSnapshot Previous { get; init; }

    public required InputSnapshot Current { get; init; }

    public required IReadOnlyList<Microsoft.Xna.Framework.Input.Keys> PressedKeys { get; init; }

    public required IReadOnlyList<Microsoft.Xna.Framework.Input.Keys> ReleasedKeys { get; init; }

    public required IReadOnlyList<char> TextInput { get; init; }

    public required bool PointerMoved { get; init; }

    public required int WheelDelta { get; init; }

    public required bool LeftPressed { get; init; }

    public required bool LeftReleased { get; init; }

    public required bool RightPressed { get; init; }

    public required bool RightReleased { get; init; }

    public required bool MiddlePressed { get; init; }

    public required bool MiddleReleased { get; init; }

    public bool IsEmpty
    {
        [System.Diagnostics.DebuggerStepThrough]
        get
        {
            Log.Debug("[InputDelta] IsEmpty getter accessed");
            var result = !PointerMoved &&
                WheelDelta == 0 &&
                !LeftPressed &&
                !LeftReleased &&
                !RightPressed &&
                !RightReleased &&
                !MiddlePressed &&
                !MiddleReleased &&
                PressedKeys.Count == 0 &&
                ReleasedKeys.Count == 0 &&
                TextInput.Count == 0;
            Log.Debug("[InputDelta] IsEmpty returning {IsEmpty}, PointerMoved={PointerMoved}, WheelDelta={WheelDelta}, LeftPressed={LeftPressed}, LeftReleased={LeftReleased}, RightPressed={RightPressed}, RightReleased={RightReleased}, MiddlePressed={MiddlePressed}, MiddleReleased={MiddleReleased}, PressedKeys.Count={PressedKeysCount}, ReleasedKeys.Count={ReleasedKeysCount}, TextInput.Count={TextInputCount}",
                result, PointerMoved, WheelDelta, LeftPressed, LeftReleased, RightPressed, RightReleased, MiddlePressed, MiddleReleased, PressedKeys.Count, ReleasedKeys.Count, TextInput.Count);
            return result;
        }
    }
}
