using System.Collections.Concurrent;
using System.Diagnostics;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using OttoStart.Core.Inventory;

namespace OttoStart.Icons;

/// <summary>
/// In-memory app icon cache, keyed by appId + pixel size. <see cref="Get(AppEntry, int)"/> returns at
/// once with an <see cref="AppIcon"/> that fills in when the icon has loaded. Icons are read by
/// background STA threads (the shell image APIs expect STA); results are applied on the dispatcher
/// the cache was created with. Everything except the workers runs on that dispatcher's (UI) thread.
/// </summary>
public sealed class IconCache : IDisposable
{
    /// <summary>
    /// The icon sizes in the design, in DIPs: folder-tile mini preview cells (34 frame − 2×1 border − 2×4
    /// padding − 2 gap, halved), child rows, rows, folder panel/Newly installed, Pinned.
    /// </summary>
    public static readonly IReadOnlyList<int> DipSizes = [11, 24, 28, 32, 34];

    private readonly Dispatcher _dispatcher;
    private readonly Dictionary<(string AppId, int Size), AppIcon> _icons = new(KeyComparer.Instance);
    private readonly BlockingCollection<WorkItem> _queue = new();
    private readonly ConcurrentDictionary<int, BitmapSource?> _generic = new();
    private readonly Thread[] _workers;
    private readonly CancellationTokenSource _stop = new();

    /// <param name="dispatcher">The UI dispatcher; <see cref="AppIcon"/> changes are raised on it.</param>
    /// <param name="workerCount">
    /// Background STA threads reading icons; default <see cref="DefaultWorkerCount"/>. Extraction scales
    /// almost linearly up to 4 (STATUS.md, step 6).
    /// </param>
    public IconCache(Dispatcher dispatcher, int? workerCount = null)
    {
        var count = workerCount ?? DefaultWorkerCount;
        ArgumentOutOfRangeException.ThrowIfLessThan(count, 1);
        _dispatcher = dispatcher;
        _workers = new Thread[count];
        for (var i = 0; i < count; i++)
        {
            _workers[i] = new Thread(Work) { IsBackground = true, Name = $"OttoStart icons {i + 1}" };
            _workers[i].SetApartmentState(ApartmentState.STA);
            _workers[i].Start();
        }
    }

    /// <summary>Half the logical processors, 1 to 4.</summary>
    public static int DefaultWorkerCount => Math.Clamp(Environment.ProcessorCount / 2, 1, 4);

    /// <summary>Raised on the UI thread after an icon is set, with the time its extraction took. For diagnostics.</summary>
    internal event Action<AppIcon, TimeSpan>? Loaded;

    /// <summary>Device pixels for a DIP size at a DPI scale (1.0 = 96 DPI), rounded up.</summary>
    public static int PixelSize(double dipSize, double dpiScale) =>
        Math.Max(1, (int)Math.Ceiling(dipSize * dpiScale - 0.001));

    /// <summary>The app's icon for <paramref name="dipSize"/> DIPs on a monitor with <paramref name="dpiScale"/>.</summary>
    public AppIcon Get(AppEntry app, double dipSize, double dpiScale) => Get(app, PixelSize(dipSize, dpiScale));

    /// <summary>
    /// The app's icon at <paramref name="pixelSize"/> device pixels. The first call for a size queues the
    /// load; later calls return the same object. After a DPI change, ask again with the new size.
    /// </summary>
    public AppIcon Get(AppEntry app, int pixelSize)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(pixelSize, 1);
        if (_icons.TryGetValue((app.AppId, pixelSize), out var icon))
            return icon;

        icon = new AppIcon(app.AppId, pixelSize);
        _icons.Add((app.AppId, pixelSize), icon);
        Enqueue(icon, app);
        return icon;
    }

    /// <summary>
    /// Reloads every cached size of the app (e.g. after a re-scan found its shortcut changed). The current
    /// image stays until the new one is ready.
    /// </summary>
    public void Refresh(AppEntry app)
    {
        foreach (var icon in _icons.Values.Where(i => AppIds.Comparer.Equals(i.AppId, app.AppId)).ToList())
            Enqueue(icon, app);
    }

    /// <summary>Drops all cached sizes of an app that is gone. Existing <see cref="AppIcon"/> objects keep their image.</summary>
    public void Remove(string appId)
    {
        foreach (var key in _icons.Keys.Where(k => AppIds.Comparer.Equals(k.AppId, appId)).ToList())
            _icons.Remove(key);
    }

    /// <summary>
    /// Stops the workers: queued loads are abandoned and no further results are posted. Waits at most
    /// ~0.5 s in total for a worker that is inside a shell call (they are background threads anyway).
    /// </summary>
    public void Dispose()
    {
        if (_stop.IsCancellationRequested)
            return;
        _stop.Cancel();
        _queue.CompleteAdding();
        var deadline = Stopwatch.StartNew();
        foreach (var worker in _workers)
            worker.Join(TimeSpan.FromMilliseconds(Math.Max(0, 500 - deadline.ElapsedMilliseconds)));
    }

    private void Enqueue(AppIcon icon, AppEntry app)
    {
        var version = icon.NextRequestVersion();
        if (!_queue.IsAddingCompleted)
            _queue.TryAdd(new WorkItem(icon, app, version));
    }

    private void Work()
    {
        try
        {
            foreach (var item in _queue.GetConsumingEnumerable(_stop.Token))
            {
                // A newer Refresh of this icon is queued behind this one: skip the stale load.
                if (item.Version != item.Icon.CurrentRequestVersion)
                    continue;
                Load(item);
            }
        }
        catch (OperationCanceledException)
        {
            // Disposed.
        }
    }

    private void Load(WorkItem item)
    {
        var watch = Stopwatch.StartNew();
        BitmapSource? image;
        var isFallback = false;
        try
        {
            image = IconExtractor.TryExtract(item.App, item.Icon.PixelSize);
        }
        catch (Exception e)
        {
            // TryExtract doesn't throw; this is a last line of defence so one icon can't stop a worker.
            Debug.WriteLine($"Icon for {item.App.AppId} failed: {e}");
            image = null;
        }

        if (image is null)
        {
            isFallback = true;
            image = _generic.GetOrAdd(item.Icon.PixelSize, IconExtractor.TryGenericIcon);
        }

        var elapsed = watch.Elapsed;
        if (_stop.IsCancellationRequested)
            return;
        _dispatcher.BeginInvoke(DispatcherPriority.Background, () =>
        {
            if (item.Version != item.Icon.CurrentRequestVersion)
                return; // a newer Refresh is on its way
            item.Icon.SetImage(image, isFallback);
            Loaded?.Invoke(item.Icon, elapsed);
        });
    }

    private sealed record WorkItem(AppIcon Icon, AppEntry App, int Version);

    private sealed class KeyComparer : IEqualityComparer<(string AppId, int Size)>
    {
        public static readonly KeyComparer Instance = new();

        public bool Equals((string AppId, int Size) x, (string AppId, int Size) y) =>
            x.Size == y.Size && AppIds.Comparer.Equals(x.AppId, y.AppId);

        public int GetHashCode((string AppId, int Size) key) =>
            HashCode.Combine(AppIds.Comparer.GetHashCode(key.AppId), key.Size);
    }
}
