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

    private bool Close()
    {
        if (!IsOpen)
            return false;
        IsOpen = false;
        return true;
    }
}
