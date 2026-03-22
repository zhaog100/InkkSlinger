using System;
using InkkSlinger.Logging;

namespace InkkSlinger;

public interface IEasingFunction
{
    float Ease(float normalizedTime);
}

public abstract class EasingFunctionBase : IEasingFunction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<EasingFunctionBase>();

    public EasingMode EasingMode { get; set; } = EasingMode.EaseOut;

    public float Ease(float normalizedTime)
    {
        Log.Debug("[EasingFunctionBase] Ease called with normalizedTime={NormalizedTime}", normalizedTime);
        var t = Math.Clamp(normalizedTime, 0f, 1f);
        if (t != normalizedTime)
        {
            Log.Debug("[EasingFunctionBase] normalizedTime clamped from {OriginalNormalizedTime} to {ClampedNormalizedTime}", normalizedTime, t);
        }

        float result;
        switch (EasingMode)
        {
            case EasingMode.EaseIn:
                Log.Debug("[EasingFunctionBase] EasingMode is EaseIn, calling EaseInCore with t={T}", t);
                result = EaseInCore(t);
                break;
            case EasingMode.EaseOut:
                Log.Debug("[EasingFunctionBase] EasingMode is EaseOut, calling EaseInCore with (1 - t)={InverseT}", 1f - t);
                result = 1f - EaseInCore(1f - t);
                break;
            case EasingMode.EaseInOut:
                if (t < 0.5f)
                {
                    Log.Debug("[EasingFunctionBase] EasingMode is EaseInOut, t < 0.5f, calling EaseInCore with t * 2={DoubleT}", t * 2f);
                    result = EaseInCore(t * 2f) * 0.5f;
                }
                else
                {
                    Log.Debug("[EasingFunctionBase] EasingMode is EaseInOut, t >= 0.5f, calling EaseInCore with (1 - t) * 2={InverseDoubleT}", (1f - t) * 2f);
                    result = 1f - EaseInCore((1f - t) * 2f) * 0.5f;
                }
                break;
            default:
                Log.Warning("[EasingFunctionBase] Unknown EasingMode {EasingMode}, returning clamped t={T}", EasingMode, t);
                result = t;
                break;
        }

        Log.Debug("[EasingFunctionBase] Ease returning result={Result}", result);
        return result;
    }

    protected abstract float EaseInCore(float t);
}

public sealed class SineEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<SineEase>();

    protected override float EaseInCore(float t)
    {
        Log.Debug("[SineEase] EaseInCore called with t={T}", t);
        var result = 1f - MathF.Cos(t * MathF.PI * 0.5f);
        Log.Debug("[SineEase] EaseInCore returning result={Result}", result);
        return result;
    }
}

public sealed class QuadraticEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<QuadraticEase>();

    protected override float EaseInCore(float t)
    {
        Log.Debug("[QuadraticEase] EaseInCore called with t={T}", t);
        var result = t * t;
        Log.Debug("[QuadraticEase] EaseInCore returning result={Result}", result);
        return result;
    }
}

public sealed class CubicEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CubicEase>();

    protected override float EaseInCore(float t)
    {
        Log.Debug("[CubicEase] EaseInCore called with t={T}", t);
        var result = t * t * t;
        Log.Debug("[CubicEase] EaseInCore returning result={Result}", result);
        return result;
    }
}

public sealed class QuarticEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<QuarticEase>();

    protected override float EaseInCore(float t)
    {
        Log.Debug("[QuarticEase] EaseInCore called with t={T}", t);
        var result = t * t * t * t;
        Log.Debug("[QuarticEase] EaseInCore returning result={Result}", result);
        return result;
    }
}

public sealed class QuinticEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<QuinticEase>();

    protected override float EaseInCore(float t)
    {
        Log.Debug("[QuinticEase] EaseInCore called with t={T}", t);
        var result = t * t * t * t * t;
        Log.Debug("[QuinticEase] EaseInCore returning result={Result}", result);
        return result;
    }
}

public sealed class CircleEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<CircleEase>();

    protected override float EaseInCore(float t)
    {
        Log.Debug("[CircleEase] EaseInCore called with t={T}", t);
        var result = 1f - MathF.Sqrt(MathF.Max(0f, 1f - (t * t)));
        Log.Debug("[CircleEase] EaseInCore returning result={Result}", result);
        return result;
    }
}

public sealed class ExponentialEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<ExponentialEase>();

    public float Exponent { get; set; } = 2f;

    protected override float EaseInCore(float t)
    {
        Log.Debug("[ExponentialEase] EaseInCore called with t={T}, Exponent={Exponent}", t, Exponent);
        if (t <= 0f)
        {
            Log.Debug("[ExponentialEase] t <= 0, returning 0f (early exit)");
            return 0f;
        }

        var result = (MathF.Exp(Exponent * t) - 1f) / (MathF.Exp(Exponent) - 1f);
        Log.Debug("[ExponentialEase] EaseInCore returning result={Result}", result);
        return result;
    }
}

public sealed class BackEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<BackEase>();

    public float Amplitude { get; set; } = 1f;

    protected override float EaseInCore(float t)
    {
        Log.Debug("[BackEase] EaseInCore called with t={T}, Amplitude={Amplitude}", t, Amplitude);
        var s = Amplitude + 1f;
        var result = (t * t * ((s * t) - Amplitude));
        Log.Debug("[BackEase] EaseInCore returning result={Result}, s={S}", result, s);
        return result;
    }
}

public sealed class BounceEase : EasingFunctionBase
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<BounceEase>();

    protected override float EaseInCore(float t)
    {
        Log.Debug("[BounceEase] EaseInCore called with t={T}", t);
        // Mirrors the out-bounce curve to produce an in-bounce baseline.
        var x = 1f - t;
        float outBounce;
        if (x < (1f / 2.75f))
        {
            Log.Debug("[BounceEase] x < 1/2.75, computing 7.5625 * x * x");
            outBounce = 7.5625f * x * x;
        }
        else if (x < (2f / 2.75f))
        {
            Log.Debug("[BounceEase] x >= 1/2.75 and x < 2/2.75, computing outBounce with offset 1.5/2.75");
            outBounce = 7.5625f * (x - (1.5f / 2.75f)) * (x - (1.5f / 2.75f)) + 0.75f;
        }
        else if (x < (2.5f / 2.75f))
        {
            Log.Debug("[BounceEase] x >= 2/2.75 and x < 2.5/2.75, computing outBounce with offset 2.25/2.75");
            outBounce = 7.5625f * (x - (2.25f / 2.75f)) * (x - (2.25f / 2.75f)) + 0.9375f;
        }
        else
        {
            Log.Debug("[BounceEase] x >= 2.5/2.75, computing outBounce with offset 2.625/2.75");
            outBounce = 7.5625f * (x - (2.625f / 2.75f)) * (x - (2.625f / 2.75f)) + 0.984375f;
        }

        var result = 1f - outBounce;
        Log.Debug("[BounceEase] EaseInCore returning result={Result}", result);
        return result;
    }
}
