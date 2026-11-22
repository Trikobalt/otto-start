using System.ComponentModel;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Icons;
using OttoStart.Panel;
using OttoStart.ViewModels;

namespace OttoStart.Tests.ViewModels;

/// <summary>Step 13: what UI Automation announces, and the focus model's view of the real view models (NavLayout.From).</summary>
public class AccessibilityViewModelTests
{
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;

        public override TimeZoneInfo LocalTimeZone => TimeZoneInfo.Utc;
    }

    private static readonly DateTimeOffset Now = new(2026, 10, 13, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset LongAgo = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);
    private readonly FixedClock _clock = new(Now);

    private static AppIcon Icon(AppEntry app, double dip, double scale) => new(app.AppId, IconCache.PixelSize(dip, scale));

    private static Task Launch(AppEntry app) => Task.CompletedTask;

    private static AppEntry App(string id, string? name = null, string? folder = null, DateTimeOffset? installed = null) =>
        new() { AppId = id, Name = name ?? id, FolderName = folder, InstallDate = installed ?? LongAgo };

    private PanelViewModel NewPanel() =>
        new(new PinnedViewModel(Icon, Launch), new NewlyInstalledViewModel(Icon, Launch), new AllAppsViewModel(Icon, Launch),
            new SearchViewModel(Icon, Launch), _clock);

    [Theory]
    [InlineData(0, "0 apps")]
    [InlineData(1, "1 app")]
    [InlineData(2, "2 apps")]
    public void AppCount(int count, string expected) => Assert.Equal(expected, AutomationText.AppCount(count));

    [Theory]
    [InlineData("Installed today", "Paint, new, installed today")]
    [InlineData("Installed yesterday", "Paint, new, installed yesterday")]
    [InlineData("Installed 3 days ago", "Paint, new, installed 3 days ago")]
    public void NewlyInstalledText(string date, string expected) => Assert.Equal(expected, AutomationText.NewlyInstalled("Paint", date));

    [Fact]
    public void RenamedApp_DisplayNameIsTheName_OriginalNameIsTheHelpText()
    {
        var panel = NewPanel();
        var state = new StartState(null, renames: [new("calc", "Calc test")]);
        panel.Update(state, new AppInventory([App("calc", "Calculator"), App("paint", "Paint")], isComplete: true), true);

        var calc = panel.All.Apps.Single(a => a.AppId == "calc");
        Assert.Equal("Calc test", calc.AutomationName);
        Assert.Equal("Calculator", calc.AutomationHelpText);
        var paint = panel.All.Apps.Single(a => a.AppId == "paint");
        Assert.Equal("Paint", paint.AutomationName);
        Assert.Equal("", paint.AutomationHelpText);

        // Renaming notifies both, so the bound automation properties follow.
        var changed = new List<string?>();
        paint.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        panel.Update(new StartState(null, renames: [new("paint", "My Paint")]), new AppInventory([App("calc", "Calculator"), App("paint", "Paint")], isComplete: true), true);
        Assert.Equal("My Paint", paint.AutomationName);
        Assert.Equal("Paint", paint.AutomationHelpText);
        Assert.Contains(nameof(AppItemViewModel.AutomationName), changed);
        Assert.Contains(nameof(AppItemViewModel.AutomationHelpText), changed);
    }

    [Fact]
    public void FolderTileAndAllFolder_AnnounceTheirCounts()
    {
        var panel = NewPanel();
        var state = new StartState([new PinnedFolder(Guid.NewGuid(), "Office", ["word", "excel", "ppt"]), new PinnedApp(Guid.NewGuid(), "git")]);
        panel.Update(state, new AppInventory(
        [
            App("word", "Word", "Office"), App("excel", "Excel", "Office"), App("ppt", "PowerPoint"), App("git", "Git Bash", "Git"),
            App("gitgui", "Git GUI", "Git"),
        ], isComplete: true), true);

        var folder = Assert.IsType<PinnedFolderViewModel>(panel.Pinned.Tiles[0]);
        Assert.Equal("Office, folder, 3 apps", folder.AutomationName);
        Assert.Equal(["Git, 2 apps", "Office, 2 apps"], panel.All.Folders.Select(f => f.AutomationName));
    }

    [Fact]
    public void NewlyInstalledCellsAndNewRows_SayNew()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), new AppInventory([App("n", "Notepad", installed: Now.AddHours(-1)), App("o", "Old")], isComplete: true), true);

        var cell = Assert.Single(panel.NewlyInstalled.Items);
        Assert.Equal("Notepad, new, installed today", cell.AutomationName);
        Assert.Equal(["Notepad, new", "Old"], panel.All.Apps.Select(a => a.AutomationName));
    }

    [Fact]
    public void SearchCount_AnnouncedInSentenceCase_AndNotified()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), new AppInventory([App("a", "Paint"), App("b", "Paint 3D")], isComplete: true), true);
        var changed = new List<string?>();
        panel.Search.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        panel.SearchText = "paint";
        Assert.Equal("2 APPS", panel.Search.Label);
        Assert.Equal("2 apps", panel.Search.AnnouncedLabel);
        Assert.Contains(nameof(SearchViewModel.AnnouncedLabel), changed);

        panel.SearchText = "zzz";
        Assert.Equal("No apps found", panel.Search.AnnouncedLabel);
    }

    // ---- NavLayout.From --------------------------------------------------------------------------

    [Fact]
    public void Layout_Browse_ZonesInVisualOrder()
    {
        var panel = NewPanel();
        var pins = Enumerable.Range(1, 34).Select(i => (PinnedEntry)new PinnedApp(Guid.NewGuid(), $"p{i}")).ToList();
        var folderKey = Guid.NewGuid();
        pins.Insert(1, new PinnedFolder(folderKey, "Tools", ["t1", "t2"]));
        var apps = Enumerable.Range(1, 34).Select(i => App($"p{i}")).Concat(
            [App("t1"), App("t2"), App("new", installed: Now), App("w", "Word", "Office"), App("x", "Excel", "Office"), App("z", "Zip")]);
        panel.Update(new StartState(pins, dismissedNew: pins.OfType<PinnedApp>().Select(p => p.AppId).Concat(["t1", "t2"])),
            new AppInventory(apps, isComplete: true), true);

        var layout = NavLayout.From(panel);
        Assert.Equal([NavZone.ShowAll, NavZone.Pinned, NavZone.NewlyInstalled, NavZone.ExpandAll, NavZone.All], layout.Sections.Select(s => s.Zone));
        Assert.Equal(32, layout.Find(NavZone.Pinned)!.Count); // collapsed: what the grid shows
        Assert.Equal(8, layout.Find(NavZone.Pinned)!.Columns);
        Assert.Equal(4, layout.Find(NavZone.NewlyInstalled)!.Columns); // floor(8 / 2)
        // The tree: folders and apps A→Z together (DECISIONS 2026-10-17): "new", the Office folder (collapsed), "p1", ...
        var tree = layout.Find(NavZone.All)!;
        Assert.Equal("new", Assert.IsType<ListAppViewModel>(tree.Items[0]).AppId);
        Assert.Equal(new TreeRow(false, false), tree.Tree![0]);
        Assert.Same(panel.All.Folders[0], tree.Items[1]);
        Assert.Equal(new TreeRow(true, false), tree.Tree[1]);
        Assert.Equal("z", Assert.IsType<ListAppViewModel>(tree.Items[^1]).AppId);

        // Open the folder and expand Office: Close + the folder's grid; the children follow their folder row.
        var folder = panel.Pinned.Tiles.OfType<PinnedFolderViewModel>().Single();
        panel.Pinned.ToggleFolder(folder);
        panel.All.ToggleFolder(panel.All.Folders[0]);
        layout = NavLayout.From(panel);
        Assert.Equal([NavZone.ShowAll, NavZone.Pinned, NavZone.FolderClose, NavZone.Folder, NavZone.NewlyInstalled, NavZone.ExpandAll, NavZone.All],
            layout.Sections.Select(s => s.Zone));
        Assert.Equal(2, layout.Find(NavZone.Folder)!.Count);
        tree = layout.Find(NavZone.All)!;
        Assert.Equal(new TreeRow(true, true), tree.Tree![1]);
        Assert.Equal(new TreeRow(false, false, 1), tree.Tree[2]);
        Assert.Equal(new TreeRow(false, false, 1), tree.Tree[3]);
        Assert.Equal(new TreeRow(false, false), tree.Tree[4]); // the list continues after the children
        Assert.Same(panel.All.Folders[0].Children[0], tree.Items[2]);
        Assert.Equal(new NavPosition(NavZone.All, 3), layout.PositionOf(panel.All.Folders[0].Children[1]));
        Assert.Same(folder, layout.ItemAt(new NavPosition(NavZone.Pinned, 1)));

        // Left on a child goes to its folder; Left there collapses it.
        Assert.Equal(NavOutcome.FocusOn(new NavPosition(NavZone.All, 1)), PanelNavigator.Move(layout, new NavPosition(NavZone.All, 2), NavKey.Left));
        // Down moves in visual order: from "new" to the folder, from the last child to the next row.
        Assert.Equal(NavOutcome.FocusOn(new NavPosition(NavZone.All, 1)), PanelNavigator.Move(layout, new NavPosition(NavZone.All, 0), NavKey.Down));
        Assert.Equal(NavOutcome.FocusOn(new NavPosition(NavZone.All, 4)), PanelNavigator.Move(layout, new NavPosition(NavZone.All, 3), NavKey.Down));
    }

    [Fact]
    public void Layout_NothingPinnedNoFolders_OnlyTheTree()
    {
        var panel = NewPanel();
        panel.Update(new StartState(), new AppInventory([App("a")], isComplete: true), true);
        Assert.Equal([NavZone.All], NavLayout.From(panel).Sections.Select(s => s.Zone));
    }

    [Fact]
    public void Layout_Searching_OnlyTheResults()
    {
        var panel = NewPanel();
        panel.Update(new StartState([new PinnedApp(Guid.NewGuid(), "a")]), new AppInventory([App("a", "Paint"), App("b", "Paint 3D")], isComplete: true), true);
        panel.SearchText = "paint";

        var layout = NavLayout.From(panel);
        var results = Assert.Single(layout.Sections);
        Assert.Equal(NavZone.Results, results.Zone);
        Assert.Equal(panel.Search.Results, results.Items);
        Assert.Equal(NavOutcome.FocusOn(new NavPosition(NavZone.Results, 0)), PanelNavigator.Move(layout, NavPosition.Search, NavKey.Down));
    }

    [Fact]
    public void Layout_ShowAllHiddenWhileDragging()
    {
        var panel = NewPanel();
        var pins = Enumerable.Range(1, 33).Select(i => (PinnedEntry)new PinnedApp(Guid.NewGuid(), $"p{i}")).ToList();
        panel.Update(new StartState(pins), new AppInventory(Enumerable.Range(1, 33).Select(i => App($"p{i}")), isComplete: true), true);
        Assert.Equal(NavZone.ShowAll, NavLayout.From(panel).Sections[0].Zone);

        Assert.True(panel.Pinned.BeginDrag(panel.Pinned.Tiles[0]));
        Assert.Equal(NavZone.Pinned, NavLayout.From(panel).Sections[0].Zone);
    }

    [Fact]
    public void PropertyChangedFiresForFolderAutomationName()
    {
        var panel = NewPanel();
        var key = Guid.NewGuid();
        var inventory = new AppInventory([App("a"), App("b"), App("c")], isComplete: true);
        panel.Update(new StartState([new PinnedFolder(key, "F", ["a", "b"])]), inventory, true);
        var folder = (PinnedFolderViewModel)panel.Pinned.Tiles[0];
        var changed = new List<string?>();
        ((INotifyPropertyChanged)folder).PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        panel.Update(new StartState([new PinnedFolder(key, "F", ["a", "b", "c"])]), inventory, true);

        Assert.Equal("F, folder, 3 apps", folder.AutomationName);
        Assert.Contains(nameof(PinnedFolderViewModel.AutomationName), changed);
    }
}
