using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly struct TextSelection
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<TextSelection>();

    public TextSelection(int anchor, int caret)
    {
        Log.Debug("[TextSelection] Creating TextSelection with anchor={Anchor}, caret={Caret}", anchor, caret);
        Anchor = anchor;
        Caret = caret;
        Log.Debug("[TextSelection] Created TextSelection: Anchor={Anchor}, Caret={Caret}, Start={Start}, End={End}, Length={Length}, IsEmpty={IsEmpty}",
            Anchor, Caret, Start, End, Length, IsEmpty);
    }

    public int Anchor { get; }

    public int Caret { get; }

    public int Start
    {
        get
        {
            var result = System.Math.Min(Anchor, Caret);
            Log.Debug("[TextSelection] Start accessed: returning {Start} (Anchor={Anchor}, Caret={Caret})", result, Anchor, Caret);
            return result;
        }
    }

    public int End
    {
        get
        {
            var result = System.Math.Max(Anchor, Caret);
            Log.Debug("[TextSelection] End accessed: returning {End} (Anchor={Anchor}, Caret={Caret})", result, Anchor, Caret);
            return result;
        }
    }

    public int Length
    {
        get
        {
            var result = End - Start;
            Log.Debug("[TextSelection] Length accessed: returning {Length} (End={End}, Start={Start})", result, End, Start);
            return result;
        }
    }

    public bool IsEmpty
    {
        get
        {
            var result = Anchor == Caret;
            Log.Debug("[TextSelection] IsEmpty accessed: returning {IsEmpty} (Anchor={Anchor}, Caret={Caret})", result, Anchor, Caret);
            return result;
        }
    }
}
