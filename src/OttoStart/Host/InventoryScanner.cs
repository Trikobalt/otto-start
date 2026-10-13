using System.Diagnostics;
using OttoStart.Core.Inventory;

namespace OttoStart.Host;

/// <summary>
/// Runs inventory scans off the UI thread, one at a time. <see cref="Request"/> queues a part
/// (shortcuts, packaged, or both); requests that arrive while a scan runs are merged into one follow-up
/// scan. The part that wasn't re-scanned is reused from the previous scan, so a shortcut change costs
/// only the Start Menu scan (~1 s), not the packaged one. Each finished scan is merged
/// (<see cref="AppInventoryBuilder.Merge"/>) and passed to <c>onScanned</c> on the scan thread; the
/// owner marshals it to the UI thread. Complete only if both parts' latest scans were.
/// </summary>
public sealed class InventoryScanner : IDisposable
{
    private readonly object _lock = new();
    private readonly Func<AppInventory> _scanShortcuts;
    private readonly Func<ScanResult<AppEntry>> _scanPackaged;
    private readonly Action<AppInventory, ScanReport> _onScanned;
    private readonly Logger _log;
    private ScanKind _pending;
    private bool _running;
    private bool _disposed;
    private Task _worker = Task.CompletedTask;

    // Only touched by the (single) worker.
    private AppInventory? _shortcuts;
    private ScanResult<AppEntry>? _packaged;

    public InventoryScanner(Func<AppInventory> scanShortcuts, Func<ScanResult<AppEntry>> scanPackaged,
        Action<AppInventory, ScanReport> onScanned, Logger log)
    {
        _scanShortcuts = scanShortcuts;
        _scanPackaged = scanPackaged;
        _onScanned = onScanned;
        _log = log;
    }

    /// <summary>Scans the real machine: both Start Menu folders and packaged apps.</summary>
    public static InventoryScanner ForThisMachine(Action<AppInventory, ScanReport> onScanned, Logger log) =>
        new(() => new StartMenuScanner().Scan(), () => new PackagedAppScanner().Scan(), onScanned, log);

    /// <summary>Queues a scan. Any thread; returns at once.</summary>
    public void Request(ScanKind kind)
    {
        lock (_lock)
        {
            if (_disposed || kind == ScanKind.None)
                return;
            _pending |= kind;
            if (_running)
                return;
            _running = true;
            _worker = Task.Run(Work);
        }
    }

    /// <summary>For tests: completes when no scan is running or queued.</summary>
    internal Task IdleAsync()
    {
        lock (_lock)
            return _worker;
    }

    /// <summary>Stops after the current scan (which is not interrupted); no further results are reported.</summary>
    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _pending = ScanKind.None;
        }
    }

    private void Work()
    {
        while (true)
        {
            ScanKind kind;
            lock (_lock)
            {
                kind = _pending;
                _pending = ScanKind.None;
                if (kind == ScanKind.None || _disposed)
                {
                    _running = false;
                    return;
                }
            }

            // The first scan always covers both parts.
            if (_shortcuts is null)
                kind |= ScanKind.Shortcuts;
            if (_packaged is null)
                kind |= ScanKind.Packaged;

            try
            {
                var report = Scan(kind);
                var inventory = AppInventoryBuilder.Merge(_shortcuts!.Apps, _packaged!.Items,
                    _shortcuts.IsComplete && _packaged.IsComplete);
                lock (_lock)
                {
                    if (_disposed)
                        continue;
                }

                _onScanned(inventory, report);
            }
            catch (Exception ex)
            {
                // The scanners don't throw for machine problems; this guards against bugs so the worker
                // can't die silently.
                _log.Error($"Scan ({kind}) failed", ex.GetBaseException());
            }
        }
    }

    private ScanReport Scan(ScanKind kind)
    {
        TimeSpan? shortcutTime = null, packagedTime = null;
        var total = Stopwatch.StartNew();
        // The two parts are independent (STATUS step 3): run them in parallel when both are due.
        Parallel.Invoke(
            () =>
            {
                if (!kind.HasFlag(ScanKind.Shortcuts))
                    return;
                var watch = Stopwatch.StartNew();
                _shortcuts = _scanShortcuts();
                shortcutTime = watch.Elapsed;
            },
            () =>
            {
                if (!kind.HasFlag(ScanKind.Packaged))
                    return;
                var watch = Stopwatch.StartNew();
                _packaged = _scanPackaged();
                packagedTime = watch.Elapsed;
            });
        return new ScanReport(kind,
            _shortcuts!.Apps.Count, _shortcuts.IsComplete, shortcutTime,
            _packaged!.Items.Count, _packaged.IsComplete, packagedTime,
            total.Elapsed);
    }
}
