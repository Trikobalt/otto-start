using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

/// <summary>Handoff README, "Dragging in Pinned" (drop table and "What happens on drop").</summary>
public sealed class DropTests
{
    // ---- Hit zones ----

    [Theory]
    [InlineData(0.00, DropPosition.Before)]
    [InlineData(0.20, DropPosition.Before)]
    [InlineData(0.28, DropPosition.Before)]
    [InlineData(0.29, DropPosition.Merge)]
    [InlineData(0.50, DropPosition.Merge)]
    [InlineData(0.71, DropPosition.Merge)]
    [InlineData(0.72, DropPosition.After)]
    [InlineData(1.00, DropPosition.After)]
    public void PositionFor_WhenMergeIsAllowed_Uses28_44_28(double x, DropPosition expected) =>
        Assert.Equal(expected, StartState.PositionFor(x, canMerge: true));

    [Theory]
    [InlineData(0.00, DropPosition.Before)]
    [InlineData(0.40, DropPosition.Before)]
    [InlineData(0.49, DropPosition.Before)]
    [InlineData(0.50, DropPosition.After)]
    [InlineData(0.60, DropPosition.After)]
    [InlineData(1.00, DropPosition.After)]
    public void PositionFor_WhenMergeIsNotAllowed_SplitsAt50(double x, DropPosition expected) =>
        Assert.Equal(expected, StartState.PositionFor(x, canMerge: false));

    [Fact]
    public void CanMerge_AppOntoAppOrFolder()
    {
        var a = A("a");
        var b = A("b");
        var folder = F("x", "y");
        var state = WithPinned(a, b, folder);

        Assert.True(state.CanMerge(DragSource.FromGrid(a.Key), b.Key));
        Assert.True(state.CanMerge(DragSource.FromGrid(a.Key), folder.Key));
    }

    [Fact]
    public void CanMerge_FolderNever()
    {
        var a = A("a");
        var folder = F("x", "y");
        var other = F("p", "q");
        var state = WithPinned(a, folder, other);

        Assert.False(state.CanMerge(DragSource.FromGrid(folder.Key), a.Key));
        Assert.False(state.CanMerge(DragSource.FromGrid(folder.Key), other.Key));
    }

    [Fact]
    public void CanMerge_AppFromFolder_NotIntoItsOwnFolder_ButIntoOthers()
    {
        var a = A("a");
        var folder = F("x", "y");
        var other = F("p", "q");
        var state = WithPinned(a, folder, other);

        Assert.False(state.CanMerge(DragSource.FromFolder(folder.Key, "x"), folder.Key));
        Assert.True(state.CanMerge(DragSource.FromFolder(folder.Key, "x"), other.Key));
        Assert.True(state.CanMerge(DragSource.FromFolder(folder.Key, "x"), a.Key));
    }

    [Fact]
    public void CanMerge_OntoItself_OrUnknownTarget_IsFalse()
    {
        var a = A("a");
        var state = WithPinned(a, A("b"));

        Assert.False(state.CanMerge(DragSource.FromGrid(a.Key), a.Key));
        Assert.False(state.CanMerge(DragSource.FromGrid(a.Key), Guid.NewGuid()));
    }

    // ---- Before / after ----

    [Fact]
    public void Before_MovesTheTileLeftOfTheTarget_KeepingItsKey()
    {
        var a = A("a");
        var c = A("c");
        var state = WithPinned(a, A("b"), c, A("d"));

        var result = state.Drop(DragSource.FromGrid(c.Key), a.Key, DropPosition.Before);

        Assert.True(result.Applied);
        Assert.Null(result.CreatedFolderKey);
        Assert.Equal("c a b d", Layout(state));
        Assert.Equal(c.Key, state.Pinned[0].Key);
    }

    [Fact]
    public void After_MovesTheTileRightOfTheTarget()
    {
        var a = A("a");
        var c = A("c");
        var state = WithPinned(a, A("b"), c, A("d"));

        Assert.True(state.Drop(DragSource.FromGrid(a.Key), c.Key, DropPosition.After).Applied);

        Assert.Equal("b c a d", Layout(state));
    }

    [Fact]
    public void After_TheLastTile_MovesToTheEnd()
    {
        var a = A("a");
        var d = A("d");
        var state = WithPinned(a, A("b"), d);

        state.Drop(DragSource.FromGrid(a.Key), d.Key, DropPosition.After);

        Assert.Equal("b d a", Layout(state));
    }

