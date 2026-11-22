using System.Collections.Specialized;
using OttoStart.Core.Inventory;
using OttoStart.Core.Settings;
using OttoStart.Core.State;
using OttoStart.Icons;
using OttoStart.Panel;
using OttoStart.ViewModels;

namespace OttoStart.Tests.ViewModels;

/// <summary>Step 10: Newly installed, the All list, the search view, and how PanelViewModel ties them together.</summary>
public class BodyViewModelsTests
{
    /// <summary>
    /// A settable clock, by default in a fixed UTC−7 zone (no daylight saving) so local calendar days are predictable.
    /// <see cref="Zone"/> can be swapped to simulate a time-zone change.
    /// </summary>
    private sealed class TestClock(DateTimeOffset now) : TimeProvider
    {
        public static readonly TimeZoneInfo Minus7 =
            TimeZoneInfo.CreateCustomTimeZone("Test-7", TimeSpan.FromHours(-7), "Test-7", "Test-7");

        public DateTimeOffset Now { get; set; } = now;

        public TimeZoneInfo Zone { get; set; } = Minus7;

        public override TimeZoneInfo LocalTimeZone => Zone;

        public override DateTimeOffset GetUtcNow() => Now.ToUniversalTime();
    }

    private static readonly TimeSpan Local = TimeSpan.FromHours(-7);
    private static readonly DateTimeOffset LongAgo = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    // 2026-10-13 10:00 local.
    private readonly TestClock _clock = new(new DateTimeOffset(2026, 10, 13, 10, 0, 0, Local));
    private readonly List<AppEntry> _launched = [];
    private int _iconRequests;

    private AppIcon Icon(AppEntry app, double dip, double scale)
    {
        _iconRequests++;
        return new AppIcon(app.AppId, IconCache.PixelSize(dip, scale));
    }

    private Task Launch(AppEntry app)
    {
        _launched.Add(app);
        return Task.CompletedTask;
    }

    private PanelViewModel NewPanel() =>
        new(new PinnedViewModel(Icon, Launch), new NewlyInstalledViewModel(Icon, Launch), new AllAppsViewModel(Icon, Launch),
            new SearchViewModel(Icon, Launch), _clock);

    private static AppEntry App(string id, string? name = null, string? folder = null, DateTimeOffset? installed = null) =>
        new() { AppId = id, Name = name ?? id, FolderName = folder, InstallDate = installed ?? LongAgo };

    private static AppInventory Inventory(params AppEntry[] apps) => new(apps, isComplete: true);

    private DateTimeOffset DaysAgo(int days, int hour = 12) =>
        new DateTimeOffset(_clock.Now.ToOffset(Local).Date, Local).AddDays(-days).AddHours(hour);

    private static string[] Names(IEnumerable<AppItemViewModel> items) => items.Select(i => i.Name).ToArray();

    // ---- All list ---------------------------------------------------------------------------------

    private static string[] RowNames(AllAppsViewModel all) =>
        all.Items.Select(i => i switch
        {
            AllFolderViewModel f => f.Name + "/",
            AppItemViewModel a => a.Name,
            _ => "?",
        }).ToArray();

    [Fact]
    public void All_FoldersAndAppsInOneAToZList_AppsByDisplayName()
    {
        var state = new StartState(null, renames: [new("b", "Zulu"), new("m", "My Paint")]);
        var inventory = Inventory(
            App("b", "Bravo"), App("a", "alpha"), App("c", "Charlie"), App("m", "Paint"),
            App("x1", "Word", "office"), App("x2", "Excel", "Office"), App("t1", "Tool", "Windows Tools"), App("t2", "Tool 2", "Windows Tools"),
            App("g1", "Git Bash", "Git"), App("g2", "Git GUI", "Git"));
        var all = new AllAppsViewModel(Icon, Launch);

        all.Update(state, inventory, isReady: true, _clock);

        // One list (DECISIONS 2026-10-17): a renamed app sorts under its custom name ("Bravo" as "Zulu", "Paint" as "My Paint").
        Assert.Equal(["alpha", "Charlie", "Git/", "My Paint", "office/", "Windows Tools/", "Zulu"], RowNames(all));
        Assert.Equal(["Git", "office", "Windows Tools"], all.Folders.Select(f => f.Name));
        Assert.Equal([2, 2, 2], all.Folders.Select(f => f.Count));
        Assert.Equal(["alpha", "Charlie", "My Paint", "Zulu"], Names(all.Apps));
        Assert.All(all.Apps, app => Assert.Equal(AllAppsViewModel.AppIconSize, app.IconSize));
    }

