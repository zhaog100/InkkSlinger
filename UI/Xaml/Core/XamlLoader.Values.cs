using System;
using System.Collections.Generic;
using System.Globalization;
using System.Reflection;
using System.Xml.Linq;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public static partial class XamlLoader
{
    private static object ParseLooseValue(string rawValue)
    {
        Log.Debug("[XamlLoader] ParseLooseValue entered with rawValue={RawValue}", rawValue);
        if (bool.TryParse(rawValue, out var boolValue))
        {
            Log.Debug("[XamlLoader] ParseLooseValue parsed as bool: {BoolValue}", boolValue);
            return boolValue;
        }

        if (int.TryParse(rawValue, NumberStyles.Integer, CultureInfo.InvariantCulture, out var intValue))
        {
            Log.Debug("[XamlLoader] ParseLooseValue parsed as int: {IntValue}", intValue);
            return intValue;
        }

        if (float.TryParse(rawValue, NumberStyles.Float, CultureInfo.InvariantCulture, out var floatValue))
        {
            Log.Debug("[XamlLoader] ParseLooseValue parsed as float: {FloatValue}", floatValue);
            return floatValue;
        }

        Log.Debug("[XamlLoader] ParseLooseValue returning raw string");
        return rawValue;
    }


    private static object ConvertValue(string rawValue, Type targetType)
    {
        Log.Debug("[XamlLoader] ConvertValue entered with rawValue={RawValue}, targetType={TargetType}", rawValue, targetType.Name);
        var nullableUnderlyingType = Nullable.GetUnderlyingType(targetType);
        if (nullableUnderlyingType != null)
        {
            Log.Debug("[XamlLoader] ConvertValue detected nullable type, underlyingType={UnderlyingType}", nullableUnderlyingType.Name);
            if (string.Equals(rawValue.Trim(), "null", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] ConvertValue returning null for nullable");
                return null!;
            }

            var result = ConvertValue(rawValue, nullableUnderlyingType);
            Log.Debug("[XamlLoader] ConvertValue returning result for nullable conversion");
            return result;
        }

        if (targetType == typeof(string))
        {
            Log.Debug("[XamlLoader] ConvertValue converting to string");
            return rawValue;
        }

        if (targetType == typeof(object))
        {
            Log.Debug("[XamlLoader] ConvertValue converting to object");
            return rawValue;
        }

        if (targetType == typeof(Type))
        {
            Log.Debug("[XamlLoader] ConvertValue resolving type reference");
            return ResolveTypeReference(rawValue);
        }

        if (targetType == typeof(int))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing int");
            return int.Parse(rawValue, CultureInfo.InvariantCulture);
        }

        if (targetType == typeof(float))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing float");
            var trimmed = rawValue.Trim();
            if (string.Equals(trimmed, "Auto", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] ConvertValue detected Auto, returning float.NaN");
                return float.NaN;
            }

            if ((trimmed.Contains(',') || trimmed.Contains(' ')) &&
                TryParseFloatList(trimmed.AsSpan(), out var components) &&
                components.Length > 1)
            {
                Log.Debug("[XamlLoader] ConvertValue parsing multi-value float list with {ComponentCount} components", components.Length);
                var max = 0f;
                for (var i = 0; i < components.Length; i++)
                {
                    if (components[i] > max)
                    {
                        max = components[i];
                    }
                }

                Log.Debug("[XamlLoader] ConvertValue returning max from float list: {Max}", max);
                return max;
            }

            var floatResult = float.Parse(trimmed, CultureInfo.InvariantCulture);
            Log.Debug("[XamlLoader] ConvertValue returning parsed float: {FloatResult}", floatResult);
            return floatResult;
        }

        if (targetType == typeof(bool))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing bool");
            return bool.Parse(rawValue);
        }

        if (targetType == typeof(Color))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing Color");
            return ParseColor(rawValue);
        }

        if (targetType == typeof(Brush))
        {
            Log.Debug("[XamlLoader] ConvertValue creating SolidColorBrush");
            return new SolidColorBrush(ParseColor(rawValue));
        }

        if (targetType == typeof(DoubleCollection))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing DoubleCollection");
            return DoubleCollection.Parse(rawValue);
        }

        if (targetType == typeof(Thickness))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing Thickness");
            return ParseThickness(rawValue);
        }

        if (targetType == typeof(CornerRadius))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing CornerRadius");
            return ParseCornerRadius(rawValue);
        }

        if (targetType == typeof(GridLength))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing GridLength");
            return ParseGridLength(rawValue);
        }

        if (targetType == typeof(ImageSource))
        {
            Log.Debug("[XamlLoader] ConvertValue creating ImageSource from URI");
            return ImageSource.FromUri(rawValue);
        }

        if (targetType == typeof(Vector2))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing Vector2");
            return GeometryParsers.ParsePoint(rawValue);
        }

        if (targetType == typeof(Geometry))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing Geometry");
            return PathGeometry.Parse(rawValue);
        }

        if (targetType == typeof(PathGeometry))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing PathGeometry");
            return PathGeometry.Parse(rawValue);
        }

        if (targetType == typeof(Transform))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing Transform");
            return ParseTransform(rawValue);
        }

        if (targetType == typeof(TimeSpan))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing TimeSpan");
            return TimeSpan.Parse(rawValue, CultureInfo.InvariantCulture);
        }

        if (targetType == typeof(DateTime))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing DateTime");
            var trimmed = rawValue.Trim();
            if (DateTime.TryParse(
                    trimmed,
                    CultureInfo.CurrentCulture,
                    DateTimeStyles.AllowWhiteSpaces,
                    out var currentCultureDate))
            {
                Log.Debug("[XamlLoader] ConvertValue parsed DateTime with current culture: {Date}", currentCultureDate);
                return currentCultureDate;
            }

            if (DateTime.TryParse(
                    trimmed,
                    CultureInfo.InvariantCulture,
                    DateTimeStyles.AllowWhiteSpaces | DateTimeStyles.RoundtripKind,
                    out var invariantDate))
            {
                Log.Debug("[XamlLoader] ConvertValue parsed DateTime with invariant culture: {Date}", invariantDate);
                return invariantDate;
            }

            Log.Error("[XamlLoader] Cannot parse '{RawValue}' as DateTime", rawValue);
            throw CreateXamlException(
                $"Cannot parse '{rawValue}' as DateTime.",
                code: XamlDiagnosticCode.InvalidValue,
                hint: "Use a valid date value compatible with current or invariant culture.");
        }

        if (targetType == typeof(KeySpline))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing KeySpline");
            return KeySpline.Parse(rawValue);
        }

        if (targetType == typeof(IEasingFunction))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing IEasingFunction via KeySpline");
            return KeySpline.Parse(rawValue);
        }

        if (targetType == typeof(KeyTime))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing KeyTime");
            var text = rawValue.Trim();
            if (string.Equals(text, "Uniform", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] ConvertValue returning KeyTime.Uniform");
                return KeyTime.Uniform;
            }

            if (string.Equals(text, "Paced", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] ConvertValue returning KeyTime.Paced");
                return KeyTime.Paced;
            }

            var keyTimeResult = new KeyTime(TimeSpan.Parse(text, CultureInfo.InvariantCulture));
            Log.Debug("[XamlLoader] ConvertValue returning parsed KeyTime: {KeyTime}", keyTimeResult);
            return keyTimeResult;
        }

        if (targetType == typeof(Duration))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing Duration");
            var text = rawValue.Trim();
            if (string.Equals(text, "Automatic", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] ConvertValue returning Duration.Automatic");
                return Duration.Automatic;
            }

            if (string.Equals(text, "Forever", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] ConvertValue returning Duration.Forever");
                return Duration.Forever;
            }

            var durationResult = new Duration(TimeSpan.Parse(text, CultureInfo.InvariantCulture));
            Log.Debug("[XamlLoader] ConvertValue returning parsed Duration: {Duration}", durationResult);
            return durationResult;
        }

        if (targetType == typeof(RepeatBehavior))
        {
            Log.Debug("[XamlLoader] ConvertValue parsing RepeatBehavior");
            var text = rawValue.Trim();
            if (string.Equals(text, "Forever", StringComparison.OrdinalIgnoreCase))
            {
                Log.Debug("[XamlLoader] ConvertValue returning RepeatBehavior.Forever");
                return RepeatBehavior.Forever;
            }

            if (text.EndsWith("x", StringComparison.OrdinalIgnoreCase))
            {
                var count = double.Parse(text[..^1], CultureInfo.InvariantCulture);
                Log.Debug("[XamlLoader] ConvertValue returning RepeatBehavior with count: {Count}", count);
                return new RepeatBehavior(count);
            }

            var repeatBehaviorResult = new RepeatBehavior(TimeSpan.Parse(text, CultureInfo.InvariantCulture));
            Log.Debug("[XamlLoader] ConvertValue returning parsed RepeatBehavior: {RepeatBehavior}", repeatBehaviorResult);
            return repeatBehaviorResult;
        }

        if (targetType.IsEnum)
        {
            Log.Debug("[XamlLoader] ConvertValue parsing enum of type {EnumType}", targetType.Name);
            return ParseEnumValue(rawValue, targetType);
        }

        Log.Error("[XamlLoader] Cannot convert value '{RawValue}' to type '{TargetTypeName}'", rawValue, targetType.Name);
        throw CreateXamlException(
            $"Cannot convert value '{rawValue}' to type '{targetType.Name}'.",
            code: XamlDiagnosticCode.InvalidValue,
            hint: $"Provide a value compatible with '{targetType.Name}'.");
    }


    private static Color BuildColorObject(XElement element)
    {
        Log.Debug("[XamlLoader] BuildColorObject entered");
        if (HasChildElements(element))
        {
            Log.Warning("[XamlLoader] BuildColorObject failed: Color element does not support child elements");
            throw CreateXamlException("Color element does not support child elements.", element);
        }

        var text = (element.Value ?? string.Empty).Trim();
        if (string.IsNullOrWhiteSpace(text))
        {
            Log.Warning("[XamlLoader] BuildColorObject failed: Color element requires a color value");
            throw CreateXamlException("Color element requires a color value.", element);
        }

        try
        {
            var result = ParseColor(text);
            Log.Debug("[XamlLoader] BuildColorObject succeeded");
            return result;
        }
        catch (Exception ex) when (ex is InvalidOperationException or ArgumentException or FormatException)
        {
            Log.Warning("[XamlLoader] BuildColorObject caught exception: {ExceptionMessage}", ex.Message);
            throw CreateXamlException(ex.Message, element, ex);
        }
    }


    private static CornerRadius BuildCornerRadiusObject(XElement element)
    {
        Log.Debug("[XamlLoader] BuildCornerRadiusObject entered");
        if (HasChildElements(element))
        {
            Log.Warning("[XamlLoader] BuildCornerRadiusObject failed: CornerRadius element does not support child elements");
            throw CreateXamlException("CornerRadius element does not support child elements.", element);
        }

        var text = (element.Value ?? string.Empty).Trim();
        var hasAttributes = false;
        var topLeft = 0f;
        var topRight = 0f;
        var bottomRight = 0f;
        var bottomLeft = 0f;

        if (TryGetOptionalAttributeFloatValue(element, nameof(CornerRadius.TopLeft), out var parsedTopLeft))
        {
            Log.Debug("[XamlLoader] BuildCornerRadiusObject parsed TopLeft={TopLeft}", parsedTopLeft);
            hasAttributes = true;
            topLeft = parsedTopLeft;
        }

        if (TryGetOptionalAttributeFloatValue(element, nameof(CornerRadius.TopRight), out var parsedTopRight))
        {
            Log.Debug("[XamlLoader] BuildCornerRadiusObject parsed TopRight={TopRight}", parsedTopRight);
            hasAttributes = true;
            topRight = parsedTopRight;
        }

        if (TryGetOptionalAttributeFloatValue(element, nameof(CornerRadius.BottomRight), out var parsedBottomRight))
        {
            Log.Debug("[XamlLoader] BuildCornerRadiusObject parsed BottomRight={BottomRight}", parsedBottomRight);
            hasAttributes = true;
            bottomRight = parsedBottomRight;
        }

        if (TryGetOptionalAttributeFloatValue(element, nameof(CornerRadius.BottomLeft), out var parsedBottomLeft))
        {
            Log.Debug("[XamlLoader] BuildCornerRadiusObject parsed BottomLeft={BottomLeft}", parsedBottomLeft);
            hasAttributes = true;
            bottomLeft = parsedBottomLeft;
        }

        if (hasAttributes)
        {
            Log.Debug("[XamlLoader] BuildCornerRadiusObject has attributes, checking for text content conflict");
            if (!string.IsNullOrWhiteSpace(text))
            {
                Log.Warning("[XamlLoader] BuildCornerRadiusObject failed: Cannot mix text content with corner attributes");
                throw CreateXamlException("CornerRadius element cannot mix text content with corner attributes.", element);
            }

            var result = new CornerRadius(topLeft, topRight, bottomRight, bottomLeft).ClampNonNegative();
            Log.Debug("[XamlLoader] BuildCornerRadiusObject returning CornerRadius with attributes");
            return result;
        }

        if (string.IsNullOrWhiteSpace(text))
        {
            Log.Debug("[XamlLoader] BuildCornerRadiusObject returning Empty");
            return CornerRadius.Empty;
        }

        var parsed = ParseCornerRadius(text);
        Log.Debug("[XamlLoader] BuildCornerRadiusObject returning parsed CornerRadius");
        return parsed;
    }


    private static Color ParseColor(string value)
    {
        Log.Debug("[XamlLoader] ParseColor entered with value={Value}", value);
        var trimmed = value.Trim().AsSpan();
        if (!trimmed.IsEmpty && trimmed[0] == '#')
        {
            var hex = trimmed[1..];
            if (hex.Length == 6)
            {
                Log.Debug("[XamlLoader] ParseColor parsing 6-digit hex");
                var result = new Color(
                    ParseHexByte(hex[0..2]),
                    ParseHexByte(hex[2..4]),
                    ParseHexByte(hex[4..6]));
                Log.Debug("[XamlLoader] ParseColor returning Color from 6-digit hex");
                return result;
            }

            if (hex.Length == 8)
            {
                Log.Debug("[XamlLoader] ParseColor parsing 8-digit hex (with alpha)");
                var result = new Color(
                    ParseHexByte(hex[2..4]),
                    ParseHexByte(hex[4..6]),
                    ParseHexByte(hex[6..8]),
                    ParseHexByte(hex[0..2]));
                Log.Debug("[XamlLoader] ParseColor returning Color from 8-digit hex");
                return result;
            }
        }

        var trimmedName = trimmed.ToString();
        if (NamedColors.TryGetValue(trimmedName, out var namedColor))
        {
            Log.Debug("[XamlLoader] ParseColor found named color: {ColorName}", trimmedName);
            return namedColor;
        }

        Log.Error("[XamlLoader] ParseColor failed: Color value '{Value}' is not valid", value);
        throw CreateXamlException($"Color value '{value}' is not valid.");
    }


    private static Thickness ParseThickness(string value)
    {
        Log.Debug("[XamlLoader] ParseThickness entered with value={Value}", value);
        if (!TryParseFloatList(value.AsSpan(), out var parts))
        {
            Log.Warning("[XamlLoader] ParseThickness failed: TryParseFloatList returned false");
            throw CreateXamlException("Thickness must be one, two, or four comma-separated values.");
        }

        if (parts.Length == 1)
        {
            Log.Debug("[XamlLoader] ParseThickness returning Thickness with single value: {Value}", parts[0]);
            return new Thickness(parts[0]);
        }

        if (parts.Length == 2)
        {
            Log.Debug("[XamlLoader] ParseThickness returning Thickness with two values: {LeftRight}, {TopBottom}", parts[0], parts[1]);
            return new Thickness(parts[0], parts[1], parts[0], parts[1]);
        }

        if (parts.Length == 4)
        {
            Log.Debug("[XamlLoader] ParseThickness returning Thickness with four values: {Left}, {Top}, {Right}, {Bottom}", parts[0], parts[1], parts[2], parts[3]);
            return new Thickness(parts[0], parts[1], parts[2], parts[3]);
        }

        Log.Warning("[XamlLoader] ParseThickness failed: Invalid parts length {Length}", parts.Length);
        throw CreateXamlException("Thickness must be one, two, or four comma-separated values.");
    }


    private static CornerRadius ParseCornerRadius(string value)
    {
        Log.Debug("[XamlLoader] ParseCornerRadius entered with value={Value}", value);
        if (!TryParseFloatList(value.AsSpan(), out var parts))
        {
            Log.Warning("[XamlLoader] ParseCornerRadius failed: TryParseFloatList returned false");
            throw CreateXamlException("CornerRadius must be one or four comma-separated values.");
        }

        if (parts.Length == 1)
        {
            Log.Debug("[XamlLoader] ParseCornerRadius returning CornerRadius with single value: {Value}", parts[0]);
            return new CornerRadius(parts[0]).ClampNonNegative();
        }

        if (parts.Length == 4)
        {
            Log.Debug("[XamlLoader] ParseCornerRadius returning CornerRadius with four values: {TopLeft}, {TopRight}, {BottomRight}, {BottomLeft}", parts[0], parts[1], parts[2], parts[3]);
            return new CornerRadius(parts[0], parts[1], parts[2], parts[3]).ClampNonNegative();
        }

        Log.Warning("[XamlLoader] ParseCornerRadius failed: Invalid parts length {Length}", parts.Length);
        throw CreateXamlException("CornerRadius must be one or four comma-separated values.");
    }


    private static bool TryGetOptionalAttributeFloatValue(XElement element, string attributeName, out float value)
    {
        Log.Debug("[XamlLoader] TryGetOptionalAttributeFloatValue entered with element={ElementName}, attributeName={AttributeName}", element.Name, attributeName);
        var attribute = element.Attribute(attributeName);
        if (attribute == null)
        {
            Log.Debug("[XamlLoader] TryGetOptionalAttributeFloatValue attribute not found, returning false");
            value = 0f;
            return false;
        }

        value = float.Parse(attribute.Value, CultureInfo.InvariantCulture);
        Log.Debug("[XamlLoader] TryGetOptionalAttributeFloatValue returning true with value={Value}", value);
        return true;
    }


    private static GridLength ParseGridLength(string value)
    {
        Log.Debug("[XamlLoader] ParseGridLength entered with value={Value}", value);
        var trimmed = value.Trim();
        if (string.Equals(trimmed, "Auto", StringComparison.OrdinalIgnoreCase))
        {
            Log.Debug("[XamlLoader] ParseGridLength returning GridLength.Auto");
            return GridLength.Auto;
        }

        if (trimmed.EndsWith('*'))
        {
            Log.Debug("[XamlLoader] ParseGridLength parsing star weight");
            var weightText = trimmed[..^1];
            var weight = string.IsNullOrWhiteSpace(weightText)
                ? 1f
                : float.Parse(weightText, CultureInfo.InvariantCulture);
            Log.Debug("[XamlLoader] ParseGridLength returning star GridLength with weight={Weight}", weight);
            return new GridLength(weight, GridUnitType.Star);
        }

        var pixelValue = float.Parse(trimmed, CultureInfo.InvariantCulture);
        Log.Debug("[XamlLoader] ParseGridLength returning pixel GridLength with value={Value}", pixelValue);
        return new GridLength(pixelValue, GridUnitType.Pixel);
    }


    private static Transform ParseTransform(string rawValue)
    {
        Log.Debug("[XamlLoader] ParseTransform entered with rawValue={RawValue}", rawValue);
        var trimmed = rawValue.Trim();
        if (string.IsNullOrWhiteSpace(trimmed))
        {
            Log.Debug("[XamlLoader] ParseTransform returning identity MatrixTransform");
            return new MatrixTransform(Matrix.Identity);
        }

        if (trimmed.StartsWith("translate(", StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith(")"))
        {
            Log.Debug("[XamlLoader] ParseTransform parsing translate transform");
            var args = ParseFloatList(trimmed["translate(".Length..^1]);
            Log.Debug("[XamlLoader] ParseTransform translate args count: {ArgCount}", args.Length);
            return new TranslateTransform
            {
                X = args.Length > 0 ? args[0] : 0f,
                Y = args.Length > 1 ? args[1] : 0f
            };
        }

        if (trimmed.StartsWith("scale(", StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith(")"))
        {
            Log.Debug("[XamlLoader] ParseTransform parsing scale transform");
            var args = ParseFloatList(trimmed["scale(".Length..^1]);
            Log.Debug("[XamlLoader] ParseTransform scale args count: {ArgCount}", args.Length);
            return new ScaleTransform
            {
                ScaleX = args.Length > 0 ? args[0] : 1f,
                ScaleY = args.Length > 1 ? args[1] : (args.Length > 0 ? args[0] : 1f),
                CenterX = args.Length > 2 ? args[2] : 0f,
                CenterY = args.Length > 3 ? args[3] : 0f
            };
        }

        if (trimmed.StartsWith("rotate(", StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith(")"))
        {
            Log.Debug("[XamlLoader] ParseTransform parsing rotate transform");
            var args = ParseFloatList(trimmed["rotate(".Length..^1]);
            Log.Debug("[XamlLoader] ParseTransform rotate args count: {ArgCount}", args.Length);
            return new RotateTransform
            {
                Angle = args.Length > 0 ? args[0] : 0f,
                CenterX = args.Length > 1 ? args[1] : 0f,
                CenterY = args.Length > 2 ? args[2] : 0f
            };
        }

        if (trimmed.StartsWith("skew(", StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith(")"))
        {
            Log.Debug("[XamlLoader] ParseTransform parsing skew transform");
            var args = ParseFloatList(trimmed["skew(".Length..^1]);
            Log.Debug("[XamlLoader] ParseTransform skew args count: {ArgCount}", args.Length);
            return new SkewTransform
            {
                AngleX = args.Length > 0 ? args[0] : 0f,
                AngleY = args.Length > 1 ? args[1] : 0f,
                CenterX = args.Length > 2 ? args[2] : 0f,
                CenterY = args.Length > 3 ? args[3] : 0f
            };
        }

        if (trimmed.StartsWith("matrix(", StringComparison.OrdinalIgnoreCase) && trimmed.EndsWith(")"))
        {
            Log.Debug("[XamlLoader] ParseTransform parsing matrix transform");
            var args = ParseFloatList(trimmed["matrix(".Length..^1]);
            if (args.Length != 6)
            {
                Log.Warning("[XamlLoader] ParseTransform matrix requires 6 values but got {Count}", args.Length);
                throw CreateXamlException("matrix(...) transform requires 6 values.");
            }

            var matrix = new Matrix(
                args[0], args[1], 0f, 0f,
                args[2], args[3], 0f, 0f,
                0f, 0f, 1f, 0f,
                args[4], args[5], 0f, 1f);
            Log.Debug("[XamlLoader] ParseTransform returning MatrixTransform");
            return new MatrixTransform(matrix);
        }

        Log.Error("[XamlLoader] ParseTransform failed: Transform value '{RawValue}' is not valid", rawValue);
        throw CreateXamlException($"Transform value '{rawValue}' is not valid.");
    }


    private static float[] ParseFloatList(string text)
    {
        Log.Debug("[XamlLoader] ParseFloatList entered with text={Text}", text);
        if (!TryParseFloatList(text.AsSpan(), out var result))
        {
            Log.Warning("[XamlLoader] ParseFloatList failed: TryParseFloatList returned false for text='{Text}'", text);
            throw CreateXamlException($"Value list '{text}' is not valid.");
        }

        Log.Debug("[XamlLoader] ParseFloatList returning {Count} values", result.Length);
        return result;
    }


    private static bool TryParseFloatList(string text, out float[] result)
    {
        Log.Debug("[XamlLoader] TryParseFloatList (string overload) entered with text={Text}", text);
        return TryParseFloatList(text.AsSpan(), out result);
    }


    private static bool TryParseFloatList(ReadOnlySpan<char> text, out float[] result)
    {
        Log.Debug("[XamlLoader] TryParseFloatList entered");
        float[]? buffer = null;
        var count = 0;
        var index = 0;
        while (TryReadNextFloatToken(text, ref index, out var token))
        {
            Log.Debug("[XamlLoader] TryParseFloatList parsing token={Token}", token.ToString());
            if (!float.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed))
            {
                Log.Debug("[XamlLoader] TryParseFloatList failed: Could not parse token '{Token}' as float", token.ToString());
                result = Array.Empty<float>();
                return false;
            }

            if (buffer == null)
            {
                Log.Debug("[XamlLoader] TryParseFloatList allocating new buffer of size 4");
                buffer = new float[4];
            }
            else if (count == buffer.Length)
            {
                Log.Debug("[XamlLoader] TryParseFloatList resizing buffer from {OldSize} to {NewSize}", buffer.Length, buffer.Length * 2);
                Array.Resize(ref buffer, buffer.Length * 2);
            }

            buffer[count] = parsed;
            count++;
        }

        Log.Debug("[XamlLoader] TryParseFloatList loop complete, count={Count}", count);
        if (count == 0 || buffer == null)
        {
            Log.Debug("[XamlLoader] TryParseFloatList returning false: count={Count}, buffer=null", count, buffer == null);
            result = Array.Empty<float>();
            return false;
        }

        if (count == buffer.Length)
        {
            Log.Debug("[XamlLoader] TryParseFloatList returning buffer as-is with length {Length}", buffer.Length);
            result = buffer;
            return true;
        }

        result = new float[count];
        Array.Copy(buffer, result, count);
        Log.Debug("[XamlLoader] TryParseFloatList returning trimmed array with length {Length}", count);
        return true;
    }


    private static bool TryReadNextFloatToken(ReadOnlySpan<char> text, ref int index, out ReadOnlySpan<char> token)
    {
        Log.Debug("[XamlLoader] TryReadNextFloatToken entered with text length={Length}, index={Index}", text.Length, index);
        while (index < text.Length && (char.IsWhiteSpace(text[index]) || text[index] == ','))
        {
            index++;
        }

        if (index >= text.Length)
        {
            Log.Debug("[XamlLoader] TryReadNextFloatToken returning false: index >= text.Length");
            token = default;
            return false;
        }

        var start = index;
        while (index < text.Length && !char.IsWhiteSpace(text[index]) && text[index] != ',')
        {
            index++;
        }

        token = text[start..index];
        Log.Debug("[XamlLoader] TryReadNextFloatToken returning true with token={Token}", token.ToString());
        return true;
    }


    private static byte ParseHexByte(ReadOnlySpan<char> hex)
    {
        Log.Debug("[XamlLoader] ParseHexByte entered with hex={Hex}", hex.ToString());
        var result = byte.Parse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture);
        Log.Debug("[XamlLoader] ParseHexByte returning {Result}", result);
        return result;
    }


    private static IReadOnlyDictionary<string, Color> BuildNamedColorMap()
    {
        Log.Debug("[XamlLoader] BuildNamedColorMap entered");
        var map = new Dictionary<string, Color>(StringComparer.OrdinalIgnoreCase);
        foreach (var property in typeof(Color).GetProperties(BindingFlags.Public | BindingFlags.Static))
        {
            if (property.PropertyType == typeof(Color) &&
                property.CanRead &&
                property.GetIndexParameters().Length == 0)
            {
                Log.Debug("[XamlLoader] BuildNamedColorMap adding named color: {ColorName}", property.Name);
                map[property.Name] = (Color)property.GetValue(null)!;
            }
        }

        Log.Debug("[XamlLoader] BuildNamedColorMap returning map with {Count} entries", map.Count);
        return map;
    }


    private static TEnum ParseEnumValue<TEnum>(string rawValue)
        where TEnum : struct, Enum
    {
        Log.Debug("[XamlLoader] ParseEnumValue<TEnum> entered with rawValue={RawValue}", rawValue);
        var result = (TEnum)ParseEnumValue(rawValue, typeof(TEnum));
        Log.Debug("[XamlLoader] ParseEnumValue<TEnum> returning {Result}", result);
        return result;
    }


    private static object ParseEnumValue(string rawValue, Type enumType)
    {
        Log.Debug("[XamlLoader] ParseEnumValue entered with rawValue={RawValue}, enumType={EnumType}", rawValue, enumType.Name);
        var trimmed = rawValue.Trim();
        var values = EnumValueCache.GetOrAdd(enumType, static type =>
        {
            Log.Debug("[XamlLoader] ParseEnumValue building enum cache for type {Type}", type.Name);
            var names = Enum.GetNames(type);
            var rawValues = Enum.GetValues(type);
            var map = new Dictionary<string, object>(names.Length, StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < names.Length; i++)
            {
                map[names[i]] = rawValues.GetValue(i)!;
            }

            return map;
        });

        if (values.TryGetValue(trimmed, out var value))
        {
            Log.Debug("[XamlLoader] ParseEnumValue found value in cache: {Value}", value);
            return value;
        }

        Log.Debug("[XamlLoader] ParseEnumValue using Enum.Parse for value: {RawValue}", rawValue);
        return Enum.Parse(enumType, rawValue, ignoreCase: true);
    }


}
