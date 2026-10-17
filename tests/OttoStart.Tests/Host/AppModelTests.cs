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

    [Fact]
    public void Drop_MergeCreatesAFolder_SavesIt_AndRaisesChangedBeforeReturning()
    {
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        model.ChangeState(s => s.Pin("a") & s.Pin("b"));
        var a = model.State.Pinned[0].Key;
        var b = model.State.Pinned[1].Key;
        var foldersSeenByChanged = new List<int>();
        model.Changed += () => foldersSeenByChanged.Add(model.State.Pinned.OfType<PinnedFolder>().Count());

        var result = model.Drop(DragSource.FromGrid(b), a, DropPosition.Merge);

        Assert.True(result.Applied);
        var folder = Assert.IsType<PinnedFolder>(Assert.Single(model.State.Pinned));
        Assert.Equal(result.CreatedFolderKey, folder.Key);
        Assert.Equal([1], foldersSeenByChanged);
        var saved = Assert.IsType<PinnedFolder>(Assert.Single(Saved().Pinned));
        Assert.Equal(folder.Key, saved.Key);
        Assert.Equal(["a", "b"], saved.Items);
        Assert.Contains("Drop:", LogText);
    }

    [Fact]
    public void Drop_OutOfATwoAppFolder_TurnsItBackIntoAnApp_AndSaves()
    {
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        model.ChangeState(s => s.Pin("a") & s.Pin("b") & s.Pin("c"));
        var created = model.Drop(DragSource.FromGrid(model.State.Pinned[1].Key), model.State.Pinned[0].Key, DropPosition.Merge);
        var folderKey = created.CreatedFolderKey!.Value;

        var result = model.Drop(DragSource.FromFolder(folderKey, "b"), model.State.Pinned[1].Key, DropPosition.After);

        Assert.True(result.Applied);
        Assert.Equal(["a", "c", "b"], Saved().Pinned.Select(e => ((PinnedApp)e).AppId));
    }

    [Fact]
    public void Drop_InvalidOrOnThePlaceholder_ChangesNothing()
    {
        var model = new AppModel(new StateStore(_statePath), TimeProvider.System, _log);
        Assert.False(model.Drop(DragSource.FromGrid(Guid.NewGuid()), Guid.NewGuid(), DropPosition.Before).Applied);
        Assert.False(File.Exists(_statePath));

        var store = new StateStore(_statePath);
        model.AdoptLoad(store.Load());
        model.ChangeState(s => s.Pin("a"));
        var changes = 0;
        model.Changed += () => changes++;
        var key = model.State.Pinned[0].Key;
        Assert.False(model.Drop(DragSource.FromGrid(key), key, DropPosition.Merge).Applied);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void DropAtEnd_OutOfAFolder_MovesTheAppToTheEnd_Saves_AndRaisesChanged()
    {
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        model.ChangeState(s => s.Pin("a") & s.Pin("b") & s.Pin("c"));
        var folderKey = model.Drop(DragSource.FromGrid(model.State.Pinned[1].Key), model.State.Pinned[0].Key,
            DropPosition.Merge).CreatedFolderKey!.Value; // Folder[a,b] c
        var changes = 0;
        model.Changed += () => changes++;

        var result = model.DropAtEnd(DragSource.FromFolder(folderKey, "a"));

        Assert.True(result.Applied);
        Assert.Equal(1, changes);
        Assert.Equal(["b", "c", "a"], Saved().Pinned.Select(e => ((PinnedApp)e).AppId));
        Assert.Contains("at the end; applied True", LogText);
    }

    [Fact]
    public void ReorderInFolder_MovesTheAppWithinTheFolder_Saves_AndRaisesChanged()
    {
        var model = new AppModel(new StateStore(_statePath), TimeProvider.System, _log);
        Assert.False(model.ReorderInFolder(DragSource.FromFolder(Guid.NewGuid(), "a"), "b", DropPosition.Before).Applied);
        Assert.False(File.Exists(_statePath));

        var store = new StateStore(_statePath);
        model.AdoptLoad(store.Load());
        model.ChangeState(s => s.Pin("a") & s.Pin("b") & s.Pin("c"));
        var folderKey = model.Drop(DragSource.FromGrid(model.State.Pinned[1].Key), model.State.Pinned[0].Key,
            DropPosition.Merge).CreatedFolderKey!.Value; // Folder[a,b] c
        var changes = 0;
        model.Changed += () => changes++;

        var result = model.ReorderInFolder(DragSource.FromFolder(folderKey, "b"), "a", DropPosition.Before);

        Assert.True(result.Applied);
        Assert.Null(result.CreatedFolderKey);
        Assert.Equal(1, changes);
        var saved = Assert.IsType<PinnedFolder>(Saved().Pinned[0]);
        Assert.Equal(folderKey, saved.Key);
        Assert.Equal(["b", "a"], saved.Items);
        Assert.Contains("a sibling; applied True", LogText);

        // Already in that place: nothing changes.
        Assert.False(model.ReorderInFolder(DragSource.FromFolder(folderKey, "b"), "a", DropPosition.Before).Applied);
        Assert.Equal(1, changes);
    }

    [Fact]
    public void DropAtEnd_TheLastEntryOrOnThePlaceholder_ChangesNothing()
    {
        var model = new AppModel(new StateStore(_statePath), TimeProvider.System, _log);
        Assert.False(model.DropAtEnd(DragSource.FromGrid(Guid.NewGuid())).Applied);
        Assert.False(File.Exists(_statePath));

        var store = new StateStore(_statePath);
        model.AdoptLoad(store.Load());
        model.ChangeState(s => s.Pin("a") & s.Pin("b"));
        var changes = 0;
        model.Changed += () => changes++;
        Assert.False(model.DropAtEnd(DragSource.FromGrid(model.State.Pinned[1].Key)).Applied);
        Assert.Equal(0, changes);
    }

    [Fact]
    public void Ungroup_ThroughChangeState_IsSaved()
    {
        var store = new StateStore(_statePath);
        var model = new AppModel(store, TimeProvider.System, _log);
        model.AdoptLoad(store.Load());
        model.ChangeState(s => s.Pin("x") & s.Pin("a") & s.Pin("b"));
        var folderKey = model.Drop(DragSource.FromGrid(model.State.Pinned[2].Key), model.State.Pinned[1].Key,
            DropPosition.Merge).CreatedFolderKey!.Value; // x Folder[a,b]
        model.ChangeState(s => s.RenameFolder(folderKey, "Work") == RenameResult.Changed);

        Assert.True(model.ChangeState(s => s.UngroupFolder(folderKey)));

        var saved = Saved();
        Assert.Equal(["x", "a", "b"], saved.Pinned.Select(e => ((PinnedApp)e).AppId));
        Assert.DoesNotContain("Work", File.ReadAllText(_statePath));
    }
}
