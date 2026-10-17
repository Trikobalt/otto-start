using OttoStart.Host;
using OttoStart.Panel;
using OttoStart.Tests.Host;

namespace OttoStart.Tests.Panel;

public class PanelToggleTests
{
    private readonly ManualClock _clock = new();
    private readonly ToggleGuard _guard;
    private readonly PanelToggle _toggle;

    public PanelToggleTests()
    {
        _guard = new ToggleGuard(_clock);
        _toggle = new PanelToggle(_guard);
    }

    /// <summary>What the host does with a signal: the guard first, then the toggle.</summary>
    private PanelCommand Signal() => _guard.ShouldToggle() ? _toggle.OnToggle() : PanelCommand.None;

    [Fact]
    public void Toggle_OpensThenCloses()
    {
        Assert.False(_toggle.IsOpen);
        Assert.Equal(PanelCommand.Show, Signal());
        Assert.True(_toggle.IsOpen);
        Assert.Equal(PanelCommand.Hide, Signal());
        Assert.False(_toggle.IsOpen);
        Assert.Equal(PanelCommand.Show, Signal());
    }

    [Fact]
    public void ClickingThePinWhileOpen_DeactivateHides_AndTheFollowingSignalStaysClosed()
    {
        Signal();
        Assert.Equal(PanelCommand.Hide, _toggle.OnDeactivated()); // the click on the taskbar deactivates first
        _clock.Advance(TimeSpan.FromMilliseconds(120));               // then the second process signals
        Assert.Equal(PanelCommand.None, Signal());
        Assert.False(_toggle.IsOpen);

        _clock.Advance(TimeSpan.FromSeconds(2));                      // the next click opens again
        Assert.Equal(PanelCommand.Show, Signal());
    }

    [Fact]
    public void ClickingElsewhere_ThenThePinLater_Opens()
    {
        Signal();
        _toggle.OnDeactivated();
        _clock.Advance(TimeSpan.FromMilliseconds(301));
        Assert.Equal(PanelCommand.Show, Signal());
    }

    [Theory]
    [InlineData("esc")]
    [InlineData("launch")]
    public void EscAndLaunch_Close_WithoutArmingTheGuard(string how)
    {
        Signal();
        Assert.Equal(PanelCommand.Hide, how == "esc" ? _toggle.OnEscape() : _toggle.OnLaunched());
        Assert.False(_toggle.IsOpen);

        // WPF raises Deactivated while hiding the active window: already closed, so ignored.
        Assert.Equal(PanelCommand.None, _toggle.OnDeactivated());

        // A click on the pin right away opens the panel again.
        _clock.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal(PanelCommand.Show, Signal());
    }

    [Fact]
    public void ToggleHide_ThenDeactivated_IsIgnored_AndDoesNotArmTheGuard()
    {
        Signal();
        Assert.Equal(PanelCommand.Hide, Signal());
        Assert.Equal(PanelCommand.None, _toggle.OnDeactivated());
        Assert.Equal(PanelCommand.Show, Signal());
    }

    [Fact]
    public void ClosedPanel_CloseEventsDoNothing()
    {
        Assert.Equal(PanelCommand.None, _toggle.OnDeactivated());
        Assert.Equal(PanelCommand.None, _toggle.OnEscape());
        Assert.Equal(PanelCommand.None, _toggle.OnLaunched());
        Assert.True(_guard.ShouldToggle()); // nothing armed it
    }

    [Theory]
    [InlineData(true, 3, 3, true)]    // launched, same open: close
    [InlineData(false, 3, 3, false)]  // failed launch: the menu stays open
    [InlineData(true, 3, 4, false)]   // closed and reopened while launching: keep the new open
    [InlineData(false, 3, 4, false)]
    public void ShouldCloseAfterLaunch(bool launched, int opensAtLaunch, int opensNow, bool expected) =>
        Assert.Equal(expected, PanelToggle.ShouldCloseAfterLaunch(launched, opensAtLaunch, opensNow));

    [Theory]
    [InlineData(0, false, true)]  // never opened: the launcher start opens it
    [InlineData(0, true, false)]  // open now (can't happen without an open, but never toggled closed)
    [InlineData(1, false, false)] // a click opened (and closed) it already
    [InlineData(1, true, false)]
    public void ShouldOpenAtStart(int opensSoFar, bool isOpen, bool expected) =>
        Assert.Equal(expected, PanelToggle.ShouldOpenAtStart(opensSoFar, isOpen));

    [Theory]
    [InlineData(1.0, 1.0, false)]     // WPF's spurious event on a resize while open
    [InlineData(1.5, 1.5, false)]
    [InlineData(1.25, 1.2504, false)]
    [InlineData(1.0, 1.5, true)]
    [InlineData(2.0, 1.0, true)]
    [InlineData(1.0, 1.25, true)]
    public void IsDpiChange_IgnoresUnchangedDpi(double oldScale, double newScale, bool expected) =>
        Assert.Equal(expected, PanelToggle.IsDpiChange(oldScale, newScale));
}
