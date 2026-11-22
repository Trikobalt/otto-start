using System.Collections.Specialized;
using System.ComponentModel;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Icons;
using OttoStart.ViewModels;

namespace OttoStart.Tests.ViewModels;

public class PinnedViewModelTests
{
    private static readonly DateTimeOffset LongAgo = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    /// <summary>Like IconCache: one <see cref="AppIcon"/> per appId and pixel size; records every request.</summary>
    private sealed class FakeIcons
    {
        private readonly Dictionary<(string, int), AppIcon> _icons = [];

        public List<(string AppId, double Dip, double Scale)> Requests { get; } = [];

        public AppIcon Get(AppEntry app, double dip, double scale)
        {
            Requests.Add((app.AppId, dip, scale));
            var px = IconCache.PixelSize(dip, scale);
            if (!_icons.TryGetValue((app.AppId, px), out var icon))
                _icons[(app.AppId, px)] = icon = new AppIcon(app.AppId, px);
            return icon;
        }
    }

    private readonly FakeIcons _icons = new();
    private readonly List<AppEntry> _launched = [];
    private Func<AppEntry, Task> _launch;

    public PinnedViewModelTests()
    {
        _launch = app =>
        {
            _launched.Add(app);
            return Task.CompletedTask;
        };
    }

    private PinnedViewModel NewViewModel() => new(_icons.Get, app => _launch(app));

    private static AppEntry App(string id, string? name = null, string? shortcut = null) =>
        new() { AppId = id, Name = name ?? id.ToUpperInvariant(), InstallDate = LongAgo, ShortcutPath = shortcut };

    private static AppInventory Inventory(params string[] ids) => new(ids.Select(id => App(id)), isComplete: true);

    private static AppInventory Inventory(IEnumerable<AppEntry> apps) => new(apps, isComplete: true);

    private static string[] Ids(int count, string prefix = "app") => Enumerable.Range(1, count).Select(i => $"{prefix}{i:00}").ToArray();

    private static StartState Pinned(params string[] ids)
    {
        var state = new StartState();
        foreach (var id in ids)
            Assert.True(state.Pin(id));
        return state;
    }

    private static StartState WithFolder(StartState state, string folderName, params string[] ids)
    {
        var pinned = state.Pinned.ToList();
        pinned.Add(new PinnedFolder(Guid.NewGuid(), folderName, ids));
        return Rebuild(state, pinned);
    }

    private static StartState Rebuild(StartState state, IEnumerable<PinnedEntry> pinned) =>
        new(pinned, state.Renames, state.Launched, state.FirstSeen, state.MissingSince, state.DismissedNew);

    private static string[] Names(IEnumerable<IPinnedTileViewModel> tiles) => tiles.Select(t => t.Name).ToArray();

    // ---- Show all / Show less -------------------------------------------------------------------

