using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// What the popups (right-click menu, rename, power menu) do to the app: state changes through the app's model
/// (saved after every change), the system actions, and closing the panel where an action calls for it. The app's
/// implementation is <c>Actions.PopupActions</c>; tests use fakes. UI thread.
/// </summary>
public interface IPopupActions
{
    /// <summary>The current state (for labels: pinned or not, renamed or not, display names).</summary>
    StartState State { get; }

    /// <summary>The state is loaded and may be changed; until then Pin, Unpin and Rename are disabled.</summary>
    bool CanEditState { get; }

    /// <summary>Runs a state rule; if it changed anything, saves and refreshes every view. Returns whether it changed.</summary>
    bool ChangeState(Func<StartState, bool> change);

    /// <summary>
    /// An app was just pinned (Pin to Start): if it landed behind "Show all", expand Pinned so it is visible (round-3 override 6).
    /// Default: nothing (tests).
    /// </summary>
    void RevealPinned(string appId)
    {
    }

    bool CanRunAsAdministrator(AppEntry app);

    bool CanOpenFileLocation(AppEntry app);

    /// <summary>Runs the app elevated; on success the panel closes (like a launch).</summary>
    Task RunAsAdministratorAsync(AppEntry app);

    /// <summary>Opens Explorer at the app's shortcut or install folder; on success the panel closes.</summary>
    Task OpenFileLocationAsync(AppEntry app);

    /// <summary>Closes the panel and runs the power command.</summary>
    void Power(PowerAction action);
}
