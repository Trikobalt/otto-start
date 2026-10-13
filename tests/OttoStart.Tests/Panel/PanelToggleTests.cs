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
}
