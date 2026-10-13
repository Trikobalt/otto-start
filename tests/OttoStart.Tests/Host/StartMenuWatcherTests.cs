using System.Diagnostics;
using System.IO;
using OttoStart.Core.Inventory;
using OttoStart.Host;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Host;

/// <summary>Watcher and re-scan on temp folders (never the real Start Menu).</summary>
public sealed class StartMenuWatcherTests : IDisposable
{
    private readonly TempFolder _dir = new();
    private readonly Logger _log;
    private readonly string _root;
    private readonly Xunit.Abstractions.ITestOutputHelper _output;

    public StartMenuWatcherTests(Xunit.Abstractions.ITestOutputHelper output)
    {
        _output = output;
        _log = new Logger(Path.Combine(_dir.Path, "log.txt"));
        _root = Directory.CreateDirectory(Path.Combine(_dir.Path, "Programs")).FullName;
    }

    public void Dispose() => _dir.Dispose();

    private static void WriteUrl(string path, string url) =>
        File.WriteAllText(path, $"[InternetShortcut]\r\nURL={url}\r\n");

    /// <summary>A real .lnk via WScript.Shell (no interop types needed in this project).</summary>
    private static void WriteLnk(string path, string target)
    {
        var shell = Activator.CreateInstance(Type.GetTypeFromProgID("WScript.Shell")!)!;
        try
        {
            dynamic link = ((dynamic)shell).CreateShortcut(path);
            link.TargetPath = target;
            link.Save();
        }
        finally
        {
            System.Runtime.InteropServices.Marshal.FinalReleaseComObject(shell);
        }
    }

    private static bool Wait(Func<bool> condition, TimeSpan timeout)
    {
        var watch = Stopwatch.StartNew();
        while (!condition())
        {
            if (watch.Elapsed > timeout)
                return false;
            Thread.Sleep(10);
        }

        return true;
    }

    [Theory]
    [InlineData(WatcherChangeTypes.Created, @"C:\p\App.lnk", null, false, true)]
    [InlineData(WatcherChangeTypes.Changed, @"C:\p\App.LNK", null, false, true)]
    [InlineData(WatcherChangeTypes.Deleted, @"C:\p\Game.url", null, false, true)]
    [InlineData(WatcherChangeTypes.Renamed, @"C:\p\App.tmp", @"C:\p\App.lnk", false, true)]
    [InlineData(WatcherChangeTypes.Renamed, @"C:\p\App.lnk", @"C:\p\x.tmp", false, true)]
    [InlineData(WatcherChangeTypes.Created, @"C:\p\Folder", null, true, true)]
    [InlineData(WatcherChangeTypes.Created, @"C:\p\Readme.txt", null, false, false)]
    [InlineData(WatcherChangeTypes.Created, @"C:\p\desktop.ini", null, false, false)]
    [InlineData(WatcherChangeTypes.Changed, @"C:\p\Folder", null, true, false)]
    [InlineData(WatcherChangeTypes.Changed, @"C:\p\desktop.ini", null, false, false)]
    [InlineData(WatcherChangeTypes.Deleted, @"C:\p\Folder", null, false, true)]
    [InlineData(WatcherChangeTypes.Deleted, @"C:\p\Folder 1.2", null, false, true)]
    [InlineData(WatcherChangeTypes.Deleted, @"C:\p\desktop.ini", null, false, false)]
    [InlineData(WatcherChangeTypes.Renamed, @"C:\p\New folder", @"C:\p\Old folder", true, true)]
    [InlineData(WatcherChangeTypes.Renamed, @"C:\p\a.txt", @"C:\p\b.txt", false, false)]
    public void IsRelevant(WatcherChangeTypes change, string path, string? oldPath, bool isDirectory, bool expected) =>
        Assert.Equal(expected, StartMenuWatcher.IsRelevant(change, path, oldPath, _ => isDirectory));

    [Fact]
    public void AddingRemovingShortcutsAndFolders_RaisesChange()
    {
        var changes = 0;
        using var watcher = new StartMenuWatcher([_root], () => Interlocked.Increment(ref changes), _log);
        Assert.Equal([_root], watcher.WatchedRoots);

        void Expect(Action action)
        {
            var before = Volatile.Read(ref changes);
            action();
            Assert.True(Wait(() => Volatile.Read(ref changes) > before, TimeSpan.FromSeconds(2)));
        }

        var sub = Path.Combine(_root, "Tools");
        Expect(() => Directory.CreateDirectory(sub));
        Expect(() => WriteUrl(Path.Combine(sub, "Game.url"), "steam://rungameid/1"));
        Expect(() => File.Move(Path.Combine(sub, "Game.url"), Path.Combine(sub, "Game2.url")));
        Expect(() => File.Delete(Path.Combine(sub, "Game2.url")));
        Expect(() => Directory.Delete(sub));
    }

