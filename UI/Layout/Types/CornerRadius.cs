using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public readonly struct CornerRadius
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CornerRadius>();

    public CornerRadius(float uniformRadius)
        : this(uniformRadius, uniformRadius, uniformRadius, uniformRadius)
    {
        Log.Debug("[CornerRadius] Constructed with uniform radius={UniformRadius}", uniformRadius);
    }

    public CornerRadius(float topLeft, float topRight, float bottomRight, float bottomLeft)
    {
        TopLeft = topLeft;
        TopRight = topRight;
        BottomRight = bottomRight;
        BottomLeft = bottomLeft;
        Log.Debug("[CornerRadius] Constructed with topLeft={TopLeft} topRight={TopRight} bottomRight={BottomRight} bottomLeft={BottomLeft}",
            topLeft, topRight, bottomRight, bottomLeft);
    }

    public float TopLeft { get; }

    public float TopRight { get; }

    public float BottomRight { get; }

    public float BottomLeft { get; }

    public static CornerRadius Empty => new(0f);

    public CornerRadius ClampNonNegative()
    {
        Log.Debug("[CornerRadius] ClampNonNegative called - TopLeft={TopLeft} TopRight={TopRight} BottomRight={BottomRight} BottomLeft={BottomLeft}",
            TopLeft, TopRight, BottomRight, BottomLeft);

        var needsClamping = TopLeft < 0f || TopRight < 0f || BottomRight < 0f || BottomLeft < 0f;
        if (needsClamping)
        {
            Log.Information("[CornerRadius] ClampNonNegative - clamping negative values");
        }

        var result = new CornerRadius(
            MathF.Max(0f, TopLeft),
            MathF.Max(0f, TopRight),
            MathF.Max(0f, BottomRight),
            MathF.Max(0f, BottomLeft));

        Log.Debug("[CornerRadius] ClampNonNegative returning TopLeft={TopLeft} TopRight={TopRight} BottomRight={BottomRight} BottomLeft={BottomLeft}",
            result.TopLeft, result.TopRight, result.BottomRight, result.BottomLeft);
        return result;
    }

    public static implicit operator CornerRadius(float uniformRadius)
    {
        Log.Debug("[CornerRadius] Implicit conversion from float uniformRadius={UniformRadius}", uniformRadius);
        var result = new CornerRadius(uniformRadius);
        Log.Information("[CornerRadius] Implicit conversion completed to CornerRadius with uniform radius={UniformRadius}", uniformRadius);
        return result;
    }
}
