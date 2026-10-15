using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

/// <summary>The drag follower's pure math (DECISIONS 2026-10-14 "Drag feel in Pinned").</summary>
public class FollowerPlacementTests
{
    [Theory]
    [InlineData(1.0, 1000, 500, 10, 20, 990, 480)]
    [InlineData(1.25, 1000, 500, 10, 20, 988, 475)]  // 12.5 rounds to 12 (to even), 25
    [InlineData(1.5, 1000, 500, 10, 20, 985, 470)]
    [InlineData(2.0, 1000, 500, 10, 20, 980, 460)]
    [InlineData(1.0, -1500, -100, 17, 0, -1517, -100)] // a monitor left of / above the primary
    public void TopLeft_KeepsTheGrabbedPointUnderTheCursor_InPhysicalPixels(double scale, int x, int y, double grabX, double grabY,
        int expectedX, int expectedY) =>
        Assert.Equal((expectedX, expectedY), FollowerPlacement.TopLeft(x, y, grabX, grabY, scale));

    [Fact]
    public void TopLeft_InvalidScale_TreatedAs100Percent() =>
        Assert.Equal((90, 80), FollowerPlacement.TopLeft(100, 100, 10, 20, 0));

    [Theory]
    [InlineData(34, 34, 1.0, 34, 34)]   // grid tile icon
    [InlineData(34, 34, 1.25, 43, 43)]  // 42.5 → 43
    [InlineData(34, 34, 1.5, 51, 51)]
    [InlineData(32, 32, 2.0, 64, 64)]   // open-folder icon
    [InlineData(0, 0, 1.0, 1, 1)]       // never empty
    public void PixelSize_ScalesAndRoundsUp(double width, double height, double scale, int expectedWidth, int expectedHeight) =>
        Assert.Equal((expectedWidth, expectedHeight), FollowerPlacement.PixelSize(width, height, scale));

    [Fact]
    public void Alpha_SlightlyTranslucentOverPinned_DimmedElsewhere()
    {
        Assert.Equal(204, FollowerPlacement.Alpha(overPinned: true));
        Assert.Equal(76, FollowerPlacement.Alpha(overPinned: false));
        Assert.True(FollowerPlacement.Alpha(false) < FollowerPlacement.Alpha(true));
    }
}
