using InkkSlinger.Logging;

namespace InkkSlinger;

internal static class MenuAccessText
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(MenuAccessText));

    internal static bool TryExtractAccessKey(string text, out char accessKey)
    {
        Log.Debug("[MenuAccessText] TryExtractAccessKey invoked with text={Text}", text);

        var parsed = AccessTextParser.Parse(text);
        Log.Debug("[MenuAccessText] AccessTextParser returned AccessKey={AccessKey}, DisplayText={DisplayText}",
            parsed.AccessKey, parsed.DisplayText);

        accessKey = parsed.AccessKey ?? default;
        var hasAccessKey = parsed.AccessKey.HasValue;

        Log.Debug("[MenuAccessText] TryExtractAccessKey result: hasAccessKey={HasAccessKey}, accessKey={AccessKey}",
            hasAccessKey, accessKey);

        return hasAccessKey;
    }

    internal static string StripAccessMarkers(string text)
    {
        Log.Debug("[MenuAccessText] StripAccessMarkers invoked with text={Text}", text);

        var parsed = AccessTextParser.Parse(text);
        Log.Debug("[MenuAccessText] AccessTextParser returned AccessKey={AccessKey}, DisplayText={DisplayText}",
            parsed.AccessKey, parsed.DisplayText);

        var result = parsed.DisplayText;

        Log.Debug("[MenuAccessText] StripAccessMarkers returning displayText={DisplayText}", result);

        return result;
    }
}
