using System.ComponentModel;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Icons;
using OttoStart.ViewModels;

namespace OttoStart.Tests.ViewModels;

/// <summary>Dragging in Pinned (step 12): the pure mapping, the header hint, and the drop wiring with a real StartState.</summary>
public class PinnedDragTests
{
    private static readonly DateTimeOffset LongAgo = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    private readonly List<(DragSource Source, Guid Target, DropPosition Position)> _drops = [];
    private readonly List<DragSource> _dropsAtEnd = [];
    private readonly List<(DragSource Source, string Target, DropPosition Position)> _reorders = [];
    private StartState _state = new();
    private AppInventory _inventory = new([], isComplete: true);
    private PinnedViewModel? _vm;

    // ---- Pure mapping ---------------------------------------------------------------------------

    [Theory]
    [InlineData(0.0, true, DropIndicator.Before)]
    [InlineData(0.28, true, DropIndicator.Before)]  // the 28% boundary still inserts before
    [InlineData(0.281, true, DropIndicator.Merge)]
    [InlineData(0.5, true, DropIndicator.Merge)]
    [InlineData(0.719, true, DropIndicator.Merge)]
    [InlineData(0.72, true, DropIndicator.After)]   // and 72% inserts after
    [InlineData(1.0, true, DropIndicator.After)]
    [InlineData(0.0, false, DropIndicator.Before)]
    [InlineData(0.499, false, DropIndicator.Before)] // no merge: split at 50%
    [InlineData(0.5, false, DropIndicator.After)]
    [InlineData(1.0, false, DropIndicator.After)]
    public void IndicatorFor_MapsTheHitZones(double relativeX, bool canMerge, DropIndicator expected) =>
        Assert.Equal(expected, PinnedDrag.IndicatorFor(relativeX, canMerge));

    [Theory]
    [InlineData(DropPosition.Before, DropIndicator.Before)]
    [InlineData(DropPosition.After, DropIndicator.After)]
    [InlineData(DropPosition.Merge, DropIndicator.Merge)]
    public void IndicatorAndPosition_RoundTrip(DropPosition position, DropIndicator indicator)
    {
        Assert.Equal(indicator, PinnedDrag.IndicatorFor(position));
        Assert.Equal(position, PinnedDrag.PositionOf(indicator));
    }

    [Fact]
    public void PositionOf_None_IsNull() => Assert.Null(PinnedDrag.PositionOf(DropIndicator.None));

    [Fact]
    public void HintTexts()
    {
        Assert.Equal("Drop on an app to make a folder", PinnedDrag.HintText(draggingFolder: false));
        Assert.Equal("Drop to reorder", PinnedDrag.HintText(draggingFolder: true));
        Assert.Equal("Folder created — right-click it to rename", PinnedDrag.FolderCreatedHint);
    }

    // ---- Header hint and drag state -------------------------------------------------------------

    [Fact]
    public void DraggingAnApp_ShowsTheAppHint_AndMarksTheTile()
    {
        var vm = Setup(Pinned("a", "b", "c"));
        var changed = Track(vm);

        Assert.True(vm.BeginDrag(vm.Tiles[0]));

        Assert.True(vm.IsDragging);
        Assert.Equal(PinnedDrag.AppHint, vm.DragHint);
        Assert.Equal(DragSource.FromGrid(vm.Tiles[0].Key), vm.Dragging);
        Assert.Equal([true, false, false], vm.Tiles.Select(t => t.Drag.IsSource));
        Assert.Contains(nameof(PinnedViewModel.IsDragging), changed);
        Assert.Contains(nameof(PinnedViewModel.DragHint), changed);

        vm.EndDrag();
        Assert.False(vm.IsDragging);
        Assert.All(vm.Tiles, t => Assert.False(t.Drag.IsSource));
    }

