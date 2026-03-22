using System;
using System.Collections.Generic;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class SpellingError
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SpellingError>();

    private readonly Action<string>? _correctAction;
    private readonly Action? _ignoreAllAction;

    internal SpellingError(
        TextRange range,
        IReadOnlyList<string>? suggestions = null,
        Action<string>? correctAction = null,
        Action? ignoreAllAction = null)
    {
        Log.Debug("[SpellingError] Constructor entered with range={Range}, suggestionsCount={SuggestionsCount}", range, suggestions?.Count ?? 0);

        Range = range.Normalize();
        Suggestions = suggestions ?? Array.Empty<string>();
        _correctAction = correctAction;
        _ignoreAllAction = ignoreAllAction;

        Log.Debug("[SpellingError] Constructor completed with normalizedRange={NormalizedRange}, suggestionsCount={FinalSuggestionsCount}", Range, Suggestions.Count);
    }

    public TextRange Range { get; }

    public IReadOnlyList<string> Suggestions { get; }

    public void Correct(string correction)
    {
        Log.Debug("[SpellingError] Correct called with correction={Correction}", correction);

        ArgumentNullException.ThrowIfNull(correction);

        if (_correctAction is null)
        {
            Log.Warning("[SpellingError] Correct failed - no spell-check engine is active");
            throw new NotSupportedException("This spelling error cannot be corrected because no spell-check engine is active.");
        }

        _correctAction(correction);
        Log.Information("[SpellingError] Correct applied correction={Correction}", correction);
    }

    public void IgnoreAll()
    {
        Log.Debug("[SpellingError] IgnoreAll called");

        _ignoreAllAction?.Invoke();

        Log.Information("[SpellingError] IgnoreAll completed");
    }
}
