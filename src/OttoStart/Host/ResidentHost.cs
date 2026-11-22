using System.Diagnostics;
using System.Windows.Threading;
using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Icons;
using OttoStart.Interop;

namespace OttoStart.Host;

/// <summary>
/// The resident process: owns the model, scans, watchers, icon cache, tray icon and toggle signal.
/// Created and used on the UI thread. Nothing here blocks the UI thread: state loading and scans run on
/// the thread pool and their results are adopted on the dispatcher.
/// </summary>
public sealed class ResidentHost : IDisposable
{
    /// <summary>Quiet time and cap for Start Menu change bursts (PLAN: a .lnk change shows within about 1 s).</summary>
    private static readonly TimeSpan ShortcutQuiet = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan ShortcutMaxDelay = TimeSpan.FromSeconds(1);

    /// <summary>Package events come in bursts (staging, registration, status); wait a little longer.</summary>
    private static readonly TimeSpan PackageQuiet = TimeSpan.FromSeconds(1);
    private static readonly TimeSpan PackageMaxDelay = TimeSpan.FromSeconds(5);

    /// <summary>Opening the menu re-scans packaged apps at most this often (DECISIONS first-seen, step 7).</summary>
    private static readonly TimeSpan PackagedRescanInterval = TimeSpan.FromSeconds(60);

    private readonly Dispatcher _dispatcher;
    private readonly SingleInstance _instance;
    private readonly StateStore _store;
    private readonly InventoryScanner _scanner;
    private readonly Debouncer _shortcutDebouncer;
    private readonly Debouncer _packageDebouncer;
    private readonly Stopwatch _sinceStart = Stopwatch.StartNew();
    private StartMenuWatcher? _startMenuWatcher;
    private PackageWatcher? _packageWatcher;
    private TrayIcon? _tray;
    private HostWindow? _window;
    private WpfSessionEndGuard? _sessionGuard;
    private readonly EnvironmentRefresher _environment;
    private long _lastPackagedRequest;
    private bool _firstScanDone;
    private bool _disposed;

    /// <param name="statePath">state.json; default <see cref="StateStore.DefaultPath"/> (tests pass a temp path).</param>
    public ResidentHost(Dispatcher dispatcher, SingleInstance instance, Logger log, string? statePath = null)
    {
        _dispatcher = dispatcher;
        _instance = instance;
        Log = log;
        _store = new StateStore(statePath ?? StateStore.DefaultPath);
        Model = new AppModel(_store, TimeProvider.System, log);
        Icons = new IconCache(dispatcher);
        Actions = new SystemActions(new ShellLauncher(), new WindowsPowerActions(), Model, log);
        _scanner = InventoryScanner.ForThisMachine(OnScanned, log);
        _shortcutDebouncer = new Debouncer(ShortcutQuiet, ShortcutMaxDelay, () => Rescan(ScanKind.Shortcuts, "Start Menu changed"));
        _packageDebouncer = new Debouncer(PackageQuiet, PackageMaxDelay, () => Rescan(ScanKind.Packaged, "packages changed"));
        _environment = new EnvironmentRefresher(new RegistryEnvironmentSource(), log);
    }

    public Logger Log { get; }

    public AppModel Model { get; }

    public IconCache Icons { get; }

    public SystemActions Actions { get; }

    /// <summary>When the latest toggle signal arrived (<see cref="SingleInstance.LastSignalTimestamp"/>), for the open-latency log.</summary>
    public long LastSignalTimestamp => _instance.LastSignalTimestamp;

    /// <summary>The panel reports deactivate-hides here (step 8).</summary>
    public ToggleGuard ToggleGuard { get; } = new();

    /// <summary>
    /// The taskbar pin was clicked again (a second process signalled) or the Start-button takeover fired
    /// (<see cref="RequestToggle"/>), and the toggle-race guard let it through. Raised on the UI thread with the point the
    /// menu should open at (physical pixels; null: under the cursor); the panel (PanelController) shows or hides.
    /// </summary>
    public event Action<(int X, int Y)?>? ToggleRequested;

