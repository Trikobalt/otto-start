using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

/// <summary>Step 13: the keyboard focus model as pure functions (grid index math, tree navigation, Tab order).</summary>
public class PanelNavigatorTests
{
    private static List<object> Items(int count) => Enumerable.Range(0, count).Select(i => (object)$"item{i}").ToList();

    private static NavSection Grid(NavZone zone, int count, int columns) => new(zone, Items(count), columns);

    private static NavSection Button(NavZone zone) => new(zone, ["button"]);

    /// <summary>All tree: folder A (expanded: a1, a2), folder B (collapsed), folder C (expanded: c1), then apps x, y.</summary>
    private static NavSection Tree() => new(NavZone.All, Items(7), 1,
    [
        new TreeRow(true, true), new TreeRow(false, false, 0), new TreeRow(false, false, 0),
        new TreeRow(true, false),
        new TreeRow(true, true), new TreeRow(false, false, 4),
        new TreeRow(false, false),
    ]);

    /// <summary>Browse view: Show all, 14 pinned (6 columns), Close + a 4-app open folder, 5 newly installed (3 columns), Expand all, the tree.</summary>
    private static NavLayout Browse() => new(
    [
        Button(NavZone.ShowAll), Grid(NavZone.Pinned, 14, 6), Button(NavZone.FolderClose), Grid(NavZone.Folder, 4, 6),
        Grid(NavZone.NewlyInstalled, 5, 3), Button(NavZone.ExpandAll), Tree(),
    ]);

    private static NavOutcome Move(NavLayout layout, NavZone zone, int index, NavKey key) =>
        PanelNavigator.Move(layout, new NavPosition(zone, index), key);

    private static NavOutcome Focus(NavZone zone, int index) => NavOutcome.FocusOn(new NavPosition(zone, index));

    // ---- grids ------------------------------------------------------------------------------------

    [Theory]
    [InlineData(0, NavKey.Right, 1)]
    [InlineData(5, NavKey.Right, 6)]    // end of a row: on to the next row's first tile
    [InlineData(6, NavKey.Left, 5)]
    [InlineData(2, NavKey.Down, 8)]
    [InlineData(8, NavKey.Up, 2)]
    [InlineData(7, NavKey.Down, 13)]    // last row is partial (12, 13): column 1 exists
    [InlineData(10, NavKey.Down, 13)]   // column 4 doesn't exist in the last row: the last tile
    [InlineData(13, NavKey.Home, 0)]
    [InlineData(0, NavKey.End, 13)]
    public void Grid_MovesByItemAndRow(int from, NavKey key, int expected) =>
        Assert.Equal(Focus(NavZone.Pinned, expected), Move(Browse(), NavZone.Pinned, from, key));

