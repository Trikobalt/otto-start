using System.Windows.Media.Animation;

namespace OttoStart.Theme;

/// <summary>
/// CSS <c>cubic-bezier(x1, y1, x2, y2)</c> timing as a WPF easing function. The handoff's opening animation
/// uses <c>cubic-bezier(0.2, 0.7, 0.3, 1)</c> (<see cref="PanelOpen"/>); this reproduces it exactly instead of
/// approximating it with <c>CubicEase</c>.
/// </summary>
public sealed class CubicBezierEase : IEasingFunction
{
    public static readonly CubicBezierEase PanelOpen = new(0.2, 0.7, 0.3, 1);

    private readonly double _x1, _y1, _x2, _y2;

    public CubicBezierEase(double x1, double y1, double x2, double y2)
    {
        if (x1 is < 0 or > 1 || x2 is < 0 or > 1)
            throw new ArgumentOutOfRangeException(nameof(x1), "x control points must be within [0, 1].");
        (_x1, _y1, _x2, _y2) = (x1, y1, x2, y2);
    }

    /// <summary>Progress (y) at normalized time (x).</summary>
    public double Ease(double normalizedTime)
    {
        if (normalizedTime <= 0)
            return 0;
        if (normalizedTime >= 1)
            return 1;
        return Bezier(SolveT(normalizedTime), _y1, _y2);
    }

    /// <summary>The curve parameter t with x(t) = <paramref name="x"/>: Newton steps, then bisection if needed.</summary>
    private double SolveT(double x)
    {
        var t = x;
        for (var i = 0; i < 8; i++)
        {
            var error = Bezier(t, _x1, _x2) - x;
            if (Math.Abs(error) < 1e-7)
                return t;
            var slope = Slope(t, _x1, _x2);
            if (Math.Abs(slope) < 1e-6)
                break;
            t -= error / slope;
        }

        double low = 0, high = 1;
        t = x;
        for (var i = 0; i < 50; i++)
        {
            var value = Bezier(t, _x1, _x2);
            if (Math.Abs(value - x) < 1e-7)
                break;
            if (value < x)
                low = t;
            else
                high = t;
            t = (low + high) / 2;
        }

        return t;
    }

    // One coordinate of the curve from (0,0) to (1,1) with control points p1, p2.
    private static double Bezier(double t, double p1, double p2)
    {
        var u = 1 - t;
        return 3 * u * u * t * p1 + 3 * u * t * t * p2 + t * t * t;
    }

    private static double Slope(double t, double p1, double p2)
    {
        var u = 1 - t;
        return 3 * u * u * p1 + 6 * u * t * (p2 - p1) + 3 * t * t * (1 - p2);
    }
}