    [Fact]
    public void Before_TheNextTile_LeavesTheOrderUnchanged()
    {
        var a = A("a");
        var b = A("b");
        var state = WithPinned(a, b, A("c"));

        Assert.True(state.Drop(DragSource.FromGrid(a.Key), b.Key, DropPosition.Before).Applied);

        Assert.Equal("a b c", Layout(state));
    }

    [Fact]
    public void Folder_CanBeReordered()
    {
        var folder = F("x", "y");
        var c = A("c");
        var state = WithPinned(folder, A("b"), c);

        Assert.True(state.Drop(DragSource.FromGrid(folder.Key), c.Key, DropPosition.After).Applied);

        Assert.Equal("b c Folder[x,y]", Layout(state));
        Assert.Equal(folder.Key, state.Pinned[2].Key);
    }

    [Fact]
    public void FolderOntoFolder_BeforeAfter_Reorders()
    {
        var f1 = F("a", "b");
        var f2 = F("c", "d");
        var state = WithPinned(f1, f2);

        Assert.True(state.Drop(DragSource.FromGrid(f2.Key), f1.Key, DropPosition.Before).Applied);

        Assert.Equal("Folder[c,d] Folder[a,b]", Layout(state));
    }

    [Fact]
    public void DroppingOntoItself_DoesNothing()
    {
        var a = A("a");
        var state = WithPinned(a, A("b"));

        foreach (var position in Enum.GetValues<DropPosition>())
            Assert.False(state.Drop(DragSource.FromGrid(a.Key), a.Key, position).Applied);

        Assert.Equal("a b", Layout(state));
    }

    // ---- Merge ----

    [Fact]
    public void MergeOntoApp_ReplacesTheTargetWithANewFolder_TargetThenDragged()
    {
        var b = A("b");
        var d = A("d");
        var state = WithPinned(A("a"), b, A("c"), d);

        var result = state.Drop(DragSource.FromGrid(d.Key), b.Key, DropPosition.Merge);

        Assert.True(result.Applied);
        Assert.Equal("a Folder[b,d] c", Layout(state));
        var folder = Assert.IsType<PinnedFolder>(state.Pinned[1]);
        Assert.Equal(result.CreatedFolderKey, folder.Key);
        Assert.NotEqual(b.Key, folder.Key);
        Assert.Equal("Folder", folder.Name);
    }

    [Fact]
    public void MergeOntoApp_FromTheLeft_KeepsTheFolderInTheTargetsSpot()
    {
        var a = A("a");
        var c = A("c");
        var state = WithPinned(a, A("b"), c);

        state.Drop(DragSource.FromGrid(a.Key), c.Key, DropPosition.Merge);

        Assert.Equal("b Folder[c,a]", Layout(state));
    }

    [Fact]
    public void MergeOntoFolder_AppendsTheApp()
    {
        var folder = F("x", "y");
        var a = A("a");
        var state = WithPinned(a, folder, A("b"));

        var result = state.Drop(DragSource.FromGrid(a.Key), folder.Key, DropPosition.Merge);

        Assert.True(result.Applied);
        Assert.Null(result.CreatedFolderKey);
        Assert.Equal("Folder[x,y,a] b", Layout(state));
        Assert.Equal(folder.Key, state.Pinned[0].Key);
    }

    [Fact]
    public void MergeOntoFolder_KeepsItsName()
    {
        var folder = NamedFolder("Work", "x", "y");
        var a = A("a");
        var state = WithPinned(folder, a);

        state.Drop(DragSource.FromGrid(a.Key), folder.Key, DropPosition.Merge);

        Assert.Equal("Work[x,y,a]", Layout(state));
    }

    [Fact]
    public void MergeAFolder_IsRejected_AndChangesNothing()
    {
        var folder = F("x", "y");
        var a = A("a");
        var state = WithPinned(folder, a);

        Assert.Equal(DropResult.NotApplied, state.Drop(DragSource.FromGrid(folder.Key), a.Key, DropPosition.Merge));

        Assert.Equal("Folder[x,y] a", Layout(state));
    }

    [Fact]
    public void MergeBackIntoOwnFolder_IsRejected_AndChangesNothing()
    {
        var folder = F("x", "y", "z");
        var state = WithPinned(A("a"), folder);

        Assert.False(state.Drop(DragSource.FromFolder(folder.Key, "y"), folder.Key, DropPosition.Merge).Applied);

        Assert.Equal("a Folder[x,y,z]", Layout(state));
    }