    [Fact]
    public void DraggingAFolder_ShowsTheReorderHint()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y"));
        Assert.True(vm.BeginDrag(vm.Tiles[1]));
        Assert.Equal(PinnedDrag.FolderHint, vm.DragHint);
        Assert.True(vm.Tiles[1].Drag.IsSource);
    }

    [Fact]
    public void DraggingAnAppOutOfTheOpenFolder_ShowsTheAppHint_AndFadesOnlyThatApp()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y", "z"));
        var folder = OpenFolderAt(vm, 1);

        Assert.True(vm.BeginDrag(folder.Items[1]));

        Assert.Equal(PinnedDrag.AppHint, vm.DragHint);
        Assert.Equal(DragSource.FromFolder(folder.Key, "y"), vm.Dragging);
        Assert.Equal([false, true, false], folder.Items.Select(i => i.Drag.IsSource));
        Assert.False(folder.Drag.IsSource);
    }

    [Fact]
    public void BeginDrag_RefusesBeforeTheStateIsReady_ASecondDrag_AndNonTiles()
    {
        var vm = new PinnedViewModel((app, dip, scale) => new AppIcon(app.AppId, 1), _ => Task.CompletedTask);
        vm.Update(Pinned("a"), Inventory("a"), isReady: false);
        Assert.False(vm.BeginDrag(new object()));

        vm = Setup(Pinned("a", "b"));
        Assert.False(vm.BeginDrag("not a tile"));
        Assert.True(vm.BeginDrag(vm.Tiles[0]));
        Assert.False(vm.BeginDrag(vm.Tiles[1]));
        Assert.Equal(DragSource.FromGrid(vm.Tiles[0].Key), vm.Dragging);
    }

    [Fact]
    public void BeginDrag_RefusesATileThatIsNoLongerShown()
    {
        var ids = Ids(13);
        var vm = Setup(Pinned(ids));
        vm.ShowAll = true;
        var last = vm.Tiles[12];
        vm.ShowAll = false;
        Assert.False(vm.BeginDrag(last));
    }

    // ---- Hit zones on tiles ---------------------------------------------------------------------

    [Fact]
    public void DragOver_ShowsTheZoneOnTheTargetOnly()
    {
        var vm = Setup(Pinned("a", "b", "c"));
        vm.BeginDrag(vm.Tiles[0]);
        var b = vm.Tiles[1];
        var c = vm.Tiles[2];

        Assert.Equal(DropIndicator.Before, vm.DragOver(b, 0.1));
        Assert.Equal(DropIndicator.Before, b.Drag.Indicator);
        Assert.Equal(DropIndicator.Merge, vm.DragOver(b, 0.5));
        Assert.Equal(DropIndicator.Merge, b.Drag.Indicator);
        Assert.Equal(DropIndicator.After, vm.DragOver(c, 0.9));
        Assert.Equal(DropIndicator.None, b.Drag.Indicator); // moving to another tile clears the previous one
        Assert.Equal(DropIndicator.After, c.Drag.Indicator);

        vm.ClearDropTarget();
        Assert.All(vm.Tiles, t => Assert.Equal(DropIndicator.None, t.Drag.Indicator));
    }

    [Fact]
    public void DragOver_TheDraggedTileItself_ShowsNothing()
    {
        var vm = Setup(Pinned("a", "b"));
        vm.BeginDrag(vm.Tiles[0]);
        vm.DragOver(vm.Tiles[1], 0.5);

        Assert.Equal(DropIndicator.None, vm.DragOver(vm.Tiles[0], 0.5));
        Assert.Equal(DropIndicator.None, vm.DragOver(vm.Tiles[0], 0.05));
        Assert.All(vm.Tiles, t => Assert.Equal(DropIndicator.None, t.Drag.Indicator));
    }

    [Fact]
    public void DragOver_NoTile_ShowsNothing()
    {
        var vm = Setup(Pinned("a", "b"));
        vm.BeginDrag(vm.Tiles[0]);
        vm.DragOver(vm.Tiles[1], 0.5);
        Assert.Equal(DropIndicator.None, vm.DragOver(null, 0.5));
        Assert.Equal(DropIndicator.None, vm.Tiles[1].Drag.Indicator);
    }

    [Fact]
    public void AFolderNeverMerges_ItSplitsAt50Percent()
    {
        var vm = Setup(WithFolder(Pinned("a", "b"), "F", "x", "y"));
        vm.BeginDrag(vm.Tiles[2]); // the folder

        Assert.Equal(DropIndicator.Before, vm.DragOver(vm.Tiles[0], 0.45));
        Assert.Equal(DropIndicator.After, vm.DragOver(vm.Tiles[0], 0.55));
        Assert.Equal(DropIndicator.After, vm.DragOver(vm.Tiles[1], 0.5));
    }

    [Fact]
    public void AnAppFromAFolder_CannotMergeBackIntoItsOwnFolder_ButMergesElsewhere()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y", "z"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[0]);

        Assert.Equal(DropIndicator.Before, vm.DragOver(folder, 0.45));
        Assert.Equal(DropIndicator.After, vm.DragOver(folder, 0.55));
        Assert.Equal(DropIndicator.Merge, vm.DragOver(vm.Tiles[0], 0.5));
    }

    [Fact]
    public void AnAppMergesOntoAFolder()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y"));
        vm.BeginDrag(vm.Tiles[0]);
        Assert.Equal(DropIndicator.Merge, vm.DragOver(vm.Tiles[1], 0.5));
    }

    [Fact]
    public void OnlyShownTilesAreTargets_CollapsedShowsTheFirst12()
    {
        var ids = Ids(14);
        var vm = Setup(Pinned(ids));
        vm.ShowAll = true;
        var hidden = vm.Tiles[13];
        vm.ShowAll = false;
        vm.BeginDrag(vm.Tiles[0]);

        Assert.Equal(DropIndicator.None, vm.DragOver(hidden, 0.5));
        Assert.Equal(DropIndicator.After, vm.DragOver(vm.Tiles[11], 0.9));
    }

    // ---- Drops ----------------------------------------------------------------------------------

    [Fact]
    public void Reorder_InsertsBeforeOrAfter_AndSaves()
    {
        var vm = Setup(Pinned("a", "b", "c", "d"));
        vm.BeginDrag(vm.Tiles[0]);
        var result = vm.Drop(vm.Tiles[2], 0.9); // after c

        Assert.True(result.Applied);
        Assert.Equal(["B", "C", "A", "D"], Names(vm));
        Assert.Single(_drops);
        Assert.False(vm.IsDragging);
        Assert.All(vm.Tiles, t => Assert.Equal(DropIndicator.None, t.Drag.Indicator));
        Assert.All(vm.Tiles, t => Assert.False(t.Drag.IsSource));

        vm.BeginDrag(vm.Tiles[3]);
        Assert.True(vm.Drop(vm.Tiles[0], 0.1).Applied); // before b
        Assert.Equal(["D", "B", "C", "A"], Names(vm));
    }

    [Fact]
    public void MergeOntoAnApp_CreatesFolder_OpensIt_AndShowsTheHint()
    {
        var vm = Setup(Pinned("a", "b", "c"));
        vm.BeginDrag(vm.Tiles[2]);
        vm.DragOver(vm.Tiles[0], 0.5);

        var result = vm.Drop(vm.Tiles[0], 0.5);

        Assert.True(result.Applied);
        var folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[0]);
        Assert.Equal(result.CreatedFolderKey, folder.Key);
        Assert.Equal("Folder", folder.Name);
        Assert.Equal(["a", "c"], folder.Items.Select(i => i.AppId));
        Assert.Equal(2, vm.Tiles.Count);
        Assert.Same(folder, vm.OpenFolder);
        Assert.Same(folder, vm.HintFolder);
        Assert.True(folder.ShowsCreatedHint);
        Assert.Equal(DropIndicator.None, folder.Drag.Indicator);
    }

    [Fact]
    public void FolderHint_GoesWhenDismissed_OrWhenTheFolderCloses()
    {
        var vm = Setup(Pinned("a", "b", "c", "d"));
        vm.BeginDrag(vm.Tiles[1]);
        vm.Drop(vm.Tiles[0], 0.5);
        var folder = Assert.IsType<PinnedFolderViewModel>(vm.HintFolder);

        vm.DismissFolderHint();
        Assert.Null(vm.HintFolder);
        Assert.False(folder.ShowsCreatedHint);
        Assert.Same(folder, vm.OpenFolder); // the folder stays open

        vm.BeginDrag(vm.Tiles[2]);
        vm.Drop(vm.Tiles[1], 0.5);
        var second = Assert.IsType<PinnedFolderViewModel>(vm.HintFolder);
        Assert.NotSame(folder, second);
        vm.CloseFolder();
        Assert.Null(vm.HintFolder);
        Assert.False(second.ShowsCreatedHint);
    }

    [Fact]
    public void FolderHint_GoesOnTheNextDrag()
    {
        var vm = Setup(Pinned("a", "b", "c"));
        vm.BeginDrag(vm.Tiles[1]);
        vm.Drop(vm.Tiles[0], 0.5);
        Assert.NotNull(vm.HintFolder);

        Assert.True(vm.BeginDrag(vm.Tiles[1]));
        Assert.Null(vm.HintFolder);
    }

    [Fact]
    public void FolderHint_GoesWhenAnotherFolderOpens()
    {
        var vm = Setup(WithFolder(Pinned("a", "b"), "Other", "x", "y"));
        vm.BeginDrag(vm.Tiles[1]);
        vm.Drop(vm.Tiles[0], 0.5);
        var created = Assert.IsType<PinnedFolderViewModel>(vm.HintFolder);
        var other = vm.Tiles.OfType<PinnedFolderViewModel>().Single(f => f != created);

        other.ActivateCommand.Execute(null);

        Assert.Null(vm.HintFolder);
        Assert.False(created.ShowsCreatedHint);
    }

    [Fact]
    public void FolderHint_GoesWhenTheMenuCloses()
    {
        var vm = Setup(Pinned("a", "b"));
        vm.BeginDrag(vm.Tiles[1]);
        vm.Drop(vm.Tiles[0], 0.5);
        var created = Assert.IsType<PinnedFolderViewModel>(vm.HintFolder);

        vm.ResetTransientState();

        Assert.Null(vm.HintFolder);
        Assert.False(created.ShowsCreatedHint);
        Assert.Null(vm.OpenFolder);
    }

    [Fact]
    public void MergeOntoAFolder_AppendsTheApp_AndOpensNothing()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y"));
        vm.BeginDrag(vm.Tiles[0]);

        var result = vm.Drop(vm.Tiles[1], 0.5);

        Assert.True(result.Applied);
        Assert.Null(result.CreatedFolderKey);
        var folder = Assert.IsType<PinnedFolderViewModel>(Assert.Single(vm.Tiles));
        Assert.Equal(["x", "y", "a"], folder.Items.Select(i => i.AppId));
        Assert.Null(vm.OpenFolder);
        Assert.Null(vm.HintFolder);
    }

    [Fact]
    public void DraggingAnAppOutOfAFolder_MovesItToTheGrid_AndTheFolderStaysOpen()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y", "z"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[1]); // y

        var result = vm.Drop(vm.Tiles[0], 0.1); // before a

        Assert.True(result.Applied);
        Assert.Equal(["Y", "A", "F"], Names(vm));
        Assert.Same(folder, vm.Tiles[2]);
        Assert.Equal(["x", "z"], folder.Items.Select(i => i.AppId));
        Assert.Same(folder, vm.OpenFolder);
        Assert.All(folder.Items, i => Assert.False(i.Drag.IsSource));
    }

    [Fact]
    public void DraggingOutOfATwoAppFolder_TurnsTheFolderBackIntoItsApp_AndClosesIt()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[0]); // x

        Assert.True(vm.Drop(vm.Tiles[0], 0.9).Applied); // after a

        Assert.Equal(["A", "X", "Y"], Names(vm));
        Assert.All(vm.Tiles, t => Assert.IsType<PinnedAppViewModel>(t));
        Assert.Null(vm.OpenFolder);
        Assert.Single(_state.Pinned, e => e is PinnedApp { AppId: "y" });
    }

    [Fact]
    public void MergingAppsOutOfAFolderIntoAnother_EmptiesAndRemovesNothingElse()
    {
        // A 2-app folder whose app is merged onto another app: the old folder collapses to its last app, a new folder appears.
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[0]); // x

        var result = vm.Drop(vm.Tiles[0], 0.5); // merge onto a

        Assert.NotNull(result.CreatedFolderKey);
        var created = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[0]);
        Assert.Equal(["a", "x"], created.Items.Select(i => i.AppId));
        Assert.IsType<PinnedAppViewModel>(vm.Tiles[1]);
        Assert.Equal("Y", vm.Tiles[1].Name);
        Assert.Same(created, vm.OpenFolder);
    }

    [Fact]
    public void DraggingAFolder_Reorders()
    {
        var vm = Setup(WithFolder(Pinned("a", "b"), "F", "x", "y"));
        vm.BeginDrag(vm.Tiles[2]);

        Assert.True(vm.Drop(vm.Tiles[0], 0.5).Applied); // 50% = after when it can't merge

        Assert.Equal(["A", "F", "B"], Names(vm));
        Assert.Null(vm.HintFolder);
    }

    [Fact]
    public void DroppingOnTheDraggedTile_OrWithoutADrag_ChangesNothing()
    {
        var vm = Setup(Pinned("a", "b"));
        vm.BeginDrag(vm.Tiles[0]);
        Assert.False(vm.Drop(vm.Tiles[0], 0.5).Applied);
        Assert.False(vm.IsDragging);

        Assert.False(vm.Drop(vm.Tiles[1], 0.5).Applied); // no drag running
        Assert.False(vm.Drop(null, 0.5).Applied);
        Assert.Empty(_drops);
        Assert.Empty(_dropsAtEnd);
        Assert.Equal(["A", "B"], Names(vm));
    }

    // ---- Drop on no tile (DECISIONS 2026-10-14 "Drag feel in Pinned") -----------------------------

    [Fact]
    public void DroppingOnNoTile_MovesTheAppToTheEnd()
    {
        var vm = Setup(Pinned("a", "b", "c"));
        vm.BeginDrag(vm.Tiles[0]);

        Assert.Equal(DropIndicator.None, vm.DragOver(null, 0));
        var result = vm.Drop(null, 0);

        Assert.True(result.Applied);
        Assert.Null(result.CreatedFolderKey);
        Assert.Equal(["B", "C", "A"], Names(vm));
        Assert.False(vm.IsDragging);
        Assert.Empty(_drops);
        Assert.Single(_dropsAtEnd);
    }

    [Fact]
    public void DroppingTheLastTileOnNoTile_ChangesNothing()
    {
        var vm = Setup(Pinned("a", "b"));
        vm.BeginDrag(vm.Tiles[1]);

        Assert.False(vm.Drop(null, 0).Applied);
        Assert.Equal(["A", "B"], Names(vm));
    }

    [Fact]
    public void DroppingAFolderOnNoTile_MovesItToTheEnd()
    {
        var vm = Setup(new StartState([new PinnedFolder(Guid.NewGuid(), "F", ["x", "y"]), new PinnedApp(Guid.NewGuid(), "a")],
            null, null, null, null, null));
        vm.BeginDrag(vm.Tiles[0]); // F

        Assert.True(vm.Drop(null, 0).Applied);

        Assert.Equal(["A", "F"], Names(vm));
    }

    [Fact]
    public void DroppingAnAppFromTheOpenFolderOnNoTile_MovesItOut_FolderStaysOpen()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y", "z"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[0]); // x, released over the folder panel itself

        Assert.True(vm.Drop(null, 0).Applied);

        Assert.Equal(["A", "F", "X"], Names(vm));
        Assert.Equal(["y", "z"], folder.Items.Select(i => i.AppId));
        Assert.Same(folder, vm.OpenFolder);
    }

    [Fact]
    public void DroppingAnAppFromATwoAppFolderOnNoTile_TheFolderBecomesTheOtherApp_AndCloses()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[1]); // y

        Assert.True(vm.Drop(null, 0).Applied);

        Assert.Equal(["A", "X", "Y"], Names(vm));
        Assert.All(vm.Tiles, t => Assert.IsType<PinnedAppViewModel>(t));
        Assert.Null(vm.OpenFolder);
    }

    [Fact]
    public void AnAppInTheDraggedAppsOwnFolder_IsRecognised_OnlyForAFolderSource()
    {
        var vm = Setup(WithFolder(WithFolder(Pinned("a"), "F", "x", "y"), "G", "p", "q"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[0]); // x

        Assert.True(vm.IsInDraggedAppsFolder(folder.Items[0])); // itself
        Assert.True(vm.IsInDraggedAppsFolder(folder.Items[1])); // its sibling
        Assert.False(vm.IsInDraggedAppsFolder(vm.Tiles[0]));
        Assert.False(vm.IsInDraggedAppsFolder(null));
        vm.EndDrag();
        Assert.Equal(["A", "F", "G"], Names(vm)); // ending the drag there changed nothing

        var other = OpenFolderAt(vm, 2);
        vm.BeginDrag(vm.Tiles[0]); // a grid app over another folder's panel
        Assert.False(vm.IsInDraggedAppsFolder(other.Items[0]));
    }

    // ---- Reorder inside the open folder (DECISIONS 2026-10-17) ----------------------------------------

    [Fact]
    public void DraggingOverASibling_ShowsBeforeOrAfter_NeverMerge_AndNothingOnItsOwnTile()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y", "z"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[0]); // x

        Assert.Equal(DropIndicator.Before, vm.FolderDragOver(folder.Items[2], 0.2));
        Assert.Equal(DropIndicator.Before, folder.Items[2].Drag.Indicator);
        Assert.Equal(DropIndicator.Before, vm.FolderDragOver(folder.Items[2], 0.49));
        Assert.Equal(DropIndicator.After, vm.FolderDragOver(folder.Items[2], 0.5)); // the middle is no merge zone
        Assert.Equal(DropIndicator.After, folder.Items[2].Drag.Indicator);

        Assert.Equal(DropIndicator.After, vm.FolderDragOver(folder.Items[1], 0.9));
        Assert.Equal(DropIndicator.None, folder.Items[2].Drag.Indicator); // moved to the new target
        Assert.Equal(DropIndicator.None, vm.FolderDragOver(folder.Items[0], 0.9)); // its own tile
        Assert.All(folder.Items, i => Assert.Equal(DropIndicator.None, i.Drag.Indicator));

        // Over a grid tile the folder indicator goes, and back.
        vm.FolderDragOver(folder.Items[1], 0.1);
        vm.DragOver(vm.Tiles[0], 0.5);
        Assert.Equal(DropIndicator.None, folder.Items[1].Drag.Indicator);
        vm.FolderDragOver(folder.Items[1], 0.1);
        Assert.Equal(DropIndicator.None, vm.Tiles[0].Drag.Indicator);

        vm.EndDrag();
        Assert.All(folder.Items, i => Assert.Equal(DropIndicator.None, i.Drag.Indicator));
    }

    [Theory]
    [InlineData(0, 2, 0.9, new[] { "Y", "Z", "X" })] // x after z
    [InlineData(2, 0, 0.1, new[] { "Z", "X", "Y" })] // z before x
    [InlineData(0, 1, 0.9, new[] { "Y", "X", "Z" })] // x after y
    public void DroppingOnASibling_ReordersInsideTheFolder_FolderStaysOpen(int from, int onto, double relativeX, string[] expected)
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y", "z"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[from]);

        var result = vm.FolderDrop(folder.Items[onto], relativeX);

        Assert.True(result.Applied);
        Assert.Null(result.CreatedFolderKey);
        Assert.False(vm.IsDragging);
        Assert.Same(folder, vm.OpenFolder);
        Assert.Equal(expected, folder.Items.Select(i => i.Name));
        Assert.Equal(["A", "F"], Names(vm)); // the top level is unchanged
        Assert.Empty(_drops);
        Assert.Empty(_dropsAtEnd);
        Assert.All(folder.Items, i => Assert.Equal(DropIndicator.None, i.Drag.Indicator));
        Assert.All(folder.Items, i => Assert.False(i.Drag.IsSource));
    }

    [Fact]
    public void DroppingOnASibling_InATwoAppFolder_SwapsThem_AndNeverBreaksTheFolder()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[1]); // y

        Assert.True(vm.FolderDrop(folder.Items[0], 0.3).Applied);

        Assert.Equal(["Y", "X"], folder.Items.Select(i => i.Name));
        Assert.IsType<PinnedFolderViewModel>(vm.Tiles[1]);
        Assert.Same(folder, vm.OpenFolder);
    }

    [Fact]
    public void DroppingOnItsOwnTile_ChangesNothing_AndEndsTheDrag()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[0]);

        Assert.False(vm.FolderDrop(folder.Items[0], 0.9).Applied);

        Assert.False(vm.IsDragging);
        Assert.Empty(_reorders);
        Assert.Equal(["X", "Y"], folder.Items.Select(i => i.Name));
    }

    [Fact]
    public void FolderDragOver_NotForAGridSource_OrAnotherFoldersApp()
    {
        var vm = Setup(WithFolder(WithFolder(Pinned("a"), "F", "x", "y"), "G", "p", "q"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(vm.Tiles[0]); // a grid app
        Assert.Equal(DropIndicator.None, vm.FolderDragOver(folder.Items[0], 0.1));
        Assert.False(vm.FolderDrop(folder.Items[0], 0.1).Applied);

        vm.BeginDrag(folder.Items[0]);
        var other = (PinnedFolderViewModel)vm.Tiles[2];
        Assert.Equal(DropIndicator.None, vm.FolderDragOver(other.Items[0], 0.1));
        vm.EndDrag();
        Assert.Empty(_reorders);
    }

    [Fact]
    public void DroppingOnNoTile_WhileCollapsed_ExpandsSoTheItemStaysInSight()
    {
        var vm = Setup(Pinned(Ids(14)));
        Assert.False(vm.ShowAll);
        vm.BeginDrag(vm.Tiles[0]);

        Assert.True(vm.Drop(null, 0).Applied);

        Assert.True(vm.ShowAll);
        Assert.Equal("APP01", vm.Tiles[^1].Name);
        Assert.Equal(14, vm.Tiles.Count);
    }

    [Fact]
    public void DroppingOnNoTile_WhenTheDraggedItemVanished_ChangesNothing()
    {
        var vm = Setup(Pinned("a", "b", "c"));
        vm.BeginDrag(vm.Tiles[0]);
        vm.Update(_state, Inventory("b", "c"), isReady: true); // a re-scan hides a mid-drag

        Assert.False(vm.Drop(null, 0).Applied);
        Assert.Empty(_dropsAtEnd);
    }

    [Fact]
    public void ARefusedDrop_ReportsNotApplied_AndOpensNothing()
    {
        var vm = new PinnedViewModel((app, dip, scale) => new AppIcon(app.AppId, 1), _ => Task.CompletedTask,
            (_, _, _) => DropResult.NotApplied);
        vm.Update(Pinned("a", "b"), Inventory("a", "b"), isReady: true);
        vm.BeginDrag(vm.Tiles[0]);
        Assert.False(vm.Drop(vm.Tiles[1], 0.5).Applied);
        Assert.Null(vm.OpenFolder);
        Assert.Null(vm.HintFolder);
    }

    [Fact]
    public void TheMenuClosing_EndsTheDrag()
    {
        var vm = Setup(Pinned("a", "b"));
        vm.BeginDrag(vm.Tiles[0]);
        vm.DragOver(vm.Tiles[1], 0.5);

        vm.ResetTransientState();

        Assert.False(vm.IsDragging);
        Assert.All(vm.Tiles, t => Assert.Equal(DropIndicator.None, t.Drag.Indicator));
        Assert.All(vm.Tiles, t => Assert.False(t.Drag.IsSource));
    }

    [Fact]
    public void ARescanMidDrag_KeepsTheSourceMarked_AndDropsATargetThatWentAway()
    {
        var vm = Setup(Pinned("a", "b", "c"));
        vm.BeginDrag(vm.Tiles[0]);
        vm.DragOver(vm.Tiles[2], 0.5);
        var c = vm.Tiles[2];

        _inventory = Inventory("a", "b"); // c is missing from the next scan
        vm.Update(_state, _inventory, isReady: true);

        Assert.True(vm.IsDragging);
        Assert.True(vm.Tiles[0].Drag.IsSource);
        Assert.Equal(DropIndicator.None, c.Drag.Indicator);
        Assert.Equal(DropIndicator.Merge, vm.DragOver(vm.Tiles[1], 0.5));
    }

    [Fact]
    public void TheDraggedAppVanishingMidDrag_RefusesTheDrop()
    {
        // Review step 12, finding 1: pinned [a, b, c]; drag a; a re-scan drops a from the inventory (its entry stays in the
        // state for the grace period); releasing on the middle of c must not make a folder [c, a].
        var vm = Setup(Pinned("a", "b", "c"));
        vm.BeginDrag(vm.Tiles[0]);
        Assert.Equal(DropIndicator.Merge, vm.DragOver(vm.Tiles[2], 0.5));
        var c = vm.Tiles[2];

        _inventory = Inventory("b", "c");
        vm.Update(_state, _inventory, isReady: true);

        Assert.Equal(DropIndicator.None, c.Drag.Indicator); // the shown indicator went with the source
        Assert.Equal(DropIndicator.None, vm.DragOver(c, 0.5));
        Assert.Equal(DropIndicator.None, vm.DragOver(c, 0.1));
        Assert.False(vm.Drop(c, 0.5).Applied);
        Assert.Empty(_drops);
        Assert.All(_state.Pinned, e => Assert.IsType<PinnedApp>(e));
        Assert.Null(vm.OpenFolder);
        Assert.Null(vm.HintFolder);
    }

    [Fact]
    public void TheDraggedFolderAppVanishingMidDrag_RefusesTheDrop()
    {
        var vm = Setup(WithFolder(Pinned("a"), "F", "x", "y", "z"));
        var folder = OpenFolderAt(vm, 1);
        vm.BeginDrag(folder.Items[1]); // y

        _inventory = Inventory("a", "x", "z");
        vm.Update(_state, _inventory, isReady: true);

        Assert.Equal(DropIndicator.None, vm.DragOver(vm.Tiles[0], 0.1));
        Assert.False(vm.Drop(vm.Tiles[0], 0.1).Applied);
        Assert.Empty(_drops);
        Assert.Equal(["x", "y", "z"], Assert.IsType<PinnedFolder>(_state.Pinned[1]).Items);
    }

    [Fact]
    public void ATargetNoLongerShown_RefusesTheDrop()
    {
        var vm = Setup(Pinned("a", "b", "c"));
        vm.BeginDrag(vm.Tiles[0]);
        var c = vm.Tiles[2];

        _inventory = Inventory("a", "b");
        vm.Update(_state, _inventory, isReady: true);

        Assert.False(vm.Drop(c, 0.5).Applied);
        Assert.Empty(_drops);
    }

    // ---- Helpers --------------------------------------------------------------------------------

    private PinnedViewModel Setup(StartState state, AppInventory? inventory = null)
    {
        _state = state;
        _inventory = inventory ?? new AppInventory(AllIds(state).Select(App), isComplete: true);
        _vm = new PinnedViewModel((app, dip, scale) => new AppIcon(app.AppId, IconCache.PixelSize(dip, scale)),
            _ => Task.CompletedTask, Drop, DropAtEnd, ReorderInFolder);
        _vm.Update(_state, _inventory, isReady: true);
        return _vm;
    }

    /// <summary>What AppModel.Drop does: apply the rule; if applied, the model's Changed updates the section before returning.</summary>
    private DropResult Drop(DragSource source, Guid target, DropPosition position)
    {
        _drops.Add((source, target, position));
        var result = _state.Drop(source, target, position);
        if (result.Applied)
            _vm!.Update(_state, _inventory, isReady: true);
        return result;
    }

    /// <summary>What AppModel.ReorderInFolder does.</summary>
    private DropResult ReorderInFolder(DragSource source, string target, DropPosition position)
    {
        _reorders.Add((source, target, position));
        var result = _state.ReorderInFolder(source, target, position);
        if (result.Applied)
            _vm!.Update(_state, _inventory, isReady: true);
        return result;
    }

    /// <summary>What AppModel.DropAtEnd does.</summary>
    private DropResult DropAtEnd(DragSource source)
    {
        _dropsAtEnd.Add(source);
        var result = _state.DropAtEnd(source);
        if (result.Applied)
            _vm!.Update(_state, _inventory, isReady: true);
        return result;
    }

    private static PinnedFolderViewModel OpenFolderAt(PinnedViewModel vm, int index)
    {
        var folder = Assert.IsType<PinnedFolderViewModel>(vm.Tiles[index]);
        folder.ActivateCommand.Execute(null);
        Assert.Same(folder, vm.OpenFolder);
        return folder;
    }

    private static List<string> Track(INotifyPropertyChanged vm)
    {
        var names = new List<string>();
        vm.PropertyChanged += (_, e) => names.Add(e.PropertyName!);
        return names;
    }

    private static string[] Names(PinnedViewModel vm) => vm.Tiles.Select(t => t.Name).ToArray();

    private static IEnumerable<string> AllIds(StartState state) => state.Pinned.SelectMany(e => e switch
    {
        PinnedApp app => [app.AppId],
        PinnedFolder folder => folder.Items,
        _ => [],
    });

    private static AppEntry App(string id) => new() { AppId = id, Name = id.ToUpperInvariant(), InstallDate = LongAgo };

    private static AppInventory Inventory(params string[] ids) => new(ids.Select(App), isComplete: true);

    private static string[] Ids(int count) => Enumerable.Range(1, count).Select(i => $"app{i:00}").ToArray();

    private static StartState Pinned(params string[] ids)
    {
        var state = new StartState();
        foreach (var id in ids)
            Assert.True(state.Pin(id));
        return state;
    }

    private static StartState WithFolder(StartState state, string name, params string[] ids)
    {
        var pinned = state.Pinned.ToList();
        pinned.Add(new PinnedFolder(Guid.NewGuid(), name, ids));
        return new StartState(pinned, state.Renames, state.Launched, state.FirstSeen, state.MissingSince, state.DismissedNew);
    }
}