    [Fact]
    public void All_SameName_FolderBeforeApp_IgnoringCase_DigitsBeforeLetters()
    {
        var inventory = Inventory(
            App("p", "paint"), App("p1", "Paint 3D", "Paint"), App("p2", "Paint Tools", "Paint"), App("z", "7-Zip"),
            App("s1", "Setup", "1Password"), App("s2", "Help", "1Password"), App("q", "PAINT"), App("e", "Excel"));
        var all = new AllAppsViewModel(Icon, Launch);

        all.Update(new StartState(), inventory, isReady: true, _clock);

        // "paint" and "PAINT" tie on the name: the folder first, then the apps by appId.
        Assert.Equal(["1Password/", "7-Zip", "Excel", "Paint/", "paint", "PAINT"], RowNames(all));
    }

    [Fact]
    public void All_ExpandedFolderChildren_FollowTheirFolder_AndTheListContinues()
    {
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(new StartState(), Inventory(App("a", "Alpha"), App("w", "Word", "Office"), App("e", "Excel", "Office"), App("z", "Zip")),
            true, _clock);
        var office = all.Folders.Single();
        office.ToggleCommand.Execute(null);

        Assert.Equal(["Alpha", "Office/", "Zip"], RowNames(all));
        Assert.Equal(["Excel", "Word"], Names(office.Children));
    }

    [Fact]
    public void All_AFolderWithOneApp_ShowsTheAppAtTheTopLevel_UntilASecondAppAppears()
    {
        var state = new StartState();
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(state, Inventory(App("g1", "Git Bash", "Git"), App("a", "Alpha"), App("z", "Zip")), true, _clock);

        // DECISIONS 2026-10-17: no folder with one child; its app is a top-level row, sorted with the rest.
        Assert.Empty(all.Folders);
        Assert.Equal(["Alpha", "Git Bash", "Zip"], RowNames(all));
        var gitBash = all.Apps.Single(a => a.AppId == "g1");
        Assert.Equal(AllAppsViewModel.AppIconSize, gitBash.IconSize);
        Assert.Equal("Expand all", all.ToggleLabel);

        all.Update(state, Inventory(App("g1", "Git Bash", "Git"), App("g2", "Git GUI", "Git"), App("a", "Alpha"), App("z", "Zip")), true, _clock);
        Assert.Equal(["Alpha", "Git/", "Zip"], RowNames(all));
        Assert.Equal(2, all.Folders.Single().Count);
        Assert.DoesNotContain(all.Apps, a => a.AppId == "g1");

        all.Update(state, Inventory(App("g2", "Git GUI", "Git"), App("a", "Alpha"), App("z", "Zip")), true, _clock);
        Assert.Equal(["Alpha", "Git GUI", "Zip"], RowNames(all));
    }

    [Fact]
    public void All_AFolderWithOneDistinctApp_CountsDuplicatesOnce()
    {
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(new StartState(), Inventory(App("g1", "Git Bash", "Git"), App("G1", "Git Bash (copy)", "Git")), true, _clock);

        Assert.Empty(all.Folders);
        Assert.Single(all.Apps);
    }

