using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Core.Settings;
using OttoStart.Host;
using OttoStart.Icons;
using OttoStart.Panel;
using OttoStart.Preferences;
using OttoStart.Takeover;
using OttoStart.Theme;
using OttoStart.ViewModels;

namespace OttoStart;

public partial class App : Application
{
    /// <summary>Set by <see cref="Program"/>: this process is the single running instance (null for --icon-dump).</summary>
    internal SingleInstance? Instance { get; init; }

    internal Logger Log { get; init; } = new(Logger.DefaultPath);

    /// <summary>Set by <see cref="Program"/>: started by the taskbar launcher, so the menu opens once ready (DECISIONS 2026-10-17).</summary>
    internal bool OpenMenuOnStart { get; init; }

    /// <summary>Where the launcher was clicked (physical pixels), or null: the menu opens on that monitor.</summary>
    internal (int X, int Y)? OpenMenuAt { get; init; }

    /// <summary>The foreground window when the process started (for <see cref="StartupOpen"/>).</summary>
    internal IntPtr ForegroundAtStart { get; init; }

    /// <summary>The resident host (null for --icon-dump).</summary>
    internal ResidentHost? Host { get; private set; }

    /// <summary>The settings in force (null for --icon-dump). R3 subscribes to <c>ReplaceStartButtonChanged</c>.</summary>
    internal AppSettings? Settings { get; private set; }

    /// <summary>Opens (or activates) the settings window; null for --icon-dump.</summary>
    internal SettingsWindowController? SettingsWindow { get; private set; }

    /// <summary>The menu panel, created hidden at start-up and toggled by the host (null for --icon-dump).</summary>
    internal PanelController? Panel { get; private set; }

    /// <summary>"Replace the Windows Start button": hooks installed while the setting is on (null for --icon-dump).</summary>
    internal StartButtonTakeover? Takeover { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        try
        {
            base.OnStartup(e);
            ShutdownMode = ShutdownMode.OnExplicitShutdown;

            // Hidden debugging aid: --icon-dump <dir> [--scale <dpi scale>] [--workers <n>] writes every app
            // icon as PNG (see IconDump) and exits.
            if (e.Args.Length >= 2 && e.Args[0] == "--icon-dump")
            {
                var dir = e.Args[1];
                var exitCode = 0;
                try
                {
                    var scale = double.Parse(Option(e.Args, "--scale") ?? "1", CultureInfo.InvariantCulture);
                    var workers = Option(e.Args, "--workers") is { } w
                        ? int.Parse(w, CultureInfo.InvariantCulture)
                        : IconCache.DefaultWorkerCount;
                    await IconDump.RunAsync(dir, scale, workers);
                }
                catch (Exception ex)
                {
                    exitCode = 1;
                    try
                    {
                        Directory.CreateDirectory(dir);
                        File.WriteAllText(Path.Combine(dir, "error.txt"), ex.ToString());
                    }
                    catch (Exception) { }
                }

                Shutdown(exitCode);
                return;
            }

            if (Instance is not { } instance)
            {
                Shutdown(1);
                return;
            }

            StartResident(instance);
        }
        catch (Exception ex)
        {
            Log.Error("Otto Start failed during start-up", ex);
            ReleaseResidentResources();
            Shutdown(1);
        }
    }

    private void StartResident(SingleInstance instance)
    {
        // The app lives in the tray until Exit; the panel window is created now (hidden) and only toggled.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled exception (terminating)", args.ExceptionObject as Exception);

        // High contrast (step 13): the colour set follows the system setting, also while running.
        ApplyContrastMode();
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        Settings = new AppSettings(new SettingsStore(SettingsStore.DefaultPath), Log);
        Settings.Changed += s => Log.Info($"Settings changed: {SettingsStore.Describe(s)}");
        Log.Info($"Settings: {SettingsStore.Describe(Settings.Current)}");
        SettingsWindow = new SettingsWindowController(Settings, new StartupRegistration(new RegistryRunKey(), Environment.ProcessPath!), Log);

        Host = new ResidentHost(Dispatcher, instance, Log);
        Host.SettingsRequested += SettingsWindow.Show;
        Host.ExitRequested += () =>
        {
            Takeover?.Dispose();
            SettingsWindow.Close();
            Panel?.Dispose();
            Shutdown(0);
        };
        Host.Start();

        // After Host.Start (its session-end guard subclasses the WPF windows that exist at that point, and the
        // panel's windows need none of that). A signal that arrives meanwhile is queued on this dispatcher and
        // handled after OnStartup returns, by which time the handler is attached.
        var host = Host;
        IconProvider icons = (app, dip, scale) => host.Icons.Get(app, dip, scale);
        var launch = new LaunchGate(LaunchFromPanelAsync).LaunchAsync;
        var body = new PanelViewModel(
            // Drops go through the model (saved, every view refreshed before it returns).
            new PinnedViewModel(icons, launch, host.Model.Drop, host.Model.DropAtEnd, host.Model.ReorderInFolder),
            new NewlyInstalledViewModel(icons, launch),
            new AllAppsViewModel(icons, launch),
            new SearchViewModel(icons, launch),
            TimeProvider.System);
        // Popups: state changes go through the model (saved, every view refreshed); actions close the panel when done.
        var popupActions = new PopupActions(host.Model, host.Actions, Log);
        Panel = new PanelController(host.ToggleGuard, Log, () => host.LastSignalTimestamp, body, new PopupViewModel(popupActions),
            () => Settings.Current);
        popupActions.Panel = Panel;
        popupActions.PinnedRevealer = body.Pinned.RevealApp;
        Panel.OpenSettings = SettingsWindow.Show;
        Panel.StartMenu = new WindowsStartMenu();
        Host.ToggleRequested += Panel.Toggle;

        // Start-button takeover (R3): hooks on their own thread while the setting is on; their toggles go through the
        // host's toggle-race guard like the launcher's signal.
        Takeover = new StartButtonTakeover(
            toggle => StartButtonHooks.TryInstall(toggle, Log),
            action => Dispatcher.BeginInvoke(action),
            (trigger, at) => host.RequestToggle(trigger.ToString(), at),
            Log);
        Settings.ReplaceStartButtonChanged += Takeover.Apply;
        Takeover.Apply(Settings.Current.ReplaceStartButton);
        Host.TimeChanged += body.InvalidateDate;

        // The body follows the model: every load, re-scan and state change (launch, later pin/rename/drop) updates
        // it in place.
        var model = host.Model;
        void RefreshBody() =>
            body.Update(model.State, model.Inventory, model.StateReady && model.Inventory != AppInventory.NotScanned);
        model.Changed += RefreshBody;
        RefreshBody();
        Panel.WarmUp();
        if (OpenMenuOnStart)
            OpenWhenReady(model, Panel);
    }

