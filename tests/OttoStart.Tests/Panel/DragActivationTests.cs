using OttoStart.Host;
using OttoStart.Panel;
using OttoStart.Tests.Host;

namespace OttoStart.Tests.Panel;

public class DragActivationTests
{
    private readonly ManualClock _clock = new();
    private readonly ToggleGuard _guard;
    private readonly PanelToggle _toggle;
    private readonly DragActivation _drag = new();

    public DragActivationTests()
    {
        _guard = new ToggleGuard(_clock);
        _toggle = new PanelToggle(_guard);
        _toggle.OnToggle(); // open
    }

    /// <summary>What PanelController does with the panel's Deactivated.</summary>
    private PanelCommand Deactivated(bool popupOpen = false, bool pending = false) =>
        _drag.OnDeactivated(popupOpen, pending) == DeactivationHandling.Close ? _toggle.OnDeactivated() : PanelCommand.None;

    /// <summary>What PanelController does when the drag ends (the deferred check, run once activation settled).</summary>
    private PanelCommand DragEnded(ForegroundOwner foreground) =>
        _drag.OnDragEnded() && DragActivation.ShouldCloseAfterDrag(_toggle.IsOpen, foreground)
            ? _toggle.OnDeactivated()
            : PanelCommand.None;

    [Fact]
    public void DeactivatedMidDrag_DoesNotHide()
    {
        _drag.OnDragStarted(popupOpen: false);
        Assert.Equal(DeactivationHandling.DeferToDragEnd, _drag.OnDeactivated(false, false));
        Assert.True(_drag.DeactivatedDuringDrag);
        Assert.True(_toggle.IsOpen);
    }

    [Theory]
    [InlineData(ForegroundOwner.Other)]
    [InlineData(ForegroundOwner.None)]
    public void DragEnd_WithAForeignForeground_HidesAsADeactivation(ForegroundOwner foreground)
    {
        _drag.OnDragStarted(false);
        Assert.Equal(PanelCommand.None, Deactivated());

        Assert.Equal(PanelCommand.Hide, DragEnded(foreground));
        Assert.False(_toggle.IsOpen);
        // Reported to the toggle-race guard like any deactivate-close: a pin click's signal right after stays closed.
        Assert.False(_guard.ShouldToggle());
    }

    [Theory]
    [InlineData(ForegroundOwner.Panel)]
    [InlineData(ForegroundOwner.Popup)]
    public void DragEnd_WithOurWindowInTheForeground_Stays(ForegroundOwner foreground)
    {
        _drag.OnDragStarted(false);
        Deactivated();
        Assert.Equal(PanelCommand.None, DragEnded(foreground));
        Assert.True(_toggle.IsOpen);
    }

    [Fact]
    public void DragEnd_PanelAlreadyHidden_DoesNothing()
    {
        _drag.OnDragStarted(false);
        Deactivated();
        _toggle.OnEscape(); // closed meanwhile
        Assert.Equal(PanelCommand.None, DragEnded(ForegroundOwner.Other));
        Assert.False(_toggle.IsOpen);
    }

    [Fact]
    public void DragEnd_WithoutADeactivation_ChecksNothing()
    {
        _drag.OnDragStarted(false);
        Assert.False(_drag.OnDragEnded());
        Assert.True(_toggle.IsOpen);
    }

    [Fact]
    public void ADeactivationFromAnEarlierDrag_IsForgotten()
    {
        _drag.OnDragStarted(false);
        Deactivated();
        _drag.OnDragEnded();
        _drag.OnDragStarted(false);
        Assert.False(_drag.OnDragEnded());
    }

    [Fact]
    public void NoDrag_DeactivatedBehavesAsBefore()
    {
        Assert.Equal(DeactivationHandling.DeferToPopups, _drag.OnDeactivated(popupOpen: true, popupCheckPending: false));
        Assert.Equal(DeactivationHandling.DeferToPopups, _drag.OnDeactivated(popupOpen: false, popupCheckPending: true));
        Assert.Equal(DeactivationHandling.Close, _drag.OnDeactivated(false, false));
        Assert.False(_drag.OnDragEnded());
    }

    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void DragStart_ClosesAnOpenPopup(bool popupOpen, bool close)
    {
        Assert.Equal(close, _drag.OnDragStarted(popupOpen));
        Assert.True(_drag.IsDragging);
    }

    [Fact]
    public void MenusAreBlockedDuringADrag_AndWhileClosed()
    {
        Assert.True(_drag.AllowsMenus(panelOpen: true));
        Assert.False(_drag.AllowsMenus(panelOpen: false));
        _drag.OnDragStarted(false);
        Assert.False(_drag.AllowsMenus(panelOpen: true));
        _drag.OnDragEnded();
        Assert.True(_drag.AllowsMenus(panelOpen: true));
    }
}