    [Theory]
    [InlineData(0, NavKey.Left)]
    [InlineData(13, NavKey.Right)]
    public void Grid_LeftRightStayInTheZone(int from, NavKey key) =>
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.Pinned, from, key));

    [Theory]
    [InlineData(0)]
    [InlineData(5)]
    public void Grid_UpFromTheFirstRowOfTheFirstZone_GoesToSearch(int from) =>
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Search), Move(Browse(), NavZone.Pinned, from, NavKey.Up));

    [Theory]
    [InlineData(12, 0)]
    [InlineData(13, 1)]
    public void Grid_DownFromTheLastRow_EntersTheNextZoneInTheSameColumn(int from, int expected) =>
        Assert.Equal(Focus(NavZone.Folder, expected), Move(Browse(), NavZone.Pinned, from, NavKey.Down));

    [Fact]
    public void Grid_DownIntoAShorterZone_ClampsToItsLastItem()
    {
        var layout = new NavLayout([Grid(NavZone.Pinned, 6, 6), Grid(NavZone.Folder, 2, 6)]);
        Assert.Equal(Focus(NavZone.Folder, 1), Move(layout, NavZone.Pinned, 5, NavKey.Down));
    }

    [Theory]
    [InlineData(0, 0)]
    [InlineData(1, 0)]
    [InlineData(2, 1)]
    [InlineData(3, 1)]
    public void Grid_SixColumnsToThree_KeepsTheColumnScaled(int folderColumn, int expected) =>
        Assert.Equal(Focus(NavZone.NewlyInstalled, expected), Move(Browse(), NavZone.Folder, folderColumn, NavKey.Down));

    [Theory]
    [InlineData(3, NavZone.NewlyInstalled, 0)]
    [InlineData(4, NavZone.NewlyInstalled, 1)]
    [InlineData(0, NavZone.Folder, 1)]   // column 0 of 3 is columns 0–1 of 6: the centre maps to 1
    [InlineData(1, NavZone.Folder, 3)]
    [InlineData(2, NavZone.Folder, 3)]   // column 5 doesn't exist in the 4-app folder: its last app
    public void Grid_UpFromThreeColumnsToSix(int from, NavZone zone, int expected) =>
        Assert.Equal(Focus(zone, expected), Move(Browse(), NavZone.NewlyInstalled, from, NavKey.Up));

    /// <summary>The real layout's grids (NavLayout.From): Pinned and the open folder 8 columns, Newly installed 3.</summary>
    [Theory]
    [InlineData(0, 0)]
    [InlineData(2, 0)]
    [InlineData(3, 1)]
    [InlineData(4, 1)]
    [InlineData(5, 2)]
    [InlineData(7, 2)]
    public void Grid_EightColumnsToThree_KeepsTheColumnScaled(int pinnedColumn, int expected)
    {
        var layout = new NavLayout([Grid(NavZone.Pinned, 8, 8), Grid(NavZone.NewlyInstalled, 3, 3), Tree()]);
        Assert.Equal(Focus(NavZone.NewlyInstalled, expected), Move(layout, NavZone.Pinned, pinnedColumn, NavKey.Down));
    }

    [Theory]
    [InlineData(0, 1)]   // column 0 of 3 is columns 0–2.67 of 8: the centre maps to 1
    [InlineData(1, 4)]
    [InlineData(2, 6)]
    public void Grid_UpFromThreeColumnsToEight(int from, int expected)
    {
        var layout = new NavLayout([Grid(NavZone.Pinned, 16, 8), Grid(NavZone.NewlyInstalled, 3, 3), Tree()]);
        Assert.Equal(Focus(NavZone.Pinned, 8 + expected), Move(layout, NavZone.NewlyInstalled, from, NavKey.Up));
    }

    [Theory]
    [InlineData(7, NavKey.Right, 8)]    // end of an 8-wide row: on to the next row's first tile
    [InlineData(3, NavKey.Down, 11)]
    [InlineData(11, NavKey.Up, 3)]
    public void Grid_EightColumns_MovesByItemAndRow(int from, NavKey key, int expected)
    {
        var layout = new NavLayout([Grid(NavZone.Pinned, 16, 8), Tree()]);
        Assert.Equal(Focus(NavZone.Pinned, expected), Move(layout, NavZone.Pinned, from, key));
    }

    [Fact]
    public void Grid_UpIntoAGridEntersItsLastRow()
    {
        // From the tree's first row up into Newly installed (5 items, 3 columns): the last row's first item.
        Assert.Equal(Focus(NavZone.NewlyInstalled, 3), Move(Browse(), NavZone.All, 0, NavKey.Up));
        // Pinned (14) from the folder's first row, column 2 → the last row (12, 13) clamps to 13.
        Assert.Equal(Focus(NavZone.Pinned, 13), Move(Browse(), NavZone.Folder, 2, NavKey.Up));
    }

    [Fact]
    public void ArrowsSkipHeaderButtons()
    {
        // Pinned → (Close is skipped) → the folder; the folder → (Expand all is skipped) is not crossed upwards into Close.
        Assert.Equal(Focus(NavZone.Folder, 0), Move(Browse(), NavZone.Pinned, 12, NavKey.Down));
        Assert.Equal(Focus(NavZone.All, 0), Move(Browse(), NavZone.NewlyInstalled, 3, NavKey.Down));
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.ShowAll, 0, NavKey.Down));
    }

    // ---- search field, power button ---------------------------------------------------------------

    [Fact]
    public void DownFromSearch_EntersTheFirstItemZone()
    {
        Assert.Equal(Focus(NavZone.Pinned, 0), PanelNavigator.Move(Browse(), NavPosition.Search, NavKey.Down));
    }

    [Fact]
    public void DownFromSearch_WhenNothingIsPinned_EntersTheNextZone()
    {
        var layout = new NavLayout([Grid(NavZone.Pinned, 0, 6), Grid(NavZone.NewlyInstalled, 2, 3), Tree()]);
        Assert.Equal(Focus(NavZone.NewlyInstalled, 0), PanelNavigator.Move(layout, NavPosition.Search, NavKey.Down));
    }

    [Fact]
    public void Searching_DownGoesToTheFirstResult_UpFromItGoesBack()
    {
        var layout = new NavLayout([new NavSection(NavZone.Results, Items(3))]);
        Assert.Equal(Focus(NavZone.Results, 0), PanelNavigator.Move(layout, NavPosition.Search, NavKey.Down));
        Assert.Equal(Focus(NavZone.Results, 2), Move(layout, NavZone.Results, 1, NavKey.Down));
        Assert.Equal(NavOutcome.None, Move(layout, NavZone.Results, 2, NavKey.Down));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Search), Move(layout, NavZone.Results, 0, NavKey.Up));
        Assert.Equal(NavOutcome.None, Move(layout, NavZone.Results, 1, NavKey.Left));
        Assert.Equal(NavOutcome.None, Move(layout, NavZone.Results, 1, NavKey.Right));
    }

    [Fact]
    public void Searching_NoResults_DownDoesNothing() =>
        Assert.Equal(NavOutcome.None, PanelNavigator.Move(new NavLayout([new NavSection(NavZone.Results, [])]), NavPosition.Search, NavKey.Down));

    [Theory]
    [InlineData(NavKey.Up)]
    [InlineData(NavKey.Left)]
    [InlineData(NavKey.Right)]
    public void Search_OtherArrowsDoNothing(NavKey key) =>
        Assert.Equal(NavOutcome.None, PanelNavigator.Move(Browse(), NavPosition.Search, key));

    // ---- menu strip ---------------------------------------------------------------------------------

    private static readonly NavPosition Settings = new(NavZone.StripSettings, 0);
    private static readonly NavPosition StartMenu = new(NavZone.StripStart, 0);

    [Fact]
    public void Strip_UpDownMoveBetweenTheThreeButtons_WithoutWrapping()
    {
        var layout = Browse();
        Assert.Equal(NavOutcome.FocusOn(StartMenu), PanelNavigator.Move(layout, Settings, NavKey.Down));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Power), PanelNavigator.Move(layout, StartMenu, NavKey.Down));
        Assert.Equal(NavOutcome.None, PanelNavigator.Move(layout, NavPosition.Power, NavKey.Down));
        Assert.Equal(NavOutcome.FocusOn(StartMenu), PanelNavigator.Move(layout, NavPosition.Power, NavKey.Up));
        Assert.Equal(NavOutcome.FocusOn(Settings), PanelNavigator.Move(layout, StartMenu, NavKey.Up));
        Assert.Equal(NavOutcome.None, PanelNavigator.Move(layout, Settings, NavKey.Up));
    }

    [Theory]
    [InlineData(NavKey.Left)]
    [InlineData(NavKey.Right)]
    [InlineData(NavKey.Home)]
    [InlineData(NavKey.End)]
    public void Strip_OtherArrowsDoNothing(NavKey key)
    {
        foreach (var zone in PanelNavigator.StripZones)
            Assert.Equal(NavOutcome.None, PanelNavigator.Move(Browse(), new NavPosition(zone, 0), key));
    }

    [Fact]
    public void Strip_IsLastInTheTabOrder_ShiftTabFromSearchLandsOnPower()
    {
        var layout = Browse();
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Power), PanelNavigator.Move(layout, NavPosition.Search, NavKey.ShiftTab));
        Assert.Equal(NavOutcome.FocusOn(Settings), PanelNavigator.Move(layout, new NavPosition(NavZone.All, 3), NavKey.Tab));
        Assert.Equal(NavOutcome.FocusOn(StartMenu), PanelNavigator.Move(layout, Settings, NavKey.Tab));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Power), PanelNavigator.Move(layout, StartMenu, NavKey.Tab));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Search), PanelNavigator.Move(layout, NavPosition.Power, NavKey.Tab));
        Assert.Equal(Focus(NavZone.All, 0), PanelNavigator.Move(layout, Settings, NavKey.ShiftTab));
    }

    [Fact]
    public void Strip_WhileSearching_FollowsTheResults()
    {
        var layout = new NavLayout([new NavSection(NavZone.Results, Items(2))]);
        Assert.Equal(NavOutcome.FocusOn(Settings), Move(layout, NavZone.Results, 1, NavKey.Tab));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Power), PanelNavigator.Move(layout, NavPosition.Search, NavKey.ShiftTab));
    }

    // ---- All tree ---------------------------------------------------------------------------------

    [Fact]
    public void Tree_UpDownWalkTheVisibleRows()
    {
        Assert.Equal(Focus(NavZone.All, 1), Move(Browse(), NavZone.All, 0, NavKey.Down));
        Assert.Equal(Focus(NavZone.All, 3), Move(Browse(), NavZone.All, 2, NavKey.Down));
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.All, 6, NavKey.Down)); // the last row: nowhere to go
        Assert.Equal(Focus(NavZone.All, 2), Move(Browse(), NavZone.All, 3, NavKey.Up));
    }

    [Fact]
    public void Tree_RightExpandsACollapsedFolder_ThenMovesToItsFirstChild()
    {
        Assert.Equal(new NavOutcome(NavActionKind.Expand, new NavPosition(NavZone.All, 3)), Move(Browse(), NavZone.All, 3, NavKey.Right));
        Assert.Equal(Focus(NavZone.All, 1), Move(Browse(), NavZone.All, 0, NavKey.Right));
        Assert.Equal(Focus(NavZone.All, 5), Move(Browse(), NavZone.All, 4, NavKey.Right));
    }

    [Fact]
    public void Tree_RightOnAChildOrAnAppDoesNothing()
    {
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.All, 1, NavKey.Right));
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.All, 6, NavKey.Right));
    }

    [Fact]
    public void Tree_RightOnAnExpandedEmptyFolderDoesNothing()
    {
        var layout = new NavLayout([new NavSection(NavZone.All, Items(2), 1, [new TreeRow(true, true), new TreeRow(true, false)])]);
        Assert.Equal(NavOutcome.None, Move(layout, NavZone.All, 0, NavKey.Right));
    }

    [Fact]
    public void Tree_LeftCollapsesAnExpandedFolder_OrGoesFromAChildToItsFolder()
    {
        Assert.Equal(new NavOutcome(NavActionKind.Collapse, new NavPosition(NavZone.All, 0)), Move(Browse(), NavZone.All, 0, NavKey.Left));
        Assert.Equal(Focus(NavZone.All, 0), Move(Browse(), NavZone.All, 2, NavKey.Left));
        Assert.Equal(Focus(NavZone.All, 4), Move(Browse(), NavZone.All, 5, NavKey.Left));
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.All, 3, NavKey.Left)); // collapsed folder
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.All, 6, NavKey.Left)); // app without a folder
    }

    // ---- Tab ----------------------------------------------------------------------------------------

    [Fact]
    public void TabOrder_SearchThenEveryZoneInVisualOrder_ThenTheStrip()
    {
        Assert.Equal(
            [NavZone.Search, NavZone.ShowAll, NavZone.Pinned, NavZone.FolderClose, NavZone.Folder,
                NavZone.NewlyInstalled, NavZone.ExpandAll, NavZone.All, NavZone.StripSettings, NavZone.StripStart, NavZone.Power],
            PanelNavigator.TabOrder(Browse()));
    }

    [Fact]
    public void Tab_CyclesForwardAndBack_EnteringEachZoneAtItsFirstItem()
    {
        var layout = Browse();
        var order = PanelNavigator.TabOrder(layout);
        var position = NavPosition.Search;
        foreach (var zone in order.Skip(1).Append(NavZone.Search))
        {
            var outcome = PanelNavigator.Move(layout, position, NavKey.Tab);
            Assert.Equal(Focus(zone, 0), outcome);
            position = outcome.Target;
        }

        // From the middle of a zone, Tab leaves it; Shift+Tab goes back to the zone before it.
        Assert.Equal(Focus(NavZone.FolderClose, 0), Move(layout, NavZone.Pinned, 9, NavKey.Tab));
        Assert.Equal(Focus(NavZone.ShowAll, 0), Move(layout, NavZone.Pinned, 9, NavKey.ShiftTab));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Power), PanelNavigator.Move(layout, NavPosition.Search, NavKey.ShiftTab));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Search), PanelNavigator.Move(layout, NavPosition.Power, NavKey.Tab));
    }

    [Fact]
    public void Tab_WhileSearching_SearchResultsStrip()
    {
        var layout = new NavLayout([new NavSection(NavZone.Results, Items(2))]);
        Assert.Equal([NavZone.Search, NavZone.Results, NavZone.StripSettings, NavZone.StripStart, NavZone.Power], PanelNavigator.TabOrder(layout));
        Assert.Equal(Focus(NavZone.Results, 0), PanelNavigator.Move(layout, NavPosition.Search, NavKey.Tab));
        Assert.Equal(NavOutcome.FocusOn(new NavPosition(NavZone.StripSettings, 0)), Move(layout, NavZone.Results, 1, NavKey.Tab));
    }

    [Fact]
    public void EmptyZonesAreLeftOut()
    {
        var layout = new NavLayout([Grid(NavZone.Pinned, 0, 6), Grid(NavZone.NewlyInstalled, 0, 3), Tree()]);
        Assert.Equal([NavZone.Search, NavZone.All, NavZone.StripSettings, NavZone.StripStart, NavZone.Power], PanelNavigator.TabOrder(layout));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Search), Move(layout, NavZone.All, 0, NavKey.Up));
    }

    [Fact]
    public void AStalePositionDoesNothing()
    {
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.Pinned, 99, NavKey.Down));
        Assert.Equal(NavOutcome.None, Move(Browse(), NavZone.Results, 0, NavKey.Down));
    }

    // ---- Close on the open folder ------------------------------------------------------------------

    [Fact]
    public void AfterFolderClosed_FocusGoesToTheFolderTile_AndTabContinuesFromThere()
    {
        var folder = new object();
        var tiles = new List<object> { "a", folder, "b" };
        // The layout after the close: no Close button or folder grid any more.
        var layout = new NavLayout([new NavSection(NavZone.Pinned, tiles, 6), Grid(NavZone.NewlyInstalled, 2, 3), Tree()]);

        var position = PanelNavigator.AfterFolderClosed(layout, folder);
        Assert.Equal(new NavPosition(NavZone.Pinned, 1), position);
        Assert.Equal(Focus(NavZone.NewlyInstalled, 0), PanelNavigator.Move(layout, position, NavKey.Tab));
        Assert.Equal(NavOutcome.FocusOn(NavPosition.Search), PanelNavigator.Move(layout, position, NavKey.ShiftTab));
    }

    [Fact]
    public void AfterFolderClosed_TileGone_FirstPinnedTile_ElseSearch()
    {
        Assert.Equal(new NavPosition(NavZone.Pinned, 0),
            PanelNavigator.AfterFolderClosed(new NavLayout([Grid(NavZone.Pinned, 3, 6), Tree()]), new object()));
        Assert.Equal(NavPosition.Search, PanelNavigator.AfterFolderClosed(new NavLayout([Tree()]), new object()));
    }

    // ---- Esc ----------------------------------------------------------------------------------------

    [Theory]
    [InlineData(true, "", EscapeAction.ClosePopup)]
    [InlineData(true, "calc", EscapeAction.ClosePopup)]
    [InlineData(false, "calc", EscapeAction.ClearSearch)]
    [InlineData(false, " ", EscapeAction.ClearSearch)]   // whitespace is text the user typed: cleared first
    [InlineData(false, "", EscapeAction.ClosePanel)]
    [InlineData(false, null, EscapeAction.ClosePanel)]
    public void EscapeOrder_PopupThenSearchThenPanel(bool popupOpen, string? search, EscapeAction expected) =>
        Assert.Equal(expected, EscapeOrder.Decide(popupOpen, search));

    [Fact]
    public void EscapeOrder_ThreePresses()
    {
        // Popup open over a search: Esc closes the popup, then clears the search, then closes the panel.
        var popupOpen = true;
        var search = "calc";
        var steps = new List<EscapeAction>();
        for (var i = 0; i < 3; i++)
        {
            var action = EscapeOrder.Decide(popupOpen, search);
            steps.Add(action);
            if (action == EscapeAction.ClosePopup)
                popupOpen = false;
            else if (action == EscapeAction.ClearSearch)
                search = "";
        }

        Assert.Equal([EscapeAction.ClosePopup, EscapeAction.ClearSearch, EscapeAction.ClosePanel], steps);
    }

    // ---- typing goes to search --------------------------------------------------------------------

    [Theory]
    [InlineData("a", false, true, true)]
    [InlineData("é", false, false, true)]
    [InlineData("a", true, false, false)]   // already in the search field: normal typing
    [InlineData(" ", false, true, false)]   // Space on a focused button presses it
    [InlineData(" ", false, false, true)]
    [InlineData("\r", false, true, false)]  // Enter: control character
    [InlineData("\b", false, true, false)]  // Backspace is handled as a key
    [InlineData("", false, true, false)]
    public void TypedText_GoesToSearch(string text, bool searchFocused, bool buttonFocused, bool expected) =>
        Assert.Equal(expected, PanelWindow.ShouldRouteToSearch(text, searchFocused, buttonFocused));
}