    [Fact]
    public void IrrelevantFiles_DoNotRaiseChange()
    {
        var changes = 0;
        using var watcher = new StartMenuWatcher([_root], () => Interlocked.Increment(ref changes), _log);
        File.WriteAllText(Path.Combine(_root, "notes.txt"), "x");
        File.AppendAllText(Path.Combine(_root, "notes.txt"), "y");
        Thread.Sleep(300);
        Assert.Equal(0, Volatile.Read(ref changes));
    }

    [Fact]
    public void MissingRoot_IsSkippedAndLogged()
    {
        var missing = Path.Combine(_dir.Path, "nope");
        using var watcher = new StartMenuWatcher([missing, _root], () => { }, _log);
        Assert.Equal([_root], watcher.WatchedRoots);
        Assert.Contains("not watched (missing)", File.ReadAllText(_log.FilePath));
    }

    [Fact]
    public void AfterDispose_NoChanges()
    {
        var changes = 0;
        var watcher = new StartMenuWatcher([_root], () => Interlocked.Increment(ref changes), _log);
        watcher.Dispose();
        WriteUrl(Path.Combine(_root, "Game.url"), "steam://rungameid/1");
        Thread.Sleep(300);
        Assert.Equal(0, Volatile.Read(ref changes));
    }

    /// <summary>
    /// PLAN step 7 verify: adding or removing a .lnk updates the inventory within about 1 s. The real
    /// pipeline (watcher → debouncer 200 ms/1 s → Start Menu scan → merge), on a temp root.
    /// </summary>
    [Fact]
    public void AddOrRemoveShortcut_UpdatesInventoryWithinAboutOneSecond()
    {
        AppInventory? latest = null;
        var scanner = new InventoryScanner(
            () => new StartMenuScanner([_root]).Scan(),
            () => new ScanResult<AppEntry>([], true),
            (inventory, _) => Volatile.Write(ref latest, inventory),
            _log);
        using var debouncer = new Debouncer(TimeSpan.FromMilliseconds(200), TimeSpan.FromSeconds(1),
            () => scanner.Request(ScanKind.Shortcuts));
        using var watcher = new StartMenuWatcher([_root], debouncer.Trigger, _log);
        scanner.Request(ScanKind.All);
        Assert.True(Wait(() => Volatile.Read(ref latest) is not null, TimeSpan.FromSeconds(5)));
        Assert.Empty(latest!.Apps);

        var target = Path.Combine(Environment.SystemDirectory, "notepad.exe");
        var lnk = Path.Combine(_root, "Editors", "My Notepad.lnk");
        var url = Path.Combine(_root, "My Game.url");
        Directory.CreateDirectory(Path.GetDirectoryName(lnk)!);

        var watch = Stopwatch.StartNew();
        WriteLnk(lnk, target);
        Assert.True(Wait(() => Volatile.Read(ref latest)!.Apps.Any(a => a.ShortcutPath == lnk), TimeSpan.FromSeconds(3)));
        var addLnk = watch.Elapsed;

        watch.Restart();
        WriteUrl(url, "steam://rungameid/42");
        Assert.True(Wait(() => Volatile.Read(ref latest)!.Apps.Any(a => a.AppId == "steam://rungameid/42"), TimeSpan.FromSeconds(3)));
        var addUrl = watch.Elapsed;

        watch.Restart();
        File.Delete(lnk);
        Assert.True(Wait(() => Volatile.Read(ref latest)!.Apps.All(a => a.ShortcutPath != lnk), TimeSpan.FromSeconds(3)));
        var remove = watch.Elapsed;

        Assert.Empty(latest!.Folders); // the Editors folder is empty now, so it is gone
        _output.WriteLine($"add .lnk {addLnk.TotalMilliseconds:F0} ms, add .url {addUrl.TotalMilliseconds:F0} ms, remove {remove.TotalMilliseconds:F0} ms");
        // About 1 s: 200 ms quiet + a scan of a tiny folder. Generous bound for a loaded test machine.
        Assert.All(new[] { addLnk, addUrl, remove }, t => Assert.True(t < TimeSpan.FromSeconds(1.5), $"took {t}"));
        scanner.Dispose();
    }
}
