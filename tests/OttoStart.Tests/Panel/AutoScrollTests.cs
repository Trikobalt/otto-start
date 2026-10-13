using System.Windows;
using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

public class AutoScrollTests
{
    private const double Width = 640;
    private const double Height = 400;

    [Theory]
    [InlineData(200)]
    [InlineData(40)]   // the inner end of the top zone: not yet
    [InlineData(360)]  // the inner end of the bottom zone: not yet
    public void Middle_DoesNotScroll(double y) => Assert.Equal(0, AutoScroll.Step(new Point(100, y), Width, Height));

    [Fact]
    public void NearTheTop_ScrollsUp_FasterTowardsTheEdge()
    {
        var inner = AutoScroll.Step(new Point(100, 39), Width, Height);
        var half = AutoScroll.Step(new Point(100, 20), Width, Height);
        var edge = AutoScroll.Step(new Point(100, 0), Width, Height);
        Assert.True(inner < 0 && half < inner && edge < half);
        Assert.Equal(-AutoScroll.MaxStep, edge);
        Assert.InRange(inner, -1.5, -1);
    }

    [Fact]
    public void NearTheBottom_ScrollsDown_FasterTowardsTheEdge()
    {
        var inner = AutoScroll.Step(new Point(100, 361), Width, Height);
        var edge = AutoScroll.Step(new Point(100, 400), Width, Height);
        Assert.True(inner > 0 && edge > inner);
        Assert.Equal(AutoScroll.MaxStep, edge);
    }

    [Theory]
    [InlineData(-10, -8)]  // above the body (over the header row): full speed up
    [InlineData(-40, -8)]
    [InlineData(-41, 0)]   // further out: nothing
    [InlineData(420, 8)]   // below the body: full speed down
    [InlineData(441, 0)]
    public void JustOutside_ScrollsAtFullSpeed_FarOutside_Not(double y, double expected) =>
        Assert.Equal(expected, AutoScroll.Step(new Point(100, y), Width, Height));

    [Theory]
    [InlineData(-1)]
    [InlineData(641)]
    public void OutsideTheBodysWidth_DoesNotScroll(double x) => Assert.Equal(0, AutoScroll.Step(new Point(x, 5), Width, Height));

    [Fact]
    public void AShortViewport_SplitsItsZones()
    {
        // 50 high: each zone is 25, so the middle doesn't scroll and the halves go opposite ways.
        Assert.Equal(0, AutoScroll.Step(new Point(10, 25), Width, 50));
        Assert.True(AutoScroll.Step(new Point(10, 10), Width, 50) < 0);
        Assert.True(AutoScroll.Step(new Point(10, 40), Width, 50) > 0);
    }

    [Fact]
    public void NoViewport_DoesNotScroll()
    {
        Assert.Equal(0, AutoScroll.Step(new Point(10, 0), 0, 0));
        Assert.Equal(0, AutoScroll.Step(new Point(10, 0), Width, 0));
    }
}
