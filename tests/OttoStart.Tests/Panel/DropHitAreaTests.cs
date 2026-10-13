using System.Windows;
using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

public class DropHitAreaTests
{
    private static readonly Size Grid = new(640, 170); // two tile rows

    [Fact]
    public void GridFullyVisible_TheWholeGridCounts()
    {
        var viewport = new Rect(-18, -50, 676, 1300);
        Assert.True(DropHitArea.Contains(Grid, viewport, new Point(10, 10)));
        Assert.True(DropHitArea.Contains(Grid, viewport, new Point(630, 160)));
        Assert.False(DropHitArea.Contains(Grid, viewport, new Point(10, 171)));
        Assert.False(DropHitArea.Contains(Grid, viewport, new Point(-1, 10)));
    }

    [Fact]
    public void GridScrolledUnderTheHeader_TheClippedPartDoesNotCount()
    {
        // Review step 12, finding 2: the body is scrolled so the first row straddles the viewport's top (grid y 40). A cursor
        // above the viewport (over the search field) is inside the grid's rect but not a target.
        var viewport = new Rect(-18, 40, 676, 1000);
        Assert.False(DropHitArea.Contains(Grid, viewport, new Point(100, 20)));
        Assert.False(DropHitArea.Contains(Grid, viewport, new Point(100, 39.9)));
        Assert.True(DropHitArea.Contains(Grid, viewport, new Point(100, 40)));
        Assert.True(DropHitArea.Contains(Grid, viewport, new Point(100, 120)));
    }

    [Fact]
    public void GridBelowTheViewport_OnlyItsVisibleTopCounts()
    {
        var viewport = new Rect(-18, -900, 676, 1000); // viewport ends at grid y 100
        Assert.True(DropHitArea.Contains(Grid, viewport, new Point(100, 99)));
        Assert.False(DropHitArea.Contains(Grid, viewport, new Point(100, 101)));
    }

    [Fact]
    public void GridScrolledOutOfView_NothingCounts()
    {
        var viewport = new Rect(-18, 400, 676, 1000);
        Assert.False(DropHitArea.Contains(Grid, viewport, new Point(100, 100)));
        Assert.False(DropHitArea.Contains(Grid, viewport, new Point(100, 450)));
    }
}
