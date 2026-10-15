using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Host;
using OttoStart.Icons;
using OttoStart.Panel;
using OttoStart.Theme;
using OttoStart.ViewModels;

namespace OttoStart;

public partial class App : Application
{
    /// <summary>Set by <see cref="Program"/>: this process is the single running instance (null for --icon-dump).</summary>
    internal SingleInstance? Instance { get; init; }

    internal Logger Log { get; init; } = new(Logger.DefaultPath);

    /// <summary>The resident host (null for --icon-dump).</summary>
    internal ResidentHost? Host { get; private set; }

    /// <summary>The menu panel, created hidden at start-up and toggled by the host (null for --icon-dump).</summary>
    internal PanelController? Panel { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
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

        if (Instance is null)
        {
            Shutdown(1);
            return;
        }

        // The app lives in the tray until Exit; the panel window is created now (hidden) and only toggled.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled exception (terminating)", args.ExceptionObject as Exception);

        // High contrast (step 13): the colour set follows the system setting, also while running.
        ApplyContrastMode();
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;
        Microsoft.Win32.SystemEvents.UserPreferenceChanged += OnUserPreferenceChanged;

        Host = new ResidentHost(Dispatcher, Instance, Log);
        Host.ExitRequested += () =>
        {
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
            new PinnedViewModel(icons, launch, host.Model.Drop, host.Model.DropAtEnd),
            new NewlyInstalledViewModel(icons, launch),
            new AllAppsViewModel(icons, launch),
            new SearchViewModel(icons, launch),
            TimeProvider.System);
        // Popups: state changes go through the model (saved, every view refreshed); actions close the panel when done.
        var popupActions = new PopupActions(host.Model, host.Actions, Log);
        Panel = new PanelController(host.ToggleGuard, Log, () => host.LastSignalTimestamp, body, new PopupViewModel(popupActions));
        popupActions.Panel = Panel;
        Host.ToggleRequested += Panel.Toggle;
        Host.TimeChanged += body.InvalidateDate;

        // The body follows the model: every load, re-scan and state change (launch, later pin/rename/drop) updates
        // it in place.
        var model = host.Model;
        void RefreshBody() =>
            body.Update(model.State, model.Inventory, model.StateReady && model.Inventory != AppInventory.NotScanned);
        model.Changed += RefreshBody;
        RefreshBody();
        Panel.WarmUp();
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
        Panel?.Dispose();
        Host?.Dispose();
        base.OnExit(e);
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