    [Fact]
    public void Collapsed_ShowsTheFirst32_ShowAllShowsEverything()
    {
        var ids = Ids(35);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids), isReady: true);

        Assert.Equal(35, vm.Entries.Count);
        Assert.True(vm.HasMore);
        Assert.False(vm.ShowAll);
        Assert.Equal("Show all", vm.ToggleLabel);
        Assert.Equal(ids.Take(32).Select(id => id.ToUpperInvariant()), Names(vm.Tiles));

        vm.ToggleShowAllCommand.Execute(null);
        Assert.True(vm.ShowAll);
        Assert.Equal("Show less", vm.ToggleLabel);
        Assert.Equal(ids.Select(id => id.ToUpperInvariant()), Names(vm.Tiles));

        vm.ToggleShowAllCommand.Execute(null);
        Assert.False(vm.ShowAll);
        Assert.Equal(32, vm.Tiles.Count);
    }

    [Theory]
    [InlineData(8, 4, 32)]
    [InlineData(6, 3, 18)]
    [InlineData(4, 1, 4)]
    [InlineData(7, 5, 35)]
    public void Layout_ColumnsTimesRows_IsWhatShowsBeforeShowAll(int columns, int rows, int collapsed)
    {
        var ids = Ids(40);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids), isReady: true);

        vm.SetLayout(columns, rows);

        Assert.Equal(columns, vm.Columns);
        Assert.Equal(collapsed, vm.CollapsedCount);
        Assert.Equal(collapsed, vm.Tiles.Count);
        Assert.True(vm.HasMore);
        vm.ShowAll = true;
        Assert.Equal(40, vm.Tiles.Count);
    }

    [Fact]
    public void Layout_ShowAllButtonOnlyWhenPinsAreHidden_AndFollowsTheSettings()
    {
        var ids = Ids(20);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids), isReady: true);
        Assert.False(vm.HasMore); // 20 fit in 8 x 4
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.SetLayout(6, 3); // 18 shown, 2 hidden

        Assert.True(vm.HasMore);
        Assert.Contains(nameof(PinnedViewModel.HasMore), changed);
        Assert.Equal(18, vm.Tiles.Count);

        vm.ShowAll = true;
        vm.SetLayout(8, 4); // everything fits again: Show less switches off
        Assert.False(vm.HasMore);
        Assert.False(vm.ShowAll);
        Assert.Equal(20, vm.Tiles.Count);
    }

    [Fact]
    public void RowReduction_LowersTheVisibleRows_AndNeverBelowOneOrAboveTheSetting()
    {
        var ids = Ids(30);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids), isReady: true);
        vm.SetLayout(8, 5);
        Assert.Equal((5, 5, 30), (vm.RowsMax, vm.VisibleRows, vm.Tiles.Count));
        Assert.False(vm.HasMore);

        vm.SetVisibleRows(2);
        Assert.Equal((5, 2, 16, 16), (vm.RowsMax, vm.VisibleRows, vm.CollapsedCount, vm.Tiles.Count));
        Assert.True(vm.HasMore);

        vm.SetVisibleRows(0);
        Assert.Equal(1, vm.VisibleRows);
        vm.SetVisibleRows(9);
        Assert.Equal(5, vm.VisibleRows);

        // The setting applies on the next open: it resets a reduction.
        vm.SetVisibleRows(2);
        vm.SetLayout(8, 5);
        Assert.Equal(5, vm.VisibleRows);
    }

    [Fact]
    public void RowReduction_WhileExpanded_ShowAllStaysOn_AsLongAsPinsAreHidden()
    {
        var ids = Ids(30);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids), isReady: true);
        vm.SetLayout(8, 3); // 24 shown, 6 hidden
        vm.ShowAll = true;

        vm.SetVisibleRows(2);

        Assert.True(vm.ShowAll);
        Assert.Equal(30, vm.Tiles.Count);
    }

    [Fact]
    public void RevealApp_ExpandsPinned_OnlyWhenThePinIsHidden()
    {
        var ids = Ids(40);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids), isReady: true);
        Assert.Equal(32, vm.Tiles.Count);

        vm.RevealApp(ids[5]); // shown already
        Assert.False(vm.ShowAll);
        vm.RevealApp("nothing-like-it"); // not pinned
        Assert.False(vm.ShowAll);

        vm.RevealApp(ids[39]); // behind "Show all"
        Assert.True(vm.ShowAll);
        Assert.Equal("Show less", vm.ToggleLabel);
        Assert.Equal(40, vm.Tiles.Count);
    }

    [Fact]
    public void Layout_SameValues_ChangeNothing()
    {
        var ids = Ids(40);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids), isReady: true);
        vm.ShowAll = true;

        vm.SetLayout(8, 4);

        Assert.True(vm.ShowAll);
        Assert.Equal(40, vm.Tiles.Count);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(32)]
    public void AtMost32_NoButton_AndShowAllCannotBeTurnedOn(int count)
    {
        var ids = Ids(count);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids), isReady: true);

        Assert.False(vm.HasMore);
        vm.ShowAll = true;
        Assert.False(vm.ShowAll);
        Assert.Equal(count, vm.Tiles.Count);
    }

    [Fact]
    public void ShowAll_SwitchesOff_WhenTheEntriesNoLongerExceed32()
    {
        var ids = Ids(33);
        var state = Pinned(ids);
        var vm = NewViewModel();
        vm.Update(state, Inventory(ids), isReady: true);
        vm.ShowAll = true;

        Assert.True(state.Unpin(ids[0]));
        vm.Update(state, Inventory(ids), isReady: true);

        Assert.False(vm.HasMore);
        Assert.False(vm.ShowAll);
        Assert.Equal("Show all", vm.ToggleLabel);
        Assert.Equal(32, vm.Tiles.Count);
    }

    [Fact]
    public void HiddenEntriesDoNotCountTowardsShowAll()
    {
        var ids = Ids(34);
        var vm = NewViewModel();
        vm.Update(Pinned(ids), Inventory(ids.Take(32).ToArray()), isReady: true); // two are missing from the scan

        Assert.Equal(32, vm.Entries.Count);
        Assert.False(vm.HasMore);
    }

    // ---- Folders --------------------------------------------------------------------------------

    [Fact]
    public void FolderTile_PreviewsItsFirstFourApps_AndListsAllForThePanel()
    {
        var items = Ids(6, "f");
        var state = WithFolder(Pinned("a"), "Office", items);
        Assert.Equal(RenameResult.Changed, state.RenameApp("f02", "F02", "Renamed"));
        var vm = NewViewModel();
        vm.Update(state, Inventory(["a", .. items]), isReady: true);

        var folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);
        Assert.Equal("Office", folder.Name);
        Assert.Equal(["F01", "Renamed", "F03", "F04", "F05", "F06"], folder.Items.Select(i => i.Name));
        Assert.All(folder.Items, i => Assert.Equal(folder.Key, i.FolderKey));
        Assert.All(folder.Items, i => Assert.Equal(32, i.IconSize));
        Assert.Equal(items.Take(4), folder.Preview.Select(icon => icon.AppId));
        Assert.All(folder.Preview, icon => Assert.Equal(11, icon.PixelSize));
    }

    [Fact]
    public void FolderTile_WithFewerThanFourApps_PreviewsThoseItHas()
    {
        var state = WithFolder(new StartState(), "Two", "x", "y");
        var vm = NewViewModel();
        vm.Update(state, Inventory("x", "y"), isReady: true);

        var folder = Assert.IsType<PinnedFolderViewModel>(Assert.Single(vm.Tiles));
        Assert.Equal(["x", "y"], folder.Preview.Select(icon => icon.AppId));
    }

    [Fact]
    public void OnlyOneFolderIsOpen_ClickingItAgainOrCloseClosesIt()
    {
        var state = WithFolder(WithFolder(Pinned("a"), "One", "b", "c"), "Two", "d", "e");
        var vm = NewViewModel();
        vm.Update(state, Inventory("a", "b", "c", "d", "e"), isReady: true);
        var one = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);
        var two = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[2]);

        one.ActivateCommand.Execute(null);
        Assert.Same(one, vm.OpenFolder);
        Assert.True(one.IsOpen);

        two.ActivateCommand.Execute(null);
        Assert.Same(two, vm.OpenFolder);
        Assert.False(one.IsOpen);
        Assert.True(two.IsOpen);

        two.ActivateCommand.Execute(null);
        Assert.Null(vm.OpenFolder);
        Assert.False(two.IsOpen);

        one.ActivateCommand.Execute(null);
        vm.CloseFolderCommand.Execute(null);
        Assert.Null(vm.OpenFolder);
        Assert.False(one.IsOpen);
        Assert.Empty(_launched);
    }

    [Fact]
    public void ShowLess_ClosesAnOpenFolderWhoseTileIsNoLongerShown_ButKeepsOneThatIs()
    {
        var ids = Ids(33);
        var state = WithFolder(Pinned(ids), "Late", "x", "y");
        state = Rebuild(state, [new PinnedFolder(Guid.NewGuid(), "Early", ["p", "q"]), .. state.Pinned]);
        var vm = NewViewModel();
        vm.Update(state, Inventory([.. ids, "x", "y", "p", "q"]), isReady: true);
        vm.ShowAll = true;
        var early = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[0]);
        var late = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[^1]);

        late.ActivateCommand.Execute(null);
        vm.ShowAll = false;
        Assert.Null(vm.OpenFolder);
        Assert.False(late.IsOpen);

        vm.ShowAll = true;
        early.ActivateCommand.Execute(null);
        vm.ShowAll = false;
        Assert.Same(early, vm.OpenFolder);
    }

    [Fact]
    public void OpenFolderCloses_WhenItIsUnpinnedOrAllItsAppsAreMissing()
    {
        var state = WithFolder(Pinned("a"), "F", "b", "c");
        var vm = NewViewModel();
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        var folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);
        folder.ActivateCommand.Execute(null);

        vm.Update(state, Inventory("a"), isReady: true); // both apps missing: the folder is hidden
        Assert.Null(vm.OpenFolder);
        Assert.False(folder.IsOpen);

        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);
        folder.ActivateCommand.Execute(null);
        Assert.True(state.UnpinFolder(folder.Key));
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        Assert.Null(vm.OpenFolder);
    }

    [Fact]
    public void OpenFolderStaysOpen_WhenItsContentsChange()
    {
        var state = WithFolder(Pinned("a"), "F", "b", "c", "d");
        var vm = NewViewModel();
        vm.Update(state, Inventory("a", "b", "c", "d"), isReady: true);
        var folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);
        folder.ActivateCommand.Execute(null);

        Assert.True(state.Unpin("c"));
        vm.Update(state, Inventory("a", "b", "c", "d"), isReady: true);

        Assert.Same(folder, vm.OpenFolder);
        Assert.Equal(["b", "d"], folder.Items.Select(i => i.AppId));
    }

    // ---- Empty state and missing apps -------------------------------------------------------------

    [Fact]
    public void Empty_WhenReadyAndNothingIsPinned()
    {
        var vm = NewViewModel();
        vm.Update(new StartState(), Inventory("a"), isReady: true);
        Assert.True(vm.IsEmpty);
        Assert.Empty(vm.Tiles);
    }

    [Fact]
    public void NotEmpty_BeforeTheStateAndInventoryAreReady()
    {
        var vm = NewViewModel();
        vm.Update(Pinned("a"), AppInventory.NotScanned, isReady: false);
        Assert.False(vm.IsEmpty);
        Assert.Empty(vm.Tiles);

        vm.Update(Pinned("a"), Inventory("a"), isReady: true);
        Assert.False(vm.IsEmpty);
        Assert.Single(vm.Tiles);
    }

    [Fact]
    public void Empty_WhenEveryPinnedAppIsMissing_AndNotOnceOneComesBack()
    {
        var state = WithFolder(Pinned("a"), "F", "b", "c");
        var vm = NewViewModel();
        vm.Update(state, Inventory("z"), isReady: true);
        Assert.True(vm.IsEmpty);

        vm.Update(state, Inventory("c"), isReady: true);
        Assert.False(vm.IsEmpty);
        var folder = Assert.IsType<PinnedFolderViewModel>(Assert.Single(vm.Tiles));
        Assert.Equal(["c"], folder.Items.Select(i => i.AppId)); // a folder with one visible app still shows as a folder
    }

    [Fact]
    public void MissingApps_AreHidden_AndReturnInPlace()
    {
        var state = Pinned("a", "b", "c");
        var vm = NewViewModel();
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        var b = vm.Tiles[1];

        vm.Update(state, Inventory("a", "c"), isReady: true);
        Assert.Equal(["A", "C"], Names(vm.Tiles));

        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        Assert.Equal(["A", "B", "C"], Names(vm.Tiles));
        Assert.Equal(b.Key, vm.Tiles[1].Key);
    }

    // ---- Updates reuse the view models --------------------------------------------------------------

    [Fact]
    public void Update_ReusesTileViewModels_AndOnlyRaisesTheChangesNeeded()
    {
        var ids = Ids(5);
        var state = WithFolder(Pinned(ids), "F", "x", "y");
        var vm = NewViewModel();
        vm.Update(state, Inventory([.. ids, "x", "y", "new"]), isReady: true);
        var before = vm.Tiles.ToList();
        var folderItems = ((PinnedFolderViewModel)before[^1]).Items.ToList();
        var changes = new List<NotifyCollectionChangedAction>();
        vm.Tiles.CollectionChanged += (_, e) => changes.Add(e.Action);

        // A re-scan (new AppEntry objects, same apps) changes nothing visible.
        vm.Update(state, Inventory([.. ids, "x", "y", "new"]), isReady: true);
        Assert.Equal(before, vm.Tiles);
        Assert.Equal(folderItems, ((PinnedFolderViewModel)vm.Tiles[^1]).Items);
        Assert.Empty(changes);

        // Pinning one more app adds one tile.
        Assert.True(state.Pin("new"));
        vm.Update(state, Inventory([.. ids, "x", "y", "new"]), isReady: true);
        Assert.Equal([NotifyCollectionChangedAction.Add], changes);
        Assert.Equal(before, vm.Tiles.Take(before.Count));
    }

    [Fact]
    public void Reordering_MovesTheSameViewModels()
    {
        var state = Pinned("a", "b", "c");
        var vm = NewViewModel();
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        var (a, b, c) = (vm.Tiles[0], vm.Tiles[1], vm.Tiles[2]);
        var changes = new List<NotifyCollectionChangedAction>();
        vm.Tiles.CollectionChanged += (_, e) => changes.Add(e.Action);

        Assert.True(state.Drop(DragSource.FromGrid(c.Key), a.Key, DropPosition.Before).Applied);
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);

        Assert.Equal([c, a, b], vm.Tiles);
        Assert.All(changes, action => Assert.Equal(NotifyCollectionChangedAction.Move, action));
    }

    [Fact]
    public void Rename_UpdatesTheNameInPlace()
    {
        var state = WithFolder(Pinned("a"), "F", "b", "c");
        var vm = NewViewModel();
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        var a = Assert.IsType<PinnedAppViewModel>(vm.Tiles[0]);
        var folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);
        var b = folder.Items[0];
        var changed = new List<string?>();
        a.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        Assert.Equal(RenameResult.Changed, state.RenameApp("a", "A", "Alpha"));
        Assert.Equal(RenameResult.Changed, state.RenameApp("b", "B", "Beta"));
        Assert.Equal(RenameResult.Changed, state.RenameFolder(folder.Key, "Tools"));
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);

        Assert.Same(a, vm.Tiles[0]);
        Assert.Equal("Alpha", a.Name);
        Assert.Contains(nameof(AppItemViewModel.Name), changed);
        Assert.Same(b, folder.Items[0]);
        Assert.Equal("Beta", b.Name);
        Assert.Equal("Tools", folder.Name);
    }

    [Fact]
    public void Rescan_WithAChangedEntry_UpdatesTheApp()
    {
        var state = Pinned("a");
        var vm = NewViewModel();
        vm.Update(state, Inventory([App("a", "Old", @"C:\old.lnk")]), isReady: true);
        var tile = Assert.IsType<PinnedAppViewModel>(Assert.Single(vm.Tiles));

        vm.Update(state, Inventory([App("a", "New", @"C:\new.lnk")]), isReady: true);

        Assert.Same(tile, Assert.Single(vm.Tiles));
        Assert.Equal("New", tile.Name);
        Assert.Equal(@"C:\new.lnk", tile.App.ShortcutPath);
    }

    // ---- Icons --------------------------------------------------------------------------------------

    [Fact]
    public void Icons_AreRequestedAtTheDesignSizes_AndAgainWhenTheScaleChanges()
    {
        var state = WithFolder(Pinned("a"), "F", "b", "c");
        var vm = NewViewModel();
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        var a = Assert.IsType<PinnedAppViewModel>(vm.Tiles[0]);
        var folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);
        Assert.Equal(34, a.Icon.PixelSize);
        Assert.Equal(32, folder.Items[0].Icon.PixelSize);
        Assert.Equal(11, folder.Preview[0].PixelSize);

        vm.IconScale = 1.5;

        Assert.Equal(51, a.Icon.PixelSize);
        Assert.Equal(48, folder.Items[0].Icon.PixelSize);
        Assert.Equal([17, 17], folder.Preview.Select(icon => icon.PixelSize));
        Assert.Contains(("a", 34.0, 1.5), _icons.Requests);
    }

    [Fact]
    public void PanelViewModel_PassesItsIconScaleOn_AndResetsTheTemporaryState()
    {
        var ids = Ids(33);
        var state = WithFolder(Pinned(ids), "F", "x", "y");
        var pinned = NewViewModel();
        var panel = new PanelViewModel(pinned, new NewlyInstalledViewModel(_icons.Get, _launch), new AllAppsViewModel(_icons.Get, _launch),
            new SearchViewModel(_icons.Get, _launch), TimeProvider.System);
        pinned.Update(state, Inventory([.. ids, "x", "y"]), isReady: true);

        panel.IconScale = 2;
        Assert.Equal(2, pinned.IconScale);

        panel.SearchText = "abc";
        pinned.ShowAll = true;
        var folder = Assert.IsType<PinnedFolderViewModel>(pinned.Tiles[^1]);
        folder.ActivateCommand.Execute(null);

        panel.ResetTransientState();
        Assert.Equal("", panel.SearchText);
        Assert.False(pinned.ShowAll);
        Assert.Null(pinned.OpenFolder);
        Assert.False(folder.IsOpen);
        Assert.Equal(32, pinned.Tiles.Count);
    }

    // ---- Launching ----------------------------------------------------------------------------------

    [Fact]
    public void ClickingAnApp_LaunchesIt_InTheGridAndInTheOpenFolder()
    {
        var state = WithFolder(Pinned("a"), "F", "b", "c");
        var vm = NewViewModel();
        vm.Update(state, Inventory("a", "b", "c"), isReady: true);
        var folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);

        ((PinnedAppViewModel)vm.Tiles[0]).ActivateCommand.Execute(null);
        folder.ActivateCommand.Execute(null);
        folder.Items[1].ActivateCommand.Execute(null);

        Assert.Equal(["a", "c"], _launched.Select(app => app.AppId));
    }

    [Fact]
    public void FurtherClicks_AreIgnored_WhileALaunchIsRunning_ThroughTheLaunchGate()
    {
        var pending = new TaskCompletionSource();
        _launch = app =>
        {
            _launched.Add(app);
            return pending.Task;
        };
        var gate = new LaunchGate(app => _launch(app));
        var vm = new PinnedViewModel(_icons.Get, gate.LaunchAsync);
        vm.Update(Pinned("a", "b"), Inventory("a", "b"), isReady: true);
        var a = (PinnedAppViewModel)vm.Tiles[0];
        var b = (PinnedAppViewModel)vm.Tiles[1];

        a.ActivateCommand.Execute(null);
        a.ActivateCommand.Execute(null);
        b.ActivateCommand.Execute(null);
        Assert.Equal(["a"], _launched.Select(app => app.AppId));

        pending.SetResult();
        _launch = app =>
        {
            _launched.Add(app);
            return Task.CompletedTask;
        };
        b.ActivateCommand.Execute(null);
        Assert.Equal(["a", "b"], _launched.Select(app => app.AppId));
    }

    [Fact]
    public void PropertyChanges_AreRaisedForTheBoundProperties()
    {
        var ids = Ids(33);
        var vm = NewViewModel();
        var changed = new List<string?>();
        ((INotifyPropertyChanged)vm).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.Update(Pinned(ids), Inventory(ids), isReady: true);
        Assert.Contains(nameof(PinnedViewModel.HasMore), changed);

        changed.Clear();
        vm.ShowAll = true;
        Assert.Equal([nameof(PinnedViewModel.ShowAll), nameof(PinnedViewModel.ToggleLabel)], changed);

        changed.Clear();
        vm.Update(new StartState(), Inventory(ids), isReady: true);
        Assert.Contains(nameof(PinnedViewModel.IsEmpty), changed);
        Assert.Contains(nameof(PinnedViewModel.HasMore), changed);
    }
}