    /// <summary>
    /// Started by the launcher: opens the menu once the panel is warmed up and the content is ready, or after
    /// <see cref="StartupOpen.Timeout"/>; skipped if a click opened it meanwhile or another window took the foreground
    /// (the rules are in <see cref="StartupOpen"/>).
    /// </summary>
    private void OpenWhenReady(AppModel model, PanelController panel)
    {
        var gate = new StartupOpen(ForegroundAtStart);
        var timer = new DispatcherTimer { Interval = StartupOpen.Timeout };
        timer.Tick += (_, _) => Check(timedOut: true);
        model.Changed += OnChange;
        panel.WarmedUp += OnChange;
        timer.Start();
        Check(timedOut: false);

        void OnChange() => Check(timedOut: false);

        void Check(bool timedOut)
        {
            var ready = model.StateReady && model.Inventory != AppInventory.NotScanned;
            switch (gate.Decide(panel.IsWarmedUp, ready, timedOut, panel.OpenCount, Interop.NativeMethods.GetForegroundWindow()))
            {
                case StartupOpenAction.Open:
                    Log.Info($"Opening the menu for the launcher start (content ready {ready}, warmed up {panel.IsWarmedUp})");
                    panel.OpenAtStart(OpenMenuAt);
                    break;
                case StartupOpenAction.SkipOpenedByClick:
                    Log.Info("Launcher start: the menu was already opened by a click; not opening it again");
                    break;
                case StartupOpenAction.SkipForegroundChanged:
                    Log.Info($"Launcher start: another window took the foreground while starting (0x{ForegroundAtStart:X} at start, now 0x{Interop.NativeMethods.GetForegroundWindow():X}); not opening the menu");
                    break;
            }

            if (gate.IsPending)
                return;
            timer.Stop();
            model.Changed -= OnChange;
            panel.WarmedUp -= OnChange;
        }
    }

    /// <summary>
    /// An app was clicked (any section, or Enter on a search result): launch (records it as launched and saves), then close the menu, unless the launch failed
    /// (the menu stays open) or the menu was closed and opened again meanwhile.
    /// </summary>
    private async Task LaunchFromPanelAsync(AppEntry app)
    {
        if (Host is not { } host || Panel is not { } panel)
            return;
        try
        {
            var opens = panel.OpenCount;
            var launched = await host.Actions.LaunchAsync(app);
            if (PanelToggle.ShouldCloseAfterLaunch(launched, opens, panel.OpenCount))
                panel.CloseAfterLaunch();
        }
        catch (Exception ex)
        {
            Log.Error($"Launch from the panel failed ({app.AppId})", ex);
        }
    }

    private void ApplyContrastMode()
    {
        var highContrast = SystemParameters.HighContrast;
        if (ThemeResources.ApplyContrastMode(Resources, highContrast))
            Log.Info($"Colours: {(highContrast ? "high contrast" : "design")}");
    }

    private void OnSystemParameterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
            Dispatcher.BeginInvoke(ApplyContrastMode);
    }

    /// <summary>A change between high-contrast themes changes the system colours without toggling the setting.</summary>
    private void OnUserPreferenceChanged(object sender, Microsoft.Win32.UserPreferenceChangedEventArgs e)
    {
        if (e.Category is Microsoft.Win32.UserPreferenceCategory.Color or Microsoft.Win32.UserPreferenceCategory.Accessibility)
            Dispatcher.BeginInvoke(ApplyContrastMode);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged -= OnUserPreferenceChanged;
        ReleaseResidentResources();
        base.OnExit(e);
    }

    private void ReleaseResidentResources()
    {
        Release(Takeover);
        Release(Panel);
        Release(Host);

        void Release(IDisposable? resource)
        {
            try
            {
                resource?.Dispose();
            }
            catch (Exception ex)
            {
                Log.Error($"Failed to release {resource?.GetType().Name} at shutdown", ex);
            }
        }
    }

    /// <summary>A bug in a handler must not end the resident app: log it and keep running.</summary>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unhandled exception on the UI thread", e.Exception);
        e.Handled = true;
    }

    private static string? Option(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
