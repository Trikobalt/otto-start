using OttoStart.Host;

namespace OttoStart.Panel;

/// <summary>
/// Open/closed state of the panel and the rules for changing it (pure, UI thread). The caller does what the
/// returned <see cref="PanelCommand"/> says.
/// <list type="bullet">
/// <item>A toggle signal (already filtered by <see cref="ToggleGuard.ShouldToggle"/> in the host) opens a
/// closed panel and closes an open one.</item>
/// <item>Deactivation closes an open panel and is the only close reported to the guard
/// (<see cref="ToggleGuard.NoteDeactivateHide"/>): clicking the taskbar pin while the panel is open first
/// deactivates it, and the signal that follows must not reopen it (PLAN Risks).</item>
/// <item>Esc and a launch close an open panel without touching the guard.</item>
/// <item>The state changes before the window is hidden, so the Deactivated event WPF raises while hiding
/// an active window finds the panel already closed and is ignored.</item>
/// </list>
/// </summary>
public sealed class PanelToggle(ToggleGuard guard)
{
    public bool IsOpen { get; private set; }

    public PanelCommand OnToggle()
    {
        IsOpen = !IsOpen;
        return IsOpen ? PanelCommand.Show : PanelCommand.Hide;
    }

    public PanelCommand OnDeactivated()
    {
        if (!Close())
            return PanelCommand.None;
        guard.NoteDeactivateHide();
        return PanelCommand.Hide;
    }

    public PanelCommand OnEscape() => Close() ? PanelCommand.Hide : PanelCommand.None;

    public PanelCommand OnLaunched() => Close() ? PanelCommand.Hide : PanelCommand.None;

    /// <summary>
    /// Whether a launch that just finished should close the menu: only if it succeeded and the menu was not closed
    /// and opened again while it ran (<paramref name="opensAtLaunch"/> / <paramref name="opensNow"/>: the
    /// controller's open count when the tile was clicked and now), so a slow launch never closes a newer open.
    /// </summary>
    public static bool ShouldCloseAfterLaunch(bool launched, int opensAtLaunch, int opensNow) =>
        launched && opensAtLaunch == opensNow;

    /// <summary>
    /// Whether the launcher's start-up open may open the menu (<c>PanelController.OpenAtStart</c>): only if it has never
    /// been opened (<paramref name="opensSoFar"/>) and is not open now.
    /// </summary>
    public static bool ShouldOpenAtStart(int opensSoFar, bool isOpen) => opensSoFar == 0 && !isOpen;

    /// <summary>
    /// Whether a WPF DpiChanged event is a real DPI change. WPF also raises it with an unchanged DPI when the open
    /// panel is resized (several per Show all / folder click); re-placing then only repeats the move and can show a
    /// stale frame.
    /// </summary>
    public static bool IsDpiChange(double oldScale, double newScale) => Math.Abs(newScale - oldScale) >= 0.001;

    private bool Close()
    {
        if (!IsOpen)
            return false;
        IsOpen = false;
        return true;
    }
}