    // ---- Out of a folder ----

    [Fact]
    public void AppOutOfAFolderOfThree_ToTheGrid_LeavesAFolderOfTwo_AndGetsANewKey()
    {
        var folder = F("x", "y", "z");
        var a = A("a");
        var state = WithPinned(a, folder);

        Assert.True(state.Drop(DragSource.FromFolder(folder.Key, "y"), a.Key, DropPosition.Before).Applied);

        Assert.Equal("y a Folder[x,z]", Layout(state));
        Assert.DoesNotContain(state.Pinned[0].Key, new[] { a.Key, folder.Key });
        Assert.Equal(folder.Key, state.Pinned[2].Key);
    }

    [Fact]
    public void AppOutOfAFolderOfTwo_TheFolderTurnsIntoTheOtherApp_InPlace()
    {
        var folder = F("x", "y");
        var b = A("b");
        var state = WithPinned(A("a"), folder, b);

        state.Drop(DragSource.FromFolder(folder.Key, "x"), b.Key, DropPosition.After);

        Assert.Equal("a y b x", Layout(state));
    }

    [Fact]
    public void AppOutOfItsFolder_NextToThatFolder_IsAllowed()
    {
        var folder = F("x", "y", "z");
        var state = WithPinned(A("a"), folder);

        Assert.True(state.Drop(DragSource.FromFolder(folder.Key, "x"), folder.Key, DropPosition.After).Applied);

        Assert.Equal("a Folder[y,z] x", Layout(state));
    }

    [Fact]
    public void AppOutOfAFolderOfTwo_NextToThatFolder_TheFolderCollapses()
    {
        var folder = F("x", "y");
        var state = WithPinned(A("a"), folder);

        state.Drop(DragSource.FromFolder(folder.Key, "x"), folder.Key, DropPosition.Before);

        Assert.Equal("a x y", Layout(state));
    }

    [Fact]
    public void AppOutOfAFolder_MergedOntoAnApp_MakesANewFolder_AndTheOldOneCollapses()
    {
        var folder = F("x", "y");
        var a = A("a");
        var state = WithPinned(folder, a);

        var result = state.Drop(DragSource.FromFolder(folder.Key, "y"), a.Key, DropPosition.Merge);

        Assert.Equal("x Folder[a,y]", Layout(state));
        Assert.Equal(result.CreatedFolderKey, state.Pinned[1].Key);
    }

    [Fact]
    public void AppOutOfAFolder_MergedIntoAnotherFolder()
    {
        var f1 = F("x", "y", "z");
        var f2 = F("p", "q");
        var state = WithPinned(f1, f2);

        state.Drop(DragSource.FromFolder(f1.Key, "z"), f2.Key, DropPosition.Merge);

        Assert.Equal("Folder[x,y] Folder[p,q,z]", Layout(state));
    }

    [Fact]
    public void AppOutOfAFolder_MatchesTheAppIdCaseInsensitively()
    {
        var folder = F("x", "Y", "z");
        var a = A("a");
        var state = WithPinned(a, folder);

        Assert.True(state.Drop(DragSource.FromFolder(folder.Key, "y"), a.Key, DropPosition.After).Applied);

        Assert.Equal("a Y Folder[x,z]", Layout(state));
    }

    // ---- Invalid drops ----

    [Fact]
    public void UnknownSourceOrTarget_DoesNothing()
    {
        var a = A("a");
        var folder = F("x", "y");
        var state = WithPinned(a, folder);

        Assert.False(state.Drop(DragSource.FromGrid(Guid.NewGuid()), a.Key, DropPosition.Before).Applied);
        Assert.False(state.Drop(DragSource.FromGrid(a.Key), Guid.NewGuid(), DropPosition.Before).Applied);
        Assert.False(state.Drop(DragSource.FromFolder(folder.Key, "nope"), a.Key, DropPosition.Before).Applied);
        Assert.False(state.Drop(DragSource.FromFolder(a.Key, "a"), folder.Key, DropPosition.Before).Applied);
        Assert.False(state.Drop(DragSource.FromFolder(Guid.NewGuid(), "x"), a.Key, DropPosition.Before).Applied);

        Assert.Equal("a Folder[x,y]", Layout(state));
    }

    // ---- Drop on no tile (DECISIONS 2026-10-14 "Drag feel in Pinned") ----