    /// <summary>
    /// The system time or time zone changed (WM_TIMECHANGE). Raised on the UI thread after
    /// <see cref="TimeZoneInfo.ClearCachedData"/>, so <c>TimeProvider.System.LocalTimeZone</c> is the new zone.
    /// </summary>
    public event Action? TimeChanged;

    /// <summary>Raised on the UI thread when the tray's "Settings..." was chosen (the app opens the settings window).</summary>
    public event Action? SettingsRequested;

    /// <summary>Raised on the UI thread when the tray's Exit was chosen, after <see cref="Dispose"/>.</summary>
    public event Action? ExitRequested;

    public void Start()
    {
        Log.Info($"Started: {Environment.ProcessPath} (version {AppVersion.Text})");

        // State and inventory load in parallel, off the UI thread.
        Task.Run(_store.Load).ContinueWith(t =>
        {
            if (t.IsCompletedSuccessfully)
                _dispatcher.BeginInvoke(() => { if (!_disposed) Model.AdoptLoad(t.Result); });
            else
                Log.Error("State load failed", t.Exception?.GetBaseException());
        }, TaskScheduler.Default);
        Interlocked.Exchange(ref _lastPackagedRequest, Stopwatch.GetTimestamp());
        _scanner.Request(ScanKind.All);

        _startMenuWatcher = new StartMenuWatcher(StartMenuScanner.DefaultRoots(), _shortcutDebouncer.Trigger, Log);
        Log.Info($"Watching {_startMenuWatcher.WatchedRoots.Count} Start Menu root(s): {string.Join("; ", _startMenuWatcher.WatchedRoots)}");
        _packageWatcher = new PackageWatcher(_packageDebouncer.Trigger, Log);
        Log.Info(_packageWatcher.IsActive ? "PackageCatalog events: subscribed" : "PackageCatalog events: unavailable");

        _tray = new TrayIcon(() => SettingsRequested?.Invoke(), Exit);

        // System messages: environment changes and session end. The guard must come after Application.Run
        // has created WPF's hidden window (Start is called from OnStartup).
        _window = new HostWindow();
        _window.EnvironmentChanged += _environment.Refresh;
        _window.TimeChanged += OnTimeChanged;
        _window.TrayLookChanged += () => _tray?.Refresh();
        _window.SessionEnding += OnSessionEnding;
        _window.SessionEnded += OnSessionEnded;
        _sessionGuard = new WpfSessionEndGuard(_window.Handle);
        if (_sessionGuard.Windows.Count == 0)
            Log.Warn("Session-end guard found no WPF windows; a cancelled sign-out will quit Otto Start");
        else
            Log.Info($"Session-end guard on {_sessionGuard.Windows.Count} WPF window(s)");
        _environment.Snapshot();

        _instance.Signaled += OnSignaled;
        _instance.StartListening(_dispatcher);
    }

    /// <summary>TimeZoneInfo.Local is cached until cleared; without this a zone change counts days in the old zone.</summary>
    private void OnTimeChanged()
    {
        TimeZoneInfo.ClearCachedData();
        Log.Info($"System time changed; local time zone now {TimeZoneInfo.Local.Id}");
        TimeChanged?.Invoke();
    }

    /// <summary>The tray's Exit: tear everything down, save, and end the app.</summary>
    public void Exit() => Exit("Exit requested from the tray");

    private void Exit(string why)
    {
        if (_disposed)
            return;
        Log.Info(why);
        Dispose();
        ExitRequested?.Invoke();
    }

    /// <summary>WM_QUERYENDSESSION: save now (the session may end without further notice); never object.</summary>
    private void OnSessionEnding()
    {
        if (_disposed)
            return;
        Log.Info("Session may end: state saved");
        Model.Save();
    }

    /// <summary>WM_ENDSESSION: exit only if the session really ends; a cancelled sign-out keeps us running.</summary>
    private void OnSessionEnded(bool ending)
    {
        if (ending)
            Exit("Session ending: exiting");
        else if (!_disposed)
            Log.Info("Session end cancelled: still running");
    }

