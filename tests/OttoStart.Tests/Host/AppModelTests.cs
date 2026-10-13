using System.IO;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Host;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Host;

public sealed class AppModelTests : IDisposable
{
    private static readonly DateTimeOffset LongAgo = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly TempFolder _dir = new();
    private readonly Logger _log;
    private readonly string _statePath;

    public AppModelTests()
    {
        _log = new Logger(Path.Combine(_dir.Path, "log.txt"));
        _statePath = Path.Combine(_dir.Path, "state.json");
    }

    public void Dispose() => _dir.Dispose();

    private static AppEntry App(string id) => new() { AppId = id, Name = id.ToUpperInvariant(), InstallDate = LongAgo };

    private static AppInventory Inventory(params string[] ids) => new(ids.Select(App), isComplete: true);

    /// <summary>Writes a real state file with "a" pinned and launched.</summary>
    private void WriteUserState()
    {
        var state = new StartState();
        state.Pin("a");
        state.MarkLaunched("a");
        Assert.True(new StateStore(_statePath).Save(state));
    }

    private StartState Saved() => new StateStore(_statePath).Load().State;

    private string LogText => File.ReadAllText(_log.FilePath);

    [Fact]
    public void BeforeLoad_NothingIsSaved_AndNotScannedIsNotReconciled()
    {
        var model = new AppModel(new StateStore(_statePath), TimeProvider.System, _log);
        Assert.Same(AppInventory.NotScanned, model.Inventory);
        Assert.False(model.StateReady);
        Assert.False(model.Save());

        model.AdoptInventory(Inventory("a", "b"));
        Assert.False(File.Exists(_statePath));
        Assert.Equal(2, model.State.FirstSeen.Count); // the placeholder is reconciled, but never saved
    }

    [Fact]
    public void ScanThenLoad_ReconcilesTheLoadedStateAndSaves()
    {
        WriteUserState();
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptInventory(Inventory("a", "b"));

        model.AdoptLoad(store.Load());

        Assert.True(model.StateReady);
        Assert.True(model.State.IsPinned("a"));
        var saved = Saved();
        Assert.True(saved.IsPinned("a"));
        Assert.Equal(["a", "b"], saved.FirstSeen.Keys.Order());
        Assert.Contains("State load: Loaded", LogText);
    }

    [Fact]
    public void LoadThenScan_ReconcilesAndSaves_OnlyWhenChanged()
    {
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        Assert.False(File.Exists(_statePath)); // Missing: nothing to save yet

        model.AdoptInventory(Inventory("a"));
        Assert.True(File.Exists(_statePath));
        var written = File.GetLastWriteTimeUtc(_statePath);
        File.SetLastWriteTimeUtc(_statePath, written.AddHours(-1));

        model.AdoptInventory(Inventory("a")); // nothing new
        Assert.Equal(written.AddHours(-1), File.GetLastWriteTimeUtc(_statePath));
    }

    [Fact]
    public void AdoptInventory_ReturnsTheDiff_AndRaisesChanged()
    {
        var model = new AppModel(new StateStore(_statePath), TimeProvider.System, _log);
        var changes = 0;
        model.Changed += () => changes++;
        var first = model.AdoptInventory(Inventory("a", "b"));
        Assert.Equal(["a", "b"], first.Added.Select(a => a.AppId));
        var second = model.AdoptInventory(Inventory("b", "c"));
        Assert.Equal(["c"], second.Added.Select(a => a.AppId));
        Assert.Equal(["a"], second.Removed);
        Assert.Equal(2, changes);
    }

    [Fact]
    public async Task Unreadable_StaysPlaceholder_ThenReloadAdoptsTheFile()
    {
        WriteUserState();
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptInventory(Inventory("a", "b"));

        StateLoadResult locked;
        using (new FileStream(_statePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            locked = store.Load(); // ~1 s of retries
            Assert.Equal(StateLoadStatus.Unreadable, locked.Status);
            model.AdoptLoad(locked);

            Assert.True(model.NeedsReload);
            Assert.False(model.StateReady);
            Assert.False(model.State.IsPinned("a"));
            model.RecordLaunched("b"); // remembered, shown at once, not saved
            Assert.True(model.State.IsLaunched("b"));
            Assert.False(model.Save());

            // A reload while still locked changes nothing.
            await model.ReloadAsync();
            Assert.True(model.NeedsReload);
        }

        Assert.Contains("State load: Unreadable", LogText);
        // The user's file was never overwritten by the placeholder.
        Assert.True(Saved().IsPinned("a"));
        Assert.False(Saved().IsLaunched("b"));

        await model.ReloadAsync();

        Assert.False(model.NeedsReload);
        Assert.True(model.StateReady);
        Assert.True(model.State.IsPinned("a"));
        Assert.True(model.State.IsLaunched("a"));
        Assert.True(model.State.IsLaunched("b")); // the launch from the placeholder period
        var saved = Saved();
        Assert.True(saved.IsPinned("a"));
        Assert.True(saved.IsLaunched("b"));
        Assert.Equal(["a", "b"], saved.FirstSeen.Keys.Order()); // reconciled with the current inventory
    }

    [Fact]
    public async Task Reload_WhenNotNeeded_DoesNothing()
    {
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        var state = model.State;
        await model.ReloadAsync();
        Assert.Same(state, model.State);
    }

    [Fact]
    public void RecordLaunched_SavesOnce()
    {
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        model.RecordLaunched("a");
        Assert.True(Saved().IsLaunched("a"));
        File.Delete(_statePath);
        model.RecordLaunched("a"); // already launched: no change, no save
        Assert.False(File.Exists(_statePath));
    }

    [Fact]
    public void CorruptFile_IsLoggedWithBackup_AndStateIsUsable()
    {
        File.WriteAllText(_statePath, "not json");
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        Assert.True(model.StateReady);
        Assert.Contains("State load: Corrupt; bad file moved to", LogText);
    }

    [Fact]
    public void ChangeState_SavesAndRaisesChanged_OnlyWhenSomethingChanged()
    {
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        var changes = 0;
        model.Changed += () => changes++;

        Assert.True(model.ChangeState(s => s.Pin("a")));
        Assert.Equal(1, changes);
        Assert.True(Saved().IsPinned("a"));

        Assert.False(model.ChangeState(s => s.Pin("a"))); // already pinned: nothing to save
        Assert.Equal(1, changes);
    }

    [Fact]
    public void ChangeState_RefusedOnThePlaceholder()
    {
        var model = new AppModel(new StateStore(_statePath), TimeProvider.System, _log);
        var ran = false;

        Assert.False(model.ChangeState(s =>
        {
            ran = true;
            return s.Pin("a");
        }));
        Assert.False(ran);
        Assert.False(model.State.IsPinned("a"));
        Assert.False(File.Exists(_statePath));
    }
}
