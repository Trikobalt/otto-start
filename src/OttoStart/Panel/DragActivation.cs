namespace OttoStart.Panel;

/// <summary>What the panel does with its Deactivated event.</summary>
public enum DeactivationHandling
{
    /// <summary>A drag is running: remember it and decide when the drag ends (<see cref="DragActivation.OnDragEnded"/>).</summary>
    DeferToDragEnd,

    /// <summary>A popup is open or a popup check is pending: the popup controller decides (<see cref="PopupActivation"/>).</summary>
    DeferToPopups,

    /// <summary>Close the menu now (a deactivate-close, reported to the toggle-race guard).</summary>
    Close,
}

/// <summary>
/// The panel's rules while a drag in Pinned runs DoDragDrop's modal loop (step 12; pure, unit-tested; UI thread):
/// <list type="bullet">
/// <item>A drag start closes any open popup (<see cref="OnDragStarted"/>).</item>
/// <item>No right-click or power menu opens during a drag (<see cref="AllowsMenus"/>).</item>
/// <item>A Deactivated during the drag is not acted on (hiding the panel inside the loop would pull the drag source away);
/// when the drag ends, the foreground window decides (<see cref="OnDragEnded"/>, <see cref="ShouldCloseAfterDrag"/>).</item>
/// </list>
/// </summary>
public sealed class DragActivation
{
    public bool IsDragging { get; private set; }

    /// <summary>The panel was deactivated during the current drag.</summary>
    public bool DeactivatedDuringDrag { get; private set; }

    /// <summary>A drag started. Returns whether the open popup must be closed.</summary>
    public bool OnDragStarted(bool popupOpen)
    {
        IsDragging = true;
        DeactivatedDuringDrag = false;
        return popupOpen;
    }

    /// <summary>The panel's Deactivated.</summary>
    public DeactivationHandling OnDeactivated(bool popupOpen, bool popupCheckPending)
    {
        if (IsDragging)
        {
            DeactivatedDuringDrag = true;
            return DeactivationHandling.DeferToDragEnd;
        }

        return PopupActivation.ShouldDefer(popupOpen, popupCheckPending) ? DeactivationHandling.DeferToPopups : DeactivationHandling.Close;
    }

    /// <summary>
    /// The drag ended. Returns whether a deactivation during it must now be checked (once activation has settled, from the
    /// foreground window: <see cref="ShouldCloseAfterDrag"/>).
    /// </summary>
    public bool OnDragEnded()
    {
        var check = IsDragging && DeactivatedDuringDrag;
        IsDragging = false;
        DeactivatedDuringDrag = false;
        return check;
    }

    /// <summary>The deferred check: close the menu if it is still open and the foreground is neither the panel nor its popup.</summary>
    public static bool ShouldCloseAfterDrag(bool panelOpen, ForegroundOwner foreground) =>
        panelOpen && foreground is not (ForegroundOwner.Panel or ForegroundOwner.Popup);

    /// <summary>Whether a right-click menu or the power menu may open now.</summary>
    public bool AllowsMenus(bool panelOpen) => panelOpen && !IsDragging;
}