    [Fact]
    public void All_AOneAppFolder_StillShowsItsFolderNameInSearch()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), Inventory(App("g1", "Git Bash", "Git"), App("a", "Alpha")), true);
        Assert.Empty(panel.All.Folders);

        panel.SearchText = "git";

        Assert.Equal("Git", Assert.Single(panel.Search.Results).FolderName);
    }

    [Fact]
    public void All_ChildrenAreSortedByDisplayName_AndCreatedOnFirstExpandOnly()
    {
        var state = new StartState(null, renames: [new("w", "Alpha Word")]);
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(state, Inventory(App("e", "Excel", "Office"), App("w", "Word", "Office"), App("p", "PowerPoint", "Office")), true, _clock);
        var office = Assert.Single(all.Folders);

        Assert.False(office.IsExpanded);
        Assert.False(office.IsRealized);
        Assert.Empty(office.Children);
        Assert.Equal(3, office.Count);

        office.ToggleCommand.Execute(null);
        Assert.True(office.IsExpanded);
        Assert.Equal(["Alpha Word", "Excel", "PowerPoint"], Names(office.Children));
        Assert.All(office.Children, child => Assert.Equal(AllAppsViewModel.ChildIconSize, child.IconSize));

        office.ToggleCommand.Execute(null);
        Assert.False(office.IsExpanded);
        Assert.Equal(3, office.Children.Count); // kept for the next expand
    }

    [Fact]
    public void All_StartsCollapsed_AndTheToggleLabelFollowsTheExpandState()
    {
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(new StartState(), Inventory(App("a", "A", "F1"), App("a2", "A2", "F1"), App("b", "B", "F2"), App("b2", "B2", "F2"),
            App("c", "C")), true, _clock);

        Assert.All(all.Folders, f => Assert.False(f.IsExpanded));
        Assert.False(all.AnyExpanded);
        Assert.Equal("Expand all", all.ToggleLabel);

        all.Folders[1].ToggleCommand.Execute(null);
        Assert.Equal("Collapse all", all.ToggleLabel); // any folder open

        all.ToggleAllCommand.Execute(null); // Collapse all
        Assert.All(all.Folders, f => Assert.False(f.IsExpanded));
        Assert.Equal("Expand all", all.ToggleLabel);

        all.ToggleAllCommand.Execute(null); // Expand all
        Assert.All(all.Folders, f => Assert.True(f.IsExpanded));
        Assert.Equal("Collapse all", all.ToggleLabel);

        all.Folders[0].ToggleCommand.Execute(null);
        Assert.Equal("Collapse all", all.ToggleLabel); // one still open
        all.Folders[1].ToggleCommand.Execute(null);
        Assert.Equal("Expand all", all.ToggleLabel);
    }

    [Fact]
    public void All_ToggleLabelRaisesPropertyChanged()
    {
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(new StartState(), Inventory(App("a", "A", "F1"), App("b", "B", "F1")), true, _clock);
        var changed = new List<string?>();
        all.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        all.ToggleAllCommand.Execute(null);

        Assert.Equal([nameof(AllAppsViewModel.AnyExpanded), nameof(AllAppsViewModel.ToggleLabel)], changed);
    }

    [Fact]
    public void All_ExpandStateSurvivesUpdates_AndReusesItems()
    {
        var state = new StartState();
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(state, Inventory(App("a", "A", "Tools"), App("a1", "A1", "Tools"), App("b", "B", "Games"), App("b1", "B1", "Games"),
            App("z", "Z")), true, _clock);
        var tools = all.Folders.Single(f => f.Name == "Tools");
        tools.ToggleCommand.Execute(null);
        var child = tools.Children[0];
        var loose = all.Apps.Single();
        var events = new List<NotifyCollectionChangedAction>();
        all.Folders.CollectionChanged += (_, e) => events.Add(e.Action);
        all.Apps.CollectionChanged += (_, e) => events.Add(e.Action);
        tools.Children.CollectionChanged += (_, e) => events.Add(e.Action);

        // A re-scan: a new app in Tools, a new folder, the folder's name now spelled differently.
        all.Update(state, Inventory(App("a", "A", "TOOLS"), App("a1", "A1", "TOOLS"), App("a2", "A2", "TOOLS"), App("b", "B", "Games"),
            App("b1", "B1", "Games"), App("c", "C", "Apps"), App("c1", "C1", "Apps"), App("z", "Z")), true, _clock);

        var again = all.Folders.Single(f => f.Name == "TOOLS");
        Assert.Same(tools, again);
        Assert.True(again.IsExpanded);
        Assert.Same(child, again.Children[0]);
        Assert.Same(loose, all.Apps.Single());
        Assert.Equal(["A", "A1", "A2"], Names(again.Children));
        Assert.All(events, e => Assert.Equal(NotifyCollectionChangedAction.Add, e));

        // A folder that disappears and comes back keeps its state for the session.
        all.Update(state, Inventory(App("b", "B", "Games"), App("b1", "B1", "Games"), App("z", "Z")), true, _clock);
        Assert.DoesNotContain(all.Folders, f => f.Name.Equals("tools", StringComparison.OrdinalIgnoreCase));
        Assert.Equal("Expand all", all.ToggleLabel);
        all.Update(state, Inventory(App("a", "A", "Tools"), App("a1", "A1", "Tools"), App("b", "B", "Games"), App("b1", "B1", "Games"),
            App("z", "Z")), true, _clock);
        Assert.True(all.Folders.Single(f => f.Name == "Tools").IsExpanded);
        Assert.Equal("Collapse all", all.ToggleLabel);
    }

    [Fact]
    public void All_FolderExpandedThenCollapsed_PicksUpNewAppsOnARescan()
    {
        var state = new StartState();
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(state, Inventory(App("a", "A", "Tools"), App("c", "C", "Tools")), true, _clock);
        var tools = all.Folders[0];
        tools.ToggleCommand.Execute(null);
        tools.ToggleCommand.Execute(null);
        Assert.False(tools.IsExpanded);

        all.Update(state, Inventory(App("a", "A", "Tools"), App("b", "B", "Tools"), App("c", "C", "Tools")), true, _clock);
        Assert.Equal(3, tools.Count);
        Assert.Equal(["A", "B", "C"], Names(tools.Children));
        all.Update(state, Inventory(App("b", "B", "Tools"), App("c", "C", "Tools")), true, _clock);
        Assert.Equal(["B", "C"], Names(tools.Children));

        tools.ToggleCommand.Execute(null);
        Assert.Equal(["B", "C"], Names(tools.Children));
    }

    [Fact]
    public void All_RenameUpdatesInPlace_AndResorts()
    {
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(new StartState(), Inventory(App("a", "Alpha"), App("b", "Bravo")), true, _clock);
        var alpha = all.Apps[0];

        all.Update(new StartState(null, renames: [new("a", "Zed")]), Inventory(App("a", "Alpha"), App("b", "Bravo")), true, _clock);

        Assert.Equal(["Bravo", "Zed"], Names(all.Apps));
        Assert.Same(alpha, all.Apps[1]);
    }

    [Fact]
    public void All_NewTag_OnFolderlessAndChildRows_FollowsTheRule()
    {
        var inventory = Inventory(App("n", "New loose", installed: DaysAgo(1)), App("o", "Old loose"),
            App("nc", "New child", "F", DaysAgo(3)), App("oc", "Old child", "F"), App("l", "Launched", installed: DaysAgo(0)),
            App("p", "Pinned", installed: DaysAgo(0)), App("four", "Four days", installed: DaysAgo(4)));
        var state = new StartState();
        state.MarkLaunched("l");
        state.Pin("p");
        var all = new AllAppsViewModel(Icon, Launch);

        all.Update(state, inventory, true, _clock);
        all.ToggleAll();

        var tags = all.Apps.Concat(all.Folders[0].Children).ToDictionary(a => a.AppId, a => a.IsNew);
        Assert.True(tags["n"]);
        Assert.True(tags["nc"]);
        Assert.False(tags["o"]);
        Assert.False(tags["oc"]);
        Assert.False(tags["l"]);
        Assert.False(tags["p"]);
        Assert.False(tags["four"]);
    }

    [Fact]
    public void All_NotReady_ShowsNothing()
    {
        var all = new AllAppsViewModel(Icon, Launch);
        all.Update(new StartState(), Inventory(App("a", "A", "F"), App("b")), isReady: false, _clock);
        Assert.Empty(all.Folders);
        Assert.Empty(all.Apps);
        Assert.Equal("Expand all", all.ToggleLabel);
    }

    // ---- Newly installed --------------------------------------------------------------------------

    [Fact]
    public void Newly_NewestFirst_WithDateText_AndHiddenWhenEmpty()
    {
        var inventory = Inventory(App("y", "Yesterday", installed: DaysAgo(1)), App("t", "Today", installed: DaysAgo(0, hour: 1)),
            App("three", "Three", "F", DaysAgo(3)), App("old", "Old", installed: DaysAgo(4)));
        var newly = new NewlyInstalledViewModel(Icon, Launch);

        newly.Update(new StartState(), inventory, isReady: true, _clock);

        Assert.True(newly.HasItems);
        Assert.Equal(["Today", "Yesterday", "Three"], Names(newly.Items));
        Assert.Equal(["Installed today", "Installed yesterday", "Installed 3 days ago"], newly.Items.Select(i => i.DateText));
        Assert.All(newly.Items, i => Assert.Equal(NewlyInstalledViewModel.IconSize, i.IconSize));

        newly.Update(new StartState(), Inventory(App("old", "Old", installed: DaysAgo(4))), true, _clock);
        Assert.False(newly.HasItems);
        Assert.Empty(newly.Items);

        newly.Update(new StartState(), inventory, isReady: false, _clock);
        Assert.False(newly.HasItems);
    }

    [Fact]
    public void Newly_LaunchingOrPinning_RemovesTheCellAtOnce_OthersAreReused()
    {
        var inventory = Inventory(App("a", "A", installed: DaysAgo(0)), App("b", "B", installed: DaysAgo(1)),
            App("c", "C", installed: DaysAgo(2)));
        var state = new StartState();
        var newly = new NewlyInstalledViewModel(Icon, Launch);
        newly.Update(state, inventory, true, _clock);
        var c = newly.Items[2];
        var events = new List<NotifyCollectionChangedAction>();
        newly.Items.CollectionChanged += (_, e) => events.Add(e.Action);

        state.MarkLaunched("a");
        newly.Update(state, inventory, true, _clock);
        state.Pin("b");
        newly.Update(state, inventory, true, _clock);

        Assert.Same(c, Assert.Single(newly.Items));
        Assert.Equal([NotifyCollectionChangedAction.Remove, NotifyCollectionChangedAction.Remove], events);
    }

    [Theory]
    [InlineData(8, 4)]
    [InlineData(7, 3)]
    [InlineData(6, 3)]
    [InlineData(5, 2)]
    [InlineData(4, 2)]
    public void Newly_OneRowOfHalfTheColumns_NewestNApps(int columns, int cells)
    {
        var inventory = Inventory(Enumerable.Range(0, 6).Select(i => App($"a{i}", $"App{i}", installed: DaysAgo(0, hour: 11 - i))).ToArray());
        var panel = NewPanel();
        panel.Update(new StartState(), inventory, isReady: true);

        panel.ApplySettings(new Settings { PinnedColumns = columns });

        Assert.Equal(cells, panel.NewlyInstalled.Columns);
        Assert.Equal(Enumerable.Range(0, cells).Select(i => $"App{i}"), Names(panel.NewlyInstalled.Items)); // newest first, the rest not shown
        Assert.Equal(columns, panel.Pinned.Columns);
        Assert.Equal(cells, NavLayout.From(panel).Find(NavZone.NewlyInstalled)!.Columns);
    }

    [Fact]
    public void ApplySettings_RowsAndColumns_DriveThePinnedGrid()
    {
        var panel = NewPanel();

        panel.ApplySettings(new Settings { PinnedColumns = 5, PinnedRowsMax = 2 });

        Assert.Equal(10, panel.Pinned.CollapsedCount);
        Assert.Equal(5, panel.Pinned.Columns);
    }

    [Fact]
    public void Newly_ClickLaunchesTheApp()
    {
        var newly = new NewlyInstalledViewModel(Icon, Launch);
        newly.Update(new StartState(), Inventory(App("a", "A", installed: DaysAgo(0))), true, _clock);

        newly.Items[0].ActivateCommand.Execute(null);

        Assert.Equal("a", Assert.Single(_launched).AppId);
    }

    // ---- Day rollover (PanelViewModel.PrepareToOpen) ----------------------------------------------

    [Fact]
    public void PrepareToOpen_ReevaluatesAfterMidnight_WithoutAnyScan()
    {
        // First seen 3 days ago at 23:00 local; it is now 23:30 local.
        _clock.Now = new DateTimeOffset(2026, 10, 13, 23, 30, 0, Local);
        var inventory = Inventory(App("a", "Aging", installed: new DateTimeOffset(2026, 10, 10, 23, 0, 0, Local)),
            App("b", "Fresh", installed: new DateTimeOffset(2026, 10, 13, 22, 0, 0, Local)));
        var state = new StartState();
        state.Reconcile(inventory, _clock);
        var panel = NewPanel();
        panel.Update(state, inventory, isReady: true);
        Assert.Equal(["Fresh", "Aging"], Names(panel.NewlyInstalled.Items));
        Assert.Equal("Installed today", panel.NewlyInstalled.Items[0].DateText);
        Assert.True(panel.All.Apps.Single(a => a.AppId == "a").IsNew);

        // Same day: nothing is re-evaluated (no new icon requests, same text).
        _clock.Now = new DateTimeOffset(2026, 10, 13, 23, 59, 0, Local);
        var requests = _iconRequests;
        panel.PrepareToOpen();
        Assert.Equal(requests, _iconRequests);

        // 31 minutes later it is the next local day: "Aging" is 4 days old, "Fresh" was installed yesterday.
        _clock.Now = new DateTimeOffset(2026, 10, 14, 0, 1, 0, Local);
        panel.PrepareToOpen();
        var fresh = Assert.Single(panel.NewlyInstalled.Items);
        Assert.Equal("Fresh", fresh.Name);
        Assert.Equal("Installed yesterday", fresh.DateText);
        Assert.False(panel.All.Apps.Single(a => a.AppId == "a").IsNew);
        Assert.True(panel.All.Apps.Single(a => a.AppId == "b").IsNew);
    }

    [Fact]
    public void TimeZoneChange_ReevaluatesOnTheNextOpen_EvenWhenTodaysDateIsUnchanged()
    {
        // First seen 2026-10-10 03:00 UTC: 10-09 local in UTC−7 (4 days ago → not new), 10-10 in UTC (3 days → new).
        // Now 2026-10-13 12:00 UTC: 10-13 in both zones, so only the first-seen day moves.
        _clock.Now = new DateTimeOffset(2026, 10, 13, 12, 0, 0, TimeSpan.Zero);
        var inventory = Inventory(App("a", "Traveller", installed: new DateTimeOffset(2026, 10, 10, 3, 0, 0, TimeSpan.Zero)));
        var state = new StartState();
        state.Reconcile(inventory, _clock);
        var panel = NewPanel();
        panel.Update(state, inventory, isReady: true);
        Assert.Empty(panel.NewlyInstalled.Items);
        Assert.False(panel.All.Apps[0].IsNew);

        _clock.Zone = TimeZoneInfo.Utc;
        panel.PrepareToOpen();
        Assert.Empty(panel.NewlyInstalled.Items); // same local date: no re-evaluation without the time-change signal

        panel.InvalidateDate(); // what WM_TIMECHANGE does (after TimeZoneInfo.ClearCachedData)
        panel.PrepareToOpen();
        Assert.Equal("Installed 3 days ago", Assert.Single(panel.NewlyInstalled.Items).DateText);
        Assert.True(panel.All.Apps[0].IsNew);

        // Re-evaluated once; the next open on the same day costs nothing again.
        var requests = _iconRequests;
        panel.PrepareToOpen();
        Assert.Equal(requests, _iconRequests);
    }

    [Fact]
    public void PrepareToOpen_BeforeAnyUpdate_DoesNothing()
    {
        var panel = NewPanel();
        panel.PrepareToOpen();
        Assert.Empty(panel.NewlyInstalled.Items);
        Assert.Equal(0, _iconRequests);
    }

    // ---- Search -----------------------------------------------------------------------------------

    [Fact]
    public void Search_SwapsIn_WithLabel_AndClearingRestoresTheExpandState()
    {
        var inventory = Inventory(App("s1", "Settings"), App("s2", "Steam", "Steam"), App("n", "Notepad"), App("t", "Tool", "Tools"),
            App("t2", "Wrench", "Tools"));
        var panel = NewPanel();
        panel.Update(new StartState(), inventory, isReady: true);
        panel.All.Folders.Single(f => f.Name == "Tools").ToggleCommand.Execute(null);
        var changed = new List<string?>();
        panel.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        panel.SearchText = "  s ";
        Assert.True(panel.IsSearch);
        Assert.Contains(nameof(PanelViewModel.IsSearch), changed);
        Assert.Equal(["Settings", "Steam"], Names(panel.Search.Results));
        Assert.Equal(["Apps", "Steam"], panel.Search.Results.Select(r => r.FolderName));
        Assert.Equal("2 APPS", panel.Search.Label);
        Assert.All(panel.Search.Results, r => Assert.Equal(SearchViewModel.IconSize, r.IconSize));

        panel.SearchText = "note";
        Assert.Equal("1 APP", panel.Search.Label);
        panel.SearchText = "xyz";
        Assert.Equal("NO APPS FOUND", panel.Search.Label);
        Assert.Empty(panel.Search.Results);

        changed.Clear();
        panel.SearchText = "   ";
        Assert.False(panel.IsSearch);
        Assert.Equal([nameof(PanelViewModel.SearchText), nameof(PanelViewModel.IsSearch)], changed);
        Assert.True(panel.All.Folders.Single(f => f.Name == "Tools").IsExpanded);
        Assert.Equal("Collapse all", panel.All.ToggleLabel);
    }

    [Fact]
    public void Search_ReusesRowsWhileTyping()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), Inventory(App("s1", "Settings"), App("s2", "Steam"), App("n", "Snipping")), true);
        panel.SearchText = "s";
        var steam = panel.Search.Results.Single(r => r.AppId == "s2");
        var events = new List<NotifyCollectionChangedAction>();
        panel.Search.Results.CollectionChanged += (_, e) => events.Add(e.Action);

        panel.SearchText = "st";

        Assert.Same(steam, Assert.Single(panel.Search.Results));
        Assert.All(events, e => Assert.Equal(NotifyCollectionChangedAction.Remove, e));
    }

    [Fact]
    public void Search_RerunsWhenTheModelChanges()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), Inventory(App("a", "Alpha")), true);
        panel.SearchText = "al";
        Assert.Single(panel.Search.Results);

        panel.Update(new StartState(), Inventory(App("a", "Alpha"), App("b", "Alpine")), true);

        Assert.Equal(["Alpha", "Alpine"], Names(panel.Search.Results));
    }

    [Fact]
    public void Enter_LaunchesTheFirstResult_OnlyWhileSearching()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), Inventory(App("b", "Notepad"), App("a", "Paint")), true);

        Assert.False(panel.LaunchFirstResult());
        panel.SearchText = "zzz";
        Assert.False(panel.LaunchFirstResult());
        Assert.Empty(_launched);

        panel.SearchText = "p";
        panel.LaunchFirstResultCommand.Execute(null);
        Assert.Equal("a", Assert.Single(_launched).AppId); // "Paint" starts with "p"; "Notepad" only contains it
    }

    [Fact]
    public void Rows_LaunchFromEverySurface()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), Inventory(App("loose"), App("child", folder: "F"), App("other", folder: "F"), App("new", installed: DaysAgo(0))), true);
        panel.All.ToggleAll();

        panel.All.Apps.Single(a => a.AppId == "loose").ActivateCommand.Execute(null);
        panel.All.Folders[0].Children[0].ActivateCommand.Execute(null);
        panel.NewlyInstalled.Items[0].ActivateCommand.Execute(null);
        panel.SearchText = "loose";
        panel.Search.Results[0].ActivateCommand.Execute(null);

        Assert.Equal(["loose", "child", "new", "loose"], _launched.Select(a => a.AppId));
    }

    [Fact]
    public void ResetTransientState_ClearsTheSearch_ButKeepsTheAllExpandState()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), Inventory(App("a", "A", "F"), App("b", "B", "F")), true);
        panel.All.ToggleAll();
        panel.SearchText = "a";

        panel.ResetTransientState();

        Assert.Equal("", panel.SearchText);
        Assert.False(panel.IsSearch);
        Assert.True(panel.All.Folders[0].IsExpanded);
    }

    [Fact]
    public void IconScale_IsPassedToEverySection()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), Inventory(App("a", "A", "F"), App("b", "B", "F"), App("n", "N", installed: DaysAgo(0))), true);
        panel.All.ToggleAll();
        panel.SearchText = "a";

        panel.IconScale = 1.5;

        Assert.Equal(1.5, panel.NewlyInstalled.IconScale);
        Assert.Equal(1.5, panel.All.IconScale);
        Assert.Equal(1.5, panel.Search.IconScale);
        Assert.Equal(48, panel.NewlyInstalled.Items[0].Icon.PixelSize);
        Assert.Equal(36, panel.All.Folders[0].Children[0].Icon.PixelSize);
        Assert.Equal(42, panel.All.Apps[0].Icon.PixelSize);
        Assert.Equal(42, panel.Search.Results[0].Icon.PixelSize);
    }

    // ---- LaunchGate -------------------------------------------------------------------------------

    [Fact]
    public async Task LaunchGate_IgnoresLaunchesWhileOneIsRunning()
    {
        var pending = new TaskCompletionSource();
        var calls = new List<string>();
        var gate = new LaunchGate(app =>
        {
            calls.Add(app.AppId);
            return pending.Task;
        });

        var first = gate.LaunchAsync(App("a"));
        Assert.True(gate.IsBusy);
        await gate.LaunchAsync(App("b"));
        pending.SetResult();
        await first;
        Assert.False(gate.IsBusy);
        await gate.LaunchAsync(App("c"));

        Assert.Equal(["a", "c"], calls);
    }

    [Fact]
    public async Task LaunchGate_ReopensAfterAThrowingOrFaultedLaunch()
    {
        var calls = new List<string>();
        var gate = new LaunchGate(app =>
        {
            calls.Add(app.AppId);
            return app.AppId switch
            {
                "throws" => throw new InvalidOperationException("sync"),
                "faults" => Task.FromException(new InvalidOperationException("async")),
                _ => Task.CompletedTask,
            };
        });

        await Assert.ThrowsAsync<InvalidOperationException>(() => gate.LaunchAsync(App("throws")));
        Assert.False(gate.IsBusy);
        await Assert.ThrowsAsync<InvalidOperationException>(() => gate.LaunchAsync(App("faults")));
        Assert.False(gate.IsBusy);
        await gate.LaunchAsync(App("ok"));

        Assert.Equal(["throws", "faults", "ok"], calls);
    }
}
