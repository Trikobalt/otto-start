using System.IO;
using OttoStart.Core.Inventory;
using OttoStart.Host;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Host;

public sealed class InventoryScannerTests : IDisposable
{
    private readonly TempFolder _dir = new();
    private readonly Logger _log;
    private readonly List<(AppInventory Inventory, ScanReport Report)> _results = [];
    private int _shortcutScans;
    private int _packagedScans;

    public InventoryScannerTests() => _log = new Logger(Path.Combine(_dir.Path, "log.txt"));

    public void Dispose() => _dir.Dispose();

    private static AppEntry App(string id, bool packaged = false) =>
        new() { AppId = id, Name = id, InstallDate = default, IsPackaged = packaged, AppUserModelId = packaged ? id : null };

    private InventoryScanner Create(Func<AppInventory>? shortcuts = null, Func<ScanResult<AppEntry>>? packaged = null,
        ManualResetEventSlim? gate = null, ManualResetEventSlim? started = null) =>
        new(() =>
            {
                started?.Set();
                gate?.Wait();
                Interlocked.Increment(ref _shortcutScans);
                return shortcuts?.Invoke() ?? new AppInventory([App(@"c:\a.exe")], isComplete: true);
            },
            () =>
            {
                Interlocked.Increment(ref _packagedScans);
                return packaged?.Invoke() ?? new ScanResult<AppEntry>([App("P!App", packaged: true)], true);
            },
            (inventory, report) => { lock (_results) _results.Add((inventory, report)); },
            _log);

    [Fact]
    public async Task FirstRequest_ScansBothParts_AndMerges()
    {
        var scanner = Create();
        scanner.Request(ScanKind.Shortcuts); // the first scan covers both parts anyway
        await scanner.IdleAsync();

        var (inventory, report) = Assert.Single(_results);
        Assert.Equal([@"c:\a.exe", "P!App"], inventory.Apps.Select(a => a.AppId).Order());
        Assert.True(inventory.IsComplete);
        Assert.Equal(ScanKind.All, report.Kind);
        Assert.NotNull(report.ShortcutTime);
        Assert.NotNull(report.PackagedTime);
    }

    [Fact]
    public async Task LaterRequest_ReusesTheOtherPart()
    {
        var scanner = Create();
        scanner.Request(ScanKind.All);
        await scanner.IdleAsync();
        scanner.Request(ScanKind.Shortcuts);
        await scanner.IdleAsync();

        Assert.Equal(2, _shortcutScans);
        Assert.Equal(1, _packagedScans);
        Assert.Equal(2, _results[1].Inventory.Apps.Count);
        Assert.Null(_results[1].Report.PackagedTime);
        Assert.Contains("packaged 1 (complete True, reused)", _results[1].Report.ToString());
    }

    [Fact]
    public async Task RequestsDuringAScan_AreMergedIntoOneFollowUp()
    {
        using var gate = new ManualResetEventSlim(false);
        using var started = new ManualResetEventSlim(false);
        var scanner = Create(gate: gate, started: started);
        scanner.Request(ScanKind.All);
        Assert.True(started.Wait(TimeSpan.FromSeconds(10)), "first scan never started");
        for (var i = 0; i < 10; i++)
            scanner.Request(ScanKind.Shortcuts);
        scanner.Request(ScanKind.Packaged);
        gate.Set();
        await scanner.IdleAsync();

        Assert.Equal(2, _results.Count);
        Assert.Equal(2, _shortcutScans);
        Assert.Equal(2, _packagedScans);
        Assert.Equal(ScanKind.All, _results[1].Report.Kind);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(false, true, false)]
    [InlineData(true, false, false)]
    public async Task Complete_OnlyIfBothPartsAre(bool shortcuts, bool packaged, bool expected)
    {
        var scanner = Create(
            () => new AppInventory([App(@"c:\a.exe")], shortcuts),
            () => new ScanResult<AppEntry>([], packaged));
        scanner.Request(ScanKind.All);
        await scanner.IdleAsync();
        Assert.Equal(expected, _results[0].Inventory.IsComplete);
    }

    [Fact]
    public async Task ScannerBug_IsLogged_AndTheWorkerKeepsGoing()
    {
        var fail = true;
        var scanner = Create(() => fail ? throw new InvalidOperationException("bug") : new AppInventory([], true));
        scanner.Request(ScanKind.All);
        await scanner.IdleAsync();
        Assert.Empty(_results);
        Assert.Contains("Scan (All) failed: System.InvalidOperationException: bug", File.ReadAllText(_log.FilePath));

        fail = false;
        scanner.Request(ScanKind.Shortcuts);
        await scanner.IdleAsync();
        Assert.Single(_results);
    }

    [Fact]
    public async Task AfterDispose_NothingIsReported()
    {
        var scanner = Create();
        scanner.Dispose();
        scanner.Request(ScanKind.All);
        await scanner.IdleAsync();
        Assert.Empty(_results);
    }
}
