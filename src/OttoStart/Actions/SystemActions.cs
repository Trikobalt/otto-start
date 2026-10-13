using OttoStart.Core.Inventory;
using OttoStart.Host;

namespace OttoStart.Actions;

/// <summary>
/// What the menu does to the system: launch, run as administrator, open file location, and the power
/// commands. Call from the UI thread. Shell calls run on a short-lived background STA thread so a slow
/// target (network share, UAC prompt) never blocks the UI; failures (UAC cancelled, missing target) are
/// logged and reported as false, never thrown. A successful launch is recorded in the state
/// (<see cref="AppModel.RecordLaunched"/>, which saves).
/// </summary>
public sealed class SystemActions
{
    private readonly IShellLauncher _shell;
    private readonly IPowerActions _power;
    private readonly AppModel _model;
    private readonly Logger _log;

    public SystemActions(IShellLauncher shell, IPowerActions power, AppModel model, Logger log)
    {
        _shell = shell;
        _power = power;
        _model = model;
        _log = log;
    }

    /// <summary>Runs a shell call off the UI thread. Tests replace it with a synchronous runner.</summary>
    internal Func<Action, Task> RunShellCall { get; init; } = RunOnStaThread;

    /// <summary>
    /// Run as administrator is offered for .lnk shortcuts only. Packaged apps: most can't elevate, and
    /// the few that can (e.g. Terminal) would need a manifest check; .url files have no runas verb. The
    /// menu item is disabled for them.
    /// </summary>
    public static bool CanRunAsAdministrator(AppEntry app) =>
        !app.IsPackaged && app.Url is null && app.ShortcutPath is not null;

    /// <summary>Shortcuts: always (selects the .lnk/.url). Packaged apps: when the install folder is known.</summary>
    public static bool CanOpenFileLocation(AppEntry app) =>
        app.IsPackaged ? !string.IsNullOrEmpty(app.InstallFolder) : app.ShortcutPath is not null;

    /// <summary>
    /// Shortcuts: ShellExecute the .lnk/.url. Packaged apps: <c>ActivateApplication</c>, falling back to
    /// <c>explorer.exe shell:AppsFolder\&lt;AUMID&gt;</c>. Records the launch on success, but not after
    /// the explorer fallback, whose success says nothing about the app.
    /// </summary>
    public async Task<bool> LaunchAsync(AppEntry app)
    {
        bool ok;
        if (app.IsPackaged && app.AppUserModelId is { } aumid)
        {
            ok = await TryAsync($"Launch {Describe(app)}", () => _shell.Activate(aumid));
            if (!ok)
            {
                // explorer.exe starts whatever the AUMID does, so its success proves nothing: report it
                // as launched (the menu closes) but don't record it.
                return await TryAsync($"Launch {Describe(app)} via explorer (fallback, unverified)",
                    () => _shell.Explorer($@"shell:AppsFolder\{aumid}"));
            }
        }
        else if (app.ShortcutPath is { } path)
        {
            ok = await TryAsync($"Launch {Describe(app)}", () => _shell.Open(path));
        }
        else
        {
            _log.Error($"Launch {Describe(app)}: nothing to launch");
            ok = false;
        }

        if (ok)
            _model.RecordLaunched(app.AppId);
        return ok;
    }

    /// <summary>ShellExecute the .lnk with the <c>runas</c> verb. Records the launch on success.</summary>
    public async Task<bool> RunAsAdministratorAsync(AppEntry app)
    {
        if (!CanRunAsAdministrator(app))
        {
            _log.Warn($"Run as administrator not available for {Describe(app)}");
            return false;
        }

        var ok = await TryAsync($"Run as administrator {Describe(app)}", () => _shell.Open(app.ShortcutPath!, "runas"));
        if (ok)
            _model.RecordLaunched(app.AppId);
        return ok;
    }

    /// <summary>
    /// Shortcuts: <c>explorer.exe /select,"&lt;shortcut path&gt;"</c>. Packaged apps: opens the install
    /// folder (STATUS step 7: package folders open fine for a standard user; the WindowsApps root itself
    /// does not, but it is never opened).
    /// </summary>
    public Task<bool> OpenFileLocationAsync(AppEntry app)
    {
        if (!CanOpenFileLocation(app))
        {
            _log.Warn($"Open file location not available for {Describe(app)}");
            return Task.FromResult(false);
        }

        var arguments = app.IsPackaged ? $"\"{app.InstallFolder}\"" : $"/select,\"{app.ShortcutPath}\"";
        return TryAsync($"Open file location {Describe(app)}", () => _shell.Explorer(arguments));
    }

    /// <summary>Saves the state, then runs the power command. Returns false (logged) if Windows refused.</summary>
    public bool Power(PowerAction action)
    {
        _model.Save();
        _log.Info($"Power: {action}");
        try
        {
            switch (action)
            {
                case PowerAction.SignOut: _power.SignOut(); break;
                case PowerAction.Sleep: _power.Sleep(); break;
                case PowerAction.Restart: _power.Restart(); break;
                case PowerAction.ShutDown: _power.ShutDown(); break;
                default: throw new ArgumentOutOfRangeException(nameof(action), action, null);
            }

            return true;
        }
        catch (Exception ex) when (ex is not ArgumentOutOfRangeException)
        {
            _log.Error($"Power {action} failed", ex);
            return false;
        }
    }

    private async Task<bool> TryAsync(string what, Action call)
    {
        try
        {
            await RunShellCall(call);
            _log.Info(what);
            return true;
        }
        catch (Exception ex)
        {
            // Win32Exception 1223 = the user cancelled UAC; 2/3 = missing target; COMException from activation.
            _log.Error($"{what} failed", ex);
            return false;
        }
    }

    private static string Describe(AppEntry app) => $"\"{app.Name}\" ({app.AppId})";

    private static Task RunOnStaThread(Action action)
    {
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        var thread = new Thread(() =>
        {
            try
            {
                action();
                done.SetResult();
            }
            catch (Exception ex)
            {
                done.SetException(ex);
            }
        })
        { IsBackground = true, Name = "OttoStart shell call" };
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        return done.Task;
    }
}
