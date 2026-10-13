using System.Diagnostics;
using System.IO;
using System.Windows.Threading;
using OttoStart.Core.Inventory;
using OttoStart.Icons;

namespace OttoStart.Tests.Icons;

public class IconCacheTests
{
    /// <summary>Runs <paramref name="body"/> on a fresh STA thread with its own dispatcher, like the UI thread.</summary>
    private static void OnUiThread(Action body)
    {
        Exception? failure = null;
        var thread = new Thread(() =>
        {
            try
            {
                body();
            }
            catch (Exception e)
            {
                failure = e;
            }
            finally
            {
                Dispatcher.CurrentDispatcher.InvokeShutdown();
            }
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        if (failure is not null)
            throw new Xunit.Sdk.XunitException(failure.ToString());
    }

    /// <summary>Pumps the dispatcher until <paramref name="done"/> or the timeout.</summary>
    private static void PumpUntil(Func<bool> done, TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        while (!done() && watch.Elapsed < timeout)
        {
            var frame = new DispatcherFrame();
            Dispatcher.CurrentDispatcher.BeginInvoke(DispatcherPriority.SystemIdle, () => frame.Continue = false);
            Dispatcher.PushFrame(frame);
            Thread.Sleep(5);
        }
    }

    private static AppEntry Missing(string dir, int i) => new()
    {
        AppId = $"missing{i}", Name = $"m{i}", InstallDate = default, ShortcutPath = Path.Combine(dir, $"missing{i}.lnk"),
    };

    [Fact]
    public void Get_BrokenApp_EndsWithGenericIcon()
    {
        using var dir = new TempFolder();
        OnUiThread(() =>
        {
            using var cache = new IconCache(Dispatcher.CurrentDispatcher, 1);
            var icon = cache.Get(Missing(dir.Path, 0), 24);
            Assert.Null(icon.Image);

            PumpUntil(() => icon.IsLoaded, TimeSpan.FromSeconds(10));

            Assert.True(icon.IsLoaded);
            Assert.True(icon.IsFallback);
            Assert.Same(icon, cache.Get(Missing(dir.Path, 0), 24));
            Assert.NotSame(icon, cache.Get(Missing(dir.Path, 0), 48));
        });
    }

    [Fact]
    public void Get_ReturnsAtOnce_AndRaisesChangesOnTheUiThread()
    {
        using var dir = new TempFolder();
        OnUiThread(() =>
        {
            var uiThread = Environment.CurrentManagedThreadId;
            using var cache = new IconCache(Dispatcher.CurrentDispatcher, 2);
            var raisedOn = new List<int>();
            var icons = Enumerable.Range(0, 20).Select(i => cache.Get(Missing(dir.Path, i), 32)).ToList();
            foreach (var icon in icons)
                icon.PropertyChanged += (_, _) => raisedOn.Add(Environment.CurrentManagedThreadId);

            PumpUntil(() => icons.All(i => i.IsLoaded), TimeSpan.FromSeconds(20));

            Assert.All(icons, i => Assert.True(i.IsLoaded));
            Assert.NotEmpty(raisedOn);
            Assert.All(raisedOn, id => Assert.Equal(uiThread, id));
        });
    }

    [Fact]
    public void Refresh_ManyTimes_AppliesOnlyTheNewestLoad()
    {
        using var dir = new TempFolder();
        OnUiThread(() =>
        {
            using var cache = new IconCache(Dispatcher.CurrentDispatcher, 1);
            var app = Missing(dir.Path, 0);
            var icon = cache.Get(app, 24);
            var loads = 0;
            cache.Loaded += (i, _) => { if (i == icon) loads++; };
            for (var i = 0; i < 5; i++)
                cache.Refresh(app);

            PumpUntil(() => icon.IsLoaded, TimeSpan.FromSeconds(10));
            PumpUntil(() => false, TimeSpan.FromMilliseconds(300)); // let any stray result arrive

            Assert.Equal(1, loads);
        });
    }

    [Fact]
    public void Dispose_WithLotsQueued_ReturnsQuicklyAndPostsNothingMore()
    {
        using var dir = new TempFolder();
        OnUiThread(() =>
        {
            var cache = new IconCache(Dispatcher.CurrentDispatcher, 2);
            var icons = Enumerable.Range(0, 2000).Select(i => cache.Get(Missing(dir.Path, i), 32)).ToList();

            var watch = Stopwatch.StartNew();
            cache.Dispose();
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1), $"Dispose took {watch.Elapsed}");

            PumpUntil(() => false, TimeSpan.FromMilliseconds(300));
            Assert.True(icons.Count(i => i.IsLoaded) < 100, "queued loads should be abandoned");
            cache.Dispose(); // twice is harmless
        });
    }

    [Theory]
    [InlineData(34, 1.0, 34)]
    [InlineData(34, 1.25, 43)]
    [InlineData(34, 1.5, 51)]
    [InlineData(11, 1.5, 17)]
    [InlineData(24, 2.0, 48)]
    [InlineData(32, 1.75, 56)]
    public void PixelSize_RoundsUp(double dip, double scale, int expected) =>
        Assert.Equal(expected, IconCache.PixelSize(dip, scale));

    [Fact]
    public void DipSizes_IncludeTheMiniPreviewCells() =>
        Assert.Equal([11, 24, 28, 32, 34], IconCache.DipSizes);
}