    /// <summary>Saves the state and releases watchers, scans, icons, tray icon and the signal. Idempotent.</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _instance.Signaled -= OnSignaled;
        _startMenuWatcher?.Dispose();
        _packageWatcher?.Dispose();
        _shortcutDebouncer.Dispose();
        _packageDebouncer.Dispose();
        _scanner.Dispose();
        _sessionGuard?.Dispose();
        _window?.Dispose();
        Model.Save();
        Icons.Dispose();
        _tray?.Dispose();
        Log.Info("Stopped");
    }

    private void OnSignaled() => RequestToggle("signal", null);

    /// <summary>
    /// UI thread: toggle the menu through the toggle-race guard (the launcher's signal, or the Start-button takeover:
    /// lone Win, Ctrl+Esc, a click on Start; overrides round 3 #4). <paramref name="at"/>: where the menu opens (physical
    /// pixels), or null for the monitor under the cursor.
    /// </summary>
    public void RequestToggle(string source, (int X, int Y)? at)
    {
        if (_disposed)
            return;
        if (!ToggleGuard.ShouldToggle())
        {
            Log.Info($"Toggle {source} ignored (panel was just hidden by deactivation)");
            return;
        }

        Log.Info(source == "signal" ? "Toggle requested" : $"Toggle requested ({source})");
        ToggleRequested?.Invoke(at);

        // Opening the menu is also when we catch up on what events can't tell us.
        if (Model.NeedsReload)
            _ = Model.ReloadAsync();
        if (Stopwatch.GetElapsedTime(Interlocked.Read(ref _lastPackagedRequest)) >= PackagedRescanInterval)
            _packageDebouncer.Trigger();
    }

    /// <summary>Debouncer (timer) thread.</summary>
    private void Rescan(ScanKind kind, string why)
    {
        if (_disposed)
            return;
        if (kind.HasFlag(ScanKind.Packaged))
            Interlocked.Exchange(ref _lastPackagedRequest, Stopwatch.GetTimestamp());
        Log.Info($"Re-scan ({kind}): {why}");
        _scanner.Request(kind);
    }

    /// <summary>Scan thread: hand the result to the UI thread.</summary>
    private void OnScanned(AppInventory inventory, ScanReport report)
    {
        Log.Info($"Scan ({report.Kind}): {inventory.Apps.Count} apps, {inventory.Folders.Count} folders, " +
                 $"complete {inventory.IsComplete}; {report}");
        _dispatcher.BeginInvoke(() =>
        {
            if (_disposed)
                return;
            var diff = Model.AdoptInventory(inventory);
            UpdateIcons(diff);
            if (!_firstScanDone)
            {
                _firstScanDone = true;
                Log.Info($"First scan adopted {_sinceStart.ElapsedMilliseconds} ms after start");
            }
            else if (!diff.IsEmpty)
            {
                Log.Info($"Inventory changed: +{diff.Added.Count} -{diff.Removed.Count} ~{diff.Changed.Count}");
            }

            if (Model.NeedsReload)
                _ = Model.ReloadAsync();
        });
    }

    /// <summary>Warms new apps' icons at the system DPI (all design sizes), refreshes changed ones, drops removed ones.</summary>
    private void UpdateIcons(InventoryDiff diff)
    {
        var scale = SystemDpiScale();
        foreach (var appId in diff.Removed)
            Icons.Remove(appId);
        foreach (var app in diff.Changed)
            Icons.Refresh(app);
        foreach (var app in diff.Added)
        {
            foreach (var size in IconCache.DipSizes)
                Icons.Get(app, size, scale);
        }
    }

    /// <summary>
    /// The system DPI scale (1.0 = 96 DPI). The panel may open on a monitor with another DPI; step 8 asks
    /// the cache for that size, which loads on demand.
    /// </summary>
    private static double SystemDpiScale()
    {
        try
        {
            var dpi = NativeMethods.GetDpiForSystem();
            return dpi > 0 ? dpi / 96.0 : 1.0;
        }
        catch (EntryPointNotFoundException)
        {
            return 1.0;
        }
    }
}
