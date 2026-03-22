using System;
using InkkSlinger.Logging;
using Microsoft.Xna.Framework;
using Microsoft.Xna.Framework.Graphics;

namespace InkkSlinger;

internal static class UiTextTypes
{
    private static readonly Serilog.ILogger Log = Logger.GetFor(typeof(UiTextTypes));
}

[Flags]
internal enum UiTextStyleOverride
{
    None = 0,
    Bold = 1,
    Italic = 2
}

internal enum UiTextAntialiasMode
{
    Grayscale,
    Lcd
}

public readonly record struct UiTypography(
    string Family,
    float Size,
    string Weight,
    string Style)
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<UiTypography>();

    public static UiTypography FromElement(FrameworkElement element)
    {
        Log.Debug("[UiTypography] FromElement called with element={ElementType}", element.GetType().Name);
        try
        {
            ArgumentNullException.ThrowIfNull(element);
            var result = new UiTypography(
                NormalizeFamily(element.FontFamily),
                MathF.Max(1f, element.FontSize),
                NormalizeWeight(element.FontWeight),
                NormalizeStyle(element.FontStyle));
            Log.Information("[UiTypography] FromElement created typography for element={ElementType}, family={Family}, size={Size}, weight={Weight}, style={Style}",
                element.GetType().Name, result.Family, result.Size, result.Weight, result.Style);
            return result;
        }
        catch (Exception ex)
        {
            Log.Error(ex, "[UiTypography] FromElement failed for element={ElementType}", element?.GetType().Name ?? "null");
            throw;
        }
    }

    internal UiTypography Apply(UiTextStyleOverride styleOverride)
    {
        Log.Debug("[UiTypography] Apply called with styleOverride={StyleOverride}", styleOverride);
        var weight = Weight;
        var style = Style;

        if ((styleOverride & UiTextStyleOverride.Bold) != 0)
        {
            Log.Debug("[UiTypography] Apply applying Bold override, weight changed from={OldWeight} to={NewWeight}", weight, "Bold");
            weight = "Bold";
        }

        if ((styleOverride & UiTextStyleOverride.Italic) != 0)
        {
            Log.Debug("[UiTypography] Apply applying Italic override, style changed from={OldStyle} to={NewStyle}", style, "Italic");
            style = "Italic";
        }

        var result = new UiTypography(Family, Size, weight, style);
        Log.Debug("[UiTypography] Apply completed, returning={Result}", result);
        return result;
    }

    public static string NormalizeFamily(string? family)
    {
        Log.Debug("[UiTypography] NormalizeFamily called with family={Family}", family ?? "null");
        string result;
        if (string.IsNullOrWhiteSpace(family))
        {
            Log.Debug("[UiTypography] NormalizeFamily family is null/whitespace, returning default={Default}", "Segoe UI");
            result = "Segoe UI";
        }
        else
        {
            result = family.Trim();
            Log.Debug("[UiTypography] NormalizeFamily trimmed family to={Result}", result);
        }
        return result;
    }

    public static string NormalizeWeight(string? weight)
    {
        Log.Debug("[UiTypography] NormalizeWeight called with weight={Weight}", weight ?? "null");
        string result;
        if (string.IsNullOrWhiteSpace(weight))
        {
            Log.Debug("[UiTypography] NormalizeWeight weight is null/whitespace, returning default={Default}", "Normal");
            result = "Normal";
        }
        else
        {
            var normalized = weight.Trim();
            if (normalized.Equals("Regular", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[UiTypography] NormalizeWeight weight={OriginalWeight} equals 'Regular', returning={Result}", weight, "Normal");
                result = "Normal";
            }
            else
            {
                Log.Debug("[UiTypography] NormalizeWeight returning normalized={Result}", normalized);
                result = normalized;
            }
        }
        return result;
    }

    public static string NormalizeStyle(string? style)
    {
        Log.Debug("[UiTypography] NormalizeStyle called with style={Style}", style ?? "null");
        string result;
        if (string.IsNullOrWhiteSpace(style))
        {
            Log.Debug("[UiTypography] NormalizeStyle style is null/whitespace, returning default={Default}", "Normal");
            result = "Normal";
        }
        else
        {
            var normalized = style.Trim();
            if (normalized.Equals("Oblique", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[UiTypography] NormalizeStyle style={OriginalStyle} equals 'Oblique', returning={Result}", style, "Italic");
                result = "Italic";
            }
            else
            {
                Log.Debug("[UiTypography] NormalizeStyle returning normalized={Result}", normalized);
                result = normalized;
            }
        }
        return result;
    }
}

internal readonly record struct UiTextMetrics(
    float Width,
    float Height,
    float LineHeight,
    float Ascent,
    float Descent);

internal readonly record struct UiGlyphRasterized(
    Color[] PixelData,
    int Width,
    int Height,
    uint GlyphIndex,
    float BearingX,
    float BearingY,
    float AdvanceX,
    UiTextAntialiasMode AntialiasMode);

internal readonly record struct UiGlyphKey(
    string FontPath,
    int PixelSize,
    int CodePoint,
    UiTextAntialiasMode AntialiasMode);

internal readonly record struct UiResolvedTypeface(
    string Family,
    string Weight,
    string Style,
    string FontPath,
    int WeightValue);

internal readonly record struct UiGlyphEntry(
    Texture2D Texture,
    Rectangle SourceRect,
    uint GlyphIndex,
    float BearingX,
    float BearingY,
    float AdvanceX,
    UiTextAntialiasMode AntialiasMode);