    [Fact]
    public void DropAtEnd_GridApp_MovesToTheEnd_KeepsItsKey()
    {
        var a = A("a");
        var state = WithPinned(a, A("b"), F("x", "y"));

        Assert.True(state.DropAtEnd(DragSource.FromGrid(a.Key)).Applied);

        Assert.Equal("b Folder[x,y] a", Layout(state));
        Assert.Equal(a.Key, state.Pinned[^1].Key);
    }

    [Fact]
    public void DropAtEnd_Folder_MovesToTheEnd()
    {
        var folder = NamedFolder("Office", "x", "y");
        var state = WithPinned(A("a"), folder, A("b"));

        var result = state.DropAtEnd(DragSource.FromGrid(folder.Key));

        Assert.True(result.Applied);
        Assert.Null(result.CreatedFolderKey);
        Assert.Equal("a b Office[x,y]", Layout(state));
    }

    [Fact]
    public void DropAtEnd_TheLastEntry_ChangesNothing()
    {
        var b = A("b");
        var state = WithPinned(A("a"), b);

        Assert.False(state.DropAtEnd(DragSource.FromGrid(b.Key)).Applied);
        Assert.Equal("a b", Layout(state));
    }

    [Fact]
    public void DropAtEnd_FromAFolderOfThree_MovesTheAppOut_FolderStays()
    {
        var folder = F("x", "y", "z");
        var state = WithPinned(folder, A("a"));

        Assert.True(state.DropAtEnd(DragSource.FromFolder(folder.Key, "y")).Applied);

        Assert.Equal("Folder[x,z] a y", Layout(state));
        Assert.Equal(folder.Key, state.Pinned[0].Key);
    }

    [Fact]
    public void DropAtEnd_FromAFolderOfTwo_TheFolderBecomesTheOtherAppInItsPlace()
    {
        var folder = F("x", "y");
        var state = WithPinned(A("a"), folder, A("b"));

        Assert.True(state.DropAtEnd(DragSource.FromFolder(folder.Key, "x")).Applied);

        Assert.Equal("a y b x", Layout(state));
        Assert.Empty(state.Pinned.OfType<PinnedFolder>());
    }

    [Fact]
    public void DropAtEnd_FromTheLastFolder_StillMovesTheAppOut()
    {
        var folder = F("x", "y", "z");
        var state = WithPinned(A("a"), folder);

        Assert.True(state.DropAtEnd(DragSource.FromFolder(folder.Key, "x")).Applied);

        Assert.Equal("a Folder[y,z] x", Layout(state));
    }

    [Fact]
    public void DropAtEnd_UnknownSource_DoesNothing()
    {
        var a = A("a");
        var folder = F("x", "y");
        var state = WithPinned(a, folder);

        Assert.False(state.DropAtEnd(DragSource.FromGrid(Guid.NewGuid())).Applied);
        Assert.False(state.DropAtEnd(DragSource.FromFolder(folder.Key, "nope")).Applied);
        Assert.False(state.DropAtEnd(DragSource.FromFolder(a.Key, "a")).Applied);

        Assert.Equal("a Folder[x,y]", Layout(state));
    }

    [Fact]
    public void AfterEveryDrop_TheInvariantsHold()
    {
        // A long random walk of drops: no folder under 2 apps, no duplicates, unique keys.
        var random = new Random(42);
        var state = WithPinned(Enumerable.Range(0, 10).Select(i => (PinnedEntry)A("app" + i)).ToArray());
        for (var step = 0; step < 2000; step++)
        {
            var pinned = state.Pinned;
            var target = pinned[random.Next(pinned.Count)];
            var sourceEntry = pinned[random.Next(pinned.Count)];
            var source = sourceEntry is PinnedFolder f && random.Next(2) == 0
                ? DragSource.FromFolder(f.Key, f.Items[random.Next(f.Items.Count)])
                : DragSource.FromGrid(sourceEntry.Key);
            state.Drop(source, target.Key, (DropPosition)random.Next(3));

            var apps = state.Pinned.SelectMany(e => e is PinnedFolder folder ? folder.Items : [((PinnedApp)e).AppId]).ToList();
            Assert.Equal(10, apps.Count);
            Assert.Equal(10, apps.Distinct(StringComparer.OrdinalIgnoreCase).Count());
            Assert.All(state.Pinned.OfType<PinnedFolder>(), folder => Assert.True(folder.Items.Count >= 2));
            Assert.Equal(state.Pinned.Count, state.Pinned.Select(e => e.Key).Distinct().Count());
        }
    }
}
