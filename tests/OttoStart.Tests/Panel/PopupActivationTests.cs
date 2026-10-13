using OttoStart.Host;
using OttoStart.Panel;
using OttoStart.Tests.Host;

namespace OttoStart.Tests.Panel;

public class PopupActivationTests
{
    private static readonly IntPtr Popup = new(0x100);
    private static readonly IntPtr PanelHwnd = new(0x200);
    private static readonly IntPtr Elsewhere = new(0x300);

    private readonly ManualClock _clock = new();
    private readonly ToggleGuard _guard;
    private readonly PanelToggle _toggle;

    public PopupActivationTests()
    {
        _guard = new ToggleGuard(_clock);
        _toggle = new PanelToggle(_guard);
        _toggle.OnToggle(); // open
    }

    /// <summary>What PopupController does with an outcome (CloseMenu = the panel's deactivate-close).</summary>
    private PanelCommand Apply(ActivationOutcome outcome) =>
        outcome == ActivationOutcome.CloseMenu ? _toggle.OnDeactivated() : PanelCommand.None;

    [Theory]
    [InlineData(0x100, ForegroundOwner.Popup)]
    [InlineData(0x200, ForegroundOwner.Panel)]
    [InlineData(0x300, ForegroundOwner.Other)]
    [InlineData(0, ForegroundOwner.None)]
    public void Classify(int foreground, ForegroundOwner expected) =>
        Assert.Equal(expected, PopupActivation.Classify(new IntPtr(foreground), Popup, PanelHwnd));

    [Theory]
    [InlineData(ForegroundOwner.Popup, true, ActivationOutcome.Nothing)]
    [InlineData(ForegroundOwner.Popup, false, ActivationOutcome.Nothing)]
    [InlineData(ForegroundOwner.Panel, true, ActivationOutcome.ClosePopup)]
    [InlineData(ForegroundOwner.Panel, false, ActivationOutcome.Nothing)]
    [InlineData(ForegroundOwner.Other, true, ActivationOutcome.CloseMenu)]
    [InlineData(ForegroundOwner.Other, false, ActivationOutcome.CloseMenu)]
    [InlineData(ForegroundOwner.None, true, ActivationOutcome.CloseMenu)]
    public void Decide(ForegroundOwner foreground, bool popupOpen, ActivationOutcome expected) =>
        Assert.Equal(expected, PopupActivation.Decide(foreground, popupOpen));

    [Theory]
    [InlineData(false, false, false)]
    [InlineData(true, false, true)]
    [InlineData(false, true, true)]
    [InlineData(true, true, true)]
    public void PanelDeactivated_IsDeferredWhileAPopupIsOpenOrACheckIsPending(bool open, bool pending, bool defer) =>
        Assert.Equal(defer, PopupActivation.ShouldDefer(open, pending));

    [Fact]
    public void PopupTakesActivation_PanelStaysOpen_GuardUntouched()
    {
        var outcome = PopupActivation.Decide(PopupActivation.Classify(Popup, Popup, PanelHwnd), popupOpen: true);
        Assert.Equal(PanelCommand.None, Apply(outcome));
        Assert.True(_toggle.IsOpen);
        Assert.True(_guard.ShouldToggle()); // not marked
    }

    [Fact]
    public void ClickInsideThePanel_ClosesOnlyThePopup_GuardUntouched()
    {
        var outcome = PopupActivation.Decide(PopupActivation.Classify(PanelHwnd, Popup, PanelHwnd), popupOpen: true);
        Assert.Equal(ActivationOutcome.ClosePopup, outcome);
        Assert.Equal(PanelCommand.None, Apply(outcome));
        Assert.True(_toggle.IsOpen);
        Assert.True(_guard.ShouldToggle());
    }

    [Fact]
    public void PinClickWithAPopupOpen_ClosesTheMenu_AndTheFollowingSignalStaysClosed()
    {
        var outcome = PopupActivation.Decide(PopupActivation.Classify(Elsewhere, Popup, PanelHwnd), popupOpen: true);
        Assert.Equal(PanelCommand.Hide, Apply(outcome));
        _clock.Advance(TimeSpan.FromMilliseconds(120));
        Assert.False(_guard.ShouldToggle()); // the taskbar click's signal is ignored
        Assert.False(_toggle.IsOpen);
    }

    [Fact]
    public void NoForegroundWindow_CountsAsElsewhere()
    {
        var outcome = PopupActivation.Decide(PopupActivation.Classify(IntPtr.Zero, Popup, PanelHwnd), popupOpen: true);
        Assert.Equal(PanelCommand.Hide, Apply(outcome));
        Assert.False(_guard.ShouldToggle());
    }

    [Fact]
    public void DeliberateCloseThenCheck_PanelForeground_Nothing()
    {
        // Esc: the panel is re-activated before the popup hides; the popup's deferred check finds no popup open.
        var outcome = PopupActivation.Decide(ForegroundOwner.Panel, popupOpen: false);
        Assert.Equal(ActivationOutcome.Nothing, outcome);
        Assert.True(_toggle.IsOpen);
    }

    [Fact]
    public void CloseMenu_WhenThePanelAlreadyClosed_DoesNotMarkTheGuard()
    {
        _toggle.OnEscape();
        Assert.Equal(PanelCommand.None, Apply(ActivationOutcome.CloseMenu));
        Assert.True(_guard.ShouldToggle());
    }
}
