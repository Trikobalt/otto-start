using OttoStart.Theme;

namespace OttoStart.Tests.Theme;

public class CubicBezierEaseTests
{
    [Theory]
    [InlineData(-0.5, 0)]
    [InlineData(0, 0)]
    [InlineData(1, 1)]
    [InlineData(1.5, 1)]
    public void Endpoints(double x, double y) => Assert.Equal(y, CubicBezierEase.PanelOpen.Ease(x));

    [Fact]
    public void LinearCurve_IsIdentity()
    {
        var linear = new CubicBezierEase(0, 0, 1, 1);
        for (var x = 0.0; x <= 1.0; x += 0.05)
            Assert.Equal(x, linear.Ease(x), 5);
    }

    [Fact]
    public void PanelOpen_MatchesTheCurveComputedByBisection()
    {
        for (var x = 0.02; x < 1; x += 0.02)
            Assert.Equal(Reference(0.2, 0.7, 0.3, 1, x), CubicBezierEase.PanelOpen.Ease(x), 5);
    }

    [Fact]
    public void PanelOpen_IsMonotonic_AndFastAtTheStart()
    {
        var previous = 0.0;
        for (var x = 0.01; x <= 1; x += 0.01)
        {
            var y = CubicBezierEase.PanelOpen.Ease(x);
            Assert.True(y >= previous);
            previous = y;
        }

        Assert.True(CubicBezierEase.PanelOpen.Ease(0.25) > 0.6); // an ease-out: most of the motion early
    }

    [Fact]
    public void ControlPointXOutsideZeroToOne_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new CubicBezierEase(1.2, 0, 0.5, 1));

    /// <summary>Independent reference: bisection on x(t), then y(t).</summary>
    private static double Reference(double x1, double y1, double x2, double y2, double x)
    {
        static double B(double t, double p1, double p2) => 3 * (1 - t) * (1 - t) * t * p1 + 3 * (1 - t) * t * t * p2 + t * t * t;
        double lo = 0, hi = 1;
        for (var i = 0; i < 100; i++)
        {
            var mid = (lo + hi) / 2;
            if (B(mid, x1, x2) < x)
                lo = mid;
            else
                hi = mid;
        }

        return B((lo + hi) / 2, y1, y2);
    }
}
