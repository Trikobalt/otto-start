using System.Windows;
using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

public class DragGestureTests
{
    private const double Min = 4; // SystemParameters.MinimumHorizontal/VerticalDragDistance on a default system

    private readonly object _tile = new();

    [Theory]
    [InlineData(3, 0, false)]
    [InlineData(-3, 3, false)]
    [InlineData(3.9, -3.9, false)]
    [InlineData(4, 0, true)]
    [InlineData(-4, 0, true)]
    [InlineData(0, 4, true)]
    [InlineData(0, -5, true)]
    [InlineData(10, 10, true)]
    public void Exceeds_EitherAxisAtItsMinimum(double dx, double dy, bool expected) =>
        Assert.Equal(expected, DragGesture.Exceeds(new Point(100, 100), new Point(100 + dx, 100 + dy), Min, Min));

    [Fact]
    public void Exceeds_UsesEachAxisOwnMinimum()
    {
        Assert.False(DragGesture.Exceeds(new Point(0, 0), new Point(5, 0), 6, 2));
        Assert.True(DragGesture.Exceeds(new Point(0, 0), new Point(0, 2), 6, 2));
    }

    [Fact]
    public void SmallMovesThenRelease_IsAClick()
    {
        var gesture = new DragGesture();
        gesture.Press(new Point(10, 10), _tile);
        Assert.Null(gesture.Move(new Point(12, 11), buttonDown: true, Min, Min));
        Assert.Null(gesture.Move(new Point(8, 13), buttonDown: true, Min, Min));
        Assert.True(gesture.IsArmed);
        gesture.Reset(); // the release
        Assert.False(gesture.IsArmed);
        Assert.Null(gesture.Move(new Point(40, 40), buttonDown: true, Min, Min));
    }

    [Fact]
    public void MovingTheDistance_StartsTheDragOnce()
    {
        var gesture = new DragGesture();
        gesture.Press(new Point(10, 10), _tile);
        Assert.Same(_tile, gesture.Move(new Point(14, 10), buttonDown: true, Min, Min));
        Assert.False(gesture.IsArmed);
        Assert.Null(gesture.Move(new Point(30, 10), buttonDown: true, Min, Min));
    }

    [Fact]
    public void AMoveWithTheButtonUp_ForgetsThePress()
    {
        var gesture = new DragGesture();
        gesture.Press(new Point(10, 10), _tile);
        Assert.Null(gesture.Move(new Point(30, 30), buttonDown: false, Min, Min));
        Assert.False(gesture.IsArmed);
        Assert.Null(gesture.Move(new Point(60, 60), buttonDown: true, Min, Min));
    }

    [Fact]
    public void NoPress_NoDrag()
    {
        var gesture = new DragGesture();
        Assert.Null(gesture.Move(new Point(50, 50), buttonDown: true, Min, Min));
    }

    [Fact]
    public void ANewPress_StartsOverFromItsOwnPoint()
    {
        var gesture = new DragGesture();
        var other = new object();
        gesture.Press(new Point(0, 0), _tile);
        gesture.Press(new Point(100, 100), other);
        Assert.Null(gesture.Move(new Point(102, 100), buttonDown: true, Min, Min));
        Assert.Same(other, gesture.Move(new Point(104, 100), buttonDown: true, Min, Min));
    }
}
