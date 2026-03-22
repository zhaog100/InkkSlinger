using System;
using System.Globalization;
using Microsoft.Xna.Framework;
using InkkSlinger.Logging;

namespace InkkSlinger;

public sealed class KeySpline : IEasingFunction
{
    private static readonly Serilog.ILogger Log = Logger.GetFor<KeySpline>();

    public KeySpline()
        : this(new Vector2(0f, 0f), new Vector2(1f, 1f))
    {
        Log.Debug("[KeySpline] Default constructor: using identity control points (0,0) and (1,1)");
    }

    public KeySpline(Vector2 controlPoint1, Vector2 controlPoint2)
    {
        ControlPoint1 = controlPoint1;
        ControlPoint2 = controlPoint2;
        Log.Debug("[KeySpline] Constructor: controlPoint1={ControlPoint1}, controlPoint2={ControlPoint2}", controlPoint1, controlPoint2);
    }

    public Vector2 ControlPoint1 { get; set; }

    public Vector2 ControlPoint2 { get; set; }

    public float Ease(float normalizedTime)
    {
        Log.Debug("[KeySpline] Ease called: normalizedTime={NormalizedTime}", normalizedTime);

        var x = Math.Clamp(normalizedTime, 0f, 1f);
        if (x != normalizedTime)
        {
            Log.Debug("[KeySpline] Ease: normalizedTime clamped from {Original} to {Clamped}", normalizedTime, x);
        }

        var t = SolveCurveX(x);
        var result = Math.Clamp(SampleCurveY(t), 0f, 1f);
        Log.Debug("[KeySpline] Ease returning: result={Result}", result);
        return result;
    }

    public static KeySpline Parse(string text)
    {
        Log.Debug("[KeySpline] Parse called: text={Text}", text);

        if (string.IsNullOrWhiteSpace(text))
        {
            Log.Error("[KeySpline] Parse: text is null or whitespace, throwing FormatException");
            throw new FormatException("KeySpline cannot be empty.");
        }

        var parts = text.Trim().Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);
        if (parts.Length != 2)
        {
            Log.Error("[KeySpline] Parse: expected 2 parts but got {Count}, throwing FormatException", parts.Length);
            throw new FormatException("KeySpline must be 'x1,y1 x2,y2'.");
        }

        Log.Debug("[KeySpline] Parse: parsing control point 1 from '{Part}'", parts[0]);
        var cp1 = ParsePoint(parts[0]);

        Log.Debug("[KeySpline] Parse: parsing control point 2 from '{Part}'", parts[1]);
        var cp2 = ParsePoint(parts[1]);

        Log.Information("[KeySpline] Parse: successfully parsed KeySpline with cp1={ControlPoint1}, cp2={ControlPoint2}", cp1, cp2);
        return new KeySpline(cp1, cp2);
    }

    private static Vector2 ParsePoint(string token)
    {
        Log.Debug("[KeySpline] ParsePoint called: token={Token}", token);

        var pair = token.Split(',');
        if (pair.Length != 2)
        {
            Log.Error("[KeySpline] ParsePoint: token '{Token}' does not have 2 components, throwing FormatException", token);
            throw new FormatException("KeySpline control point must be 'x,y'.");
        }

        Log.Debug("[KeySpline] ParsePoint: parsing x='{X}' and y='{Y}'", pair[0], pair[1]);
        var x = float.Parse(pair[0], CultureInfo.InvariantCulture);
        var y = float.Parse(pair[1], CultureInfo.InvariantCulture);

        Log.Debug("[KeySpline] ParsePoint: parsed Vector2({X}, {Y})", x, y);
        return new Vector2(x, y);
    }

    private float SolveCurveX(float x)
    {
        Log.Debug("[KeySpline] SolveCurveX called: x={X}", x);

        var x1 = Math.Clamp(ControlPoint1.X, 0f, 1f);
        var x2 = Math.Clamp(ControlPoint2.X, 0f, 1f);
        Log.Debug("[KeySpline] SolveCurveX: clamped control points x1={X1}, x2={X2}", x1, x2);

        // Newton-Raphson for fast convergence.
        var t = x;
        for (var i = 0; i < 8; i++)
        {
            Log.Debug("[KeySpline] SolveCurveX Newton-Raphson iteration {Iteration}: t={T}", i, t);

            var currentX = SampleCurve(t, x1, x2) - x;
            var derivative = SampleCurveDerivative(t, x1, x2);

            if (MathF.Abs(currentX) < 1e-6f || MathF.Abs(derivative) < 1e-6f)
            {
                Log.Debug("[KeySpline] SolveCurveX Newton-Raphson converged at iteration {Iteration}", i);
                break;
            }

            t -= currentX / derivative;
            t = Math.Clamp(t, 0f, 1f);
        }

        // Bisection fallback for stability.
        var lower = 0f;
        var upper = 1f;
        for (var i = 0; i < 12; i++)
        {
            Log.Debug("[KeySpline] SolveCurveX bisection iteration {Iteration}: lower={Lower}, upper={Upper}, t={T}", i, lower, upper, t);

            var currentX = SampleCurve(t, x1, x2);
            if (MathF.Abs(currentX - x) < 1e-6f)
            {
                Log.Debug("[KeySpline] SolveCurveX bisection converged at iteration {Iteration}", i);
                break;
            }

            if (currentX < x)
            {
                lower = t;
                Log.Debug("[KeySpline] SolveCurveX: currentX < x, updating lower={Lower}", lower);
            }
            else
            {
                upper = t;
                Log.Debug("[KeySpline] SolveCurveX: currentX >= x, updating upper={Upper}", upper);
            }

            t = (lower + upper) * 0.5f;
        }

        Log.Debug("[KeySpline] SolveCurveX returning: t={T}", t);
        return t;
    }

    private float SampleCurveY(float t)
    {
        Log.Debug("[KeySpline] SampleCurveY called: t={T}", t);

        var y1 = Math.Clamp(ControlPoint1.Y, 0f, 1f);
        var y2 = Math.Clamp(ControlPoint2.Y, 0f, 1f);
        Log.Debug("[KeySpline] SampleCurveY: clamped control points y1={Y1}, y2={Y2}", y1, y2);

        var result = SampleCurve(t, y1, y2);
        Log.Debug("[KeySpline] SampleCurveY returning: result={Result}", result);
        return result;
    }

    private static float SampleCurve(float t, float p1, float p2)
    {
        Log.Debug("[KeySpline] SampleCurve called: t={T}, p1={P1}, p2={P2}", t, p1, p2);

        var u = 1f - t;
        var result = (3f * u * u * t * p1) + (3f * u * t * t * p2) + (t * t * t);
        Log.Debug("[KeySpline] SampleCurve returning: result={Result}", result);
        return result;
    }

    private static float SampleCurveDerivative(float t, float p1, float p2)
    {
        Log.Debug("[KeySpline] SampleCurveDerivative called: t={T}, p1={P1}, p2={P2}", t, p1, p2);

        var u = 1f - t;
        var result = (3f * u * u * p1) + (6f * u * t * (p2 - p1)) + (3f * t * t * (1f - p2));
        Log.Debug("[KeySpline] SampleCurveDerivative returning: result={Result}", result);
        return result;
    }
}