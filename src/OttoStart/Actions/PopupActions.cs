using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Host;
using OttoStart.Panel;
using OttoStart.ViewModels;

namespace OttoStart.Actions;

/// <summary>
/// The app's <see cref="IPopupActions"/>: state changes go through <see cref="AppModel.ChangeState"/> (saved, every
/// view refreshed), the system actions through <see cref="SystemActions"/>. Run as administrator and Open file
/// location close the panel when they succeed, like a launch (and not if the menu was closed and opened again
/// meanwhile); a power command closes the panel first. UI thread.
/// </summary>
public sealed class PopupActions(AppModel model, SystemActions actions, Logger log) : IPopupActions
{
    /// <summary>The panel to close after an action; set once the panel exists.</summary>
    public IPanelCloser? Panel { get; set; }

    /// <summary>Expands Pinned if the app is hidden behind "Show all"; set once the panel exists.</summary>
    public Action<string>? PinnedRevealer { get; set; }

    public StartState State => model.State;

    public bool CanEditState => model.StateReady;

    public bool ChangeState(Func<StartState, bool> change) => model.ChangeState(change);

    public void RevealPinned(string appId) => PinnedRevealer?.Invoke(appId);

    public bool CanRunAsAdministrator(AppEntry app) => SystemActions.CanRunAsAdministrator(app);

    public bool CanOpenFileLocation(AppEntry app) => SystemActions.CanOpenFileLocation(app);

    public Task RunAsAdministratorAsync(AppEntry app) =>
        CloseAfterAsync("run as administrator", () => actions.RunAsAdministratorAsync(app));

    public Task OpenFileLocationAsync(AppEntry app) =>
        CloseAfterAsync("open file location", () => actions.OpenFileLocationAsync(app));

    public void Power(PowerAction action)
    {
        Panel?.CloseAfterAction("power");
        actions.Power(action);
    }

    private async Task CloseAfterAsync(string what, Func<Task<bool>> action)
    {
        try
        {
            var opens = Panel?.OpenCount ?? 0;
            var ok = await action();
            if (Panel is { } panel && PanelToggle.ShouldCloseAfterLaunch(ok, opens, panel.OpenCount))
                panel.CloseAfterAction(what);
        }
        catch (Exception ex)
        {
            log.Error($"Popup action failed ({what})", ex);
        }
    }
}
