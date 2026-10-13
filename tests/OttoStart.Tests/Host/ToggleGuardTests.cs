using OttoStart.Host;

namespace OttoStart.Tests.Host;

public class ToggleGuardTests
{
    [Fact]
    public void NoHide_Toggles()
    {
        var guard = new ToggleGuard(new ManualClock());
        Assert.True(guard.ShouldToggle());
        Assert.True(guard.ShouldToggle());
    }

    [Theory]
    [InlineData(0, false)]
    [InlineData(50, false)]
    [InlineData(300, false)]
    [InlineData(301, true)]
    [InlineData(2000, true)]
    public void SignalAfterDeactivateHide_StaysClosedWithinWindow(int ms, bool toggles)
    {
        var clock = new ManualClock();
        var guard = new ToggleGuard(clock);
        guard.NoteDeactivateHide();
        clock.Advance(TimeSpan.FromMilliseconds(ms));
        Assert.Equal(toggles, guard.ShouldToggle());
    }

    [Fact]
    public void SwallowedSignal_UsesUpTheMark_NextClickToggles()
    {
        var clock = new ManualClock();
        var guard = new ToggleGuard(clock);
        guard.NoteDeactivateHide();
        clock.Advance(TimeSpan.FromMilliseconds(100));
        Assert.False(guard.ShouldToggle());
        clock.Advance(TimeSpan.FromMilliseconds(50));
        Assert.True(guard.ShouldToggle());
    }

    [Fact]
    public void LaterHide_RestartsTheWindow()
    {
        var clock = new ManualClock();
        var guard = new ToggleGuard(clock);
        guard.NoteDeactivateHide();
        clock.Advance(TimeSpan.FromSeconds(5));
        guard.NoteDeactivateHide();
        clock.Advance(TimeSpan.FromMilliseconds(200));
        Assert.False(guard.ShouldToggle());
    }

    [Fact]
    public void DefaultWindow_Is300Ms() => Assert.Equal(TimeSpan.FromMilliseconds(300), new ToggleGuard().Window);
}
