using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

public class RightReleaseSwallowTests
{
    private readonly RightReleaseSwallow _swallow = new();

    [Fact]
    public void RightPressThatClosedAPopup_SwallowsItsRelease_Once()
    {
        _swallow.OnPress(closedPopup: true, isRightButton: true);
        Assert.True(_swallow.OnRightRelease());
        Assert.False(_swallow.OnRightRelease()); // the next right-click opens a menu
    }

    [Theory]
    [InlineData(false, true)]
    [InlineData(true, false)]
    [InlineData(false, false)]
    public void OtherPresses_DoNotArm(bool closedPopup, bool right)
    {
        _swallow.OnPress(closedPopup, right);
        Assert.False(_swallow.OnRightRelease());
    }

    [Fact]
    public void ReleaseOffThePanel_NeverSeen_TheNextPressClearsIt()
    {
        _swallow.OnPress(closedPopup: true, isRightButton: true);
        // ... released over another window; the panel never sees it ...
        _swallow.OnPress(closedPopup: false, isRightButton: true); // the next right-click on a tile
        Assert.False(_swallow.OnRightRelease());
    }

    [Fact]
    public void PanelHide_ClearsIt()
    {
        _swallow.OnPress(closedPopup: true, isRightButton: true);
        _swallow.Reset();
        Assert.False(_swallow.IsArmed);
        Assert.False(_swallow.OnRightRelease());
    }
}
