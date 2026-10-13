using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

public sealed class PinnedTests
{
    [Fact]
    public void NewState_IsEmpty()
    {
        var state = new StartState();

        Assert.Empty(state.Pinned);
        Assert.Empty(state.Renames);
        Assert.Empty(state.Launched);
        Assert.Empty(state.FirstSeen);
        Assert.Empty(state.MissingSince);
    }

    [Fact]
    public void Pin_AppendsToTheEnd_WithANewKey()
    {
        var state = WithPinned(A("a"), F("b", "c"));

        Assert.True(state.Pin("d"));

        Assert.Equal("a Folder[b,c] d", Layout(state));
        var added = Assert.IsType<PinnedApp>(state.Pinned[^1]);
        Assert.NotEqual(Guid.Empty, added.Key);
        Assert.Equal(3, state.Pinned.Select(e => e.Key).Distinct().Count());
    }

    [Theory]
    [InlineData("a")]
    [InlineData("A")]
    [InlineData("c")]
    [InlineData("C")]
    public void Pin_AlreadyPinnedAnywhere_IsANoOp(string appId)
    {
        var state = WithPinned(A("a"), F("b", "c"));

        Assert.False(state.Pin(appId));

        Assert.Equal("a Folder[b,c]", Layout(state));
    }

    [Fact]
    public void Pin_BlankAppId_IsRejected()
    {
        var state = new StartState();

        Assert.False(state.Pin(" "));
        Assert.Empty(state.Pinned);
    }

    [Fact]
    public void IsPinned_CoversTopLevelAndFolders_CaseInsensitive()
    {
        var state = WithPinned(A("a"), F("b", "c"));

        Assert.True(state.IsPinned("A"));
        Assert.True(state.IsPinned("B"));
        Assert.False(state.IsPinned("d"));
    }

    [Fact]
    public void Unpin_TopLevelApp()
    {
        var state = WithPinned(A("a"), A("b"), A("c"));

        Assert.True(state.Unpin("B"));

        Assert.Equal("a c", Layout(state));
    }

    [Fact]
    public void Unpin_FromAFolderOfThree_LeavesAFolderOfTwo()
    {
        var folder = F("a", "b", "c");
        var state = WithPinned(A("x"), folder);

        Assert.True(state.Unpin("b"));

        Assert.Equal("x Folder[a,c]", Layout(state));
        Assert.Equal(folder.Key, state.Pinned[1].Key);
    }

    [Fact]
    public void Unpin_FromAFolderOfTwo_TurnsTheFolderIntoTheOtherApp_InPlace()
    {
        var state = WithPinned(A("x"), F("a", "b"), A("y"));

        Assert.True(state.Unpin("a"));

        Assert.Equal("x b y", Layout(state));
        Assert.IsType<PinnedApp>(state.Pinned[1]);
    }

    [Fact]
    public void Unpin_NotPinned_ReturnsFalse()
    {
        var state = WithPinned(A("a"));

        Assert.False(state.Unpin("b"));
        Assert.Equal("a", Layout(state));
    }

    [Fact]
    public void UnpinFolder_RemovesTheFolderAndItsApps()
    {
        var folder = F("a", "b");
        var state = WithPinned(A("x"), folder, A("y"));

        Assert.True(state.UnpinFolder(folder.Key));

        Assert.Equal("x y", Layout(state));
        Assert.False(state.IsPinned("a"));
    }

    [Fact]
    public void UnpinFolder_WithAnAppKey_OrUnknownKey_DoesNothing()
    {
        var app = A("x");
        var state = WithPinned(app, F("a", "b"));

        Assert.False(state.UnpinFolder(app.Key));
        Assert.False(state.UnpinFolder(Guid.NewGuid()));
        Assert.Equal("x Folder[a,b]", Layout(state));
    }

    [Fact]
    public void FindEntry_ByKey()
    {
        var folder = F("a", "b");
        var state = WithPinned(A("x"), folder);

        Assert.Equal("Folder[a,b]", Layout([state.FindEntry(folder.Key)!]));
        Assert.Null(state.FindEntry(Guid.NewGuid()));
    }

    // ---- Cleanup of loaded/constructed state ----

    [Fact]
    public void Constructor_CleansUpFolders()
    {
        var single = F("b");
        var state = WithPinned(A("a"), single, F(), F("c", "d"));

        Assert.Equal("a b Folder[c,d]", Layout(state));
        Assert.NotEqual(single.Key, state.Pinned[1].Key);
    }

    [Fact]
    public void Constructor_DropsDuplicateAppIdsAnywhere_FirstWins()
    {
        var state = WithPinned(A("a"), A("A"), F("b", "a", "c", "B"), A("c"), F("x", "y"), A("Y"));

        Assert.Equal("a Folder[b,c] Folder[x,y]", Layout(state));
    }

    [Fact]
    public void Constructor_DuplicateInsideAFolder_CanCollapseIt()
    {
        var state = WithPinned(A("a"), F("a", "b"));

        Assert.Equal("a b", Layout(state));
    }

    [Fact]
    public void Constructor_DropsBlankAppIds()
    {
        var state = WithPinned(A(""), A(" "), F("a", " ", "b"));

        Assert.Equal("Folder[a,b]", Layout(state));
    }

    [Fact]
    public void Constructor_GivesEmptyAndRepeatedKeysNewOnes()
    {
        var key = Guid.NewGuid();
        var state = WithPinned(new PinnedApp(key, "a"), new PinnedApp(key, "b"), new PinnedApp(Guid.Empty, "c"));

        Assert.Equal(key, state.Pinned[0].Key);
        Assert.Equal(3, state.Pinned.Select(e => e.Key).Distinct().Count());
        Assert.DoesNotContain(state.Pinned, e => e.Key == Guid.Empty);
    }

    [Theory]
    [InlineData("  Work  ", "Work")]
    [InlineData("   ", "Folder")]
    [InlineData("", "Folder")]
    public void Constructor_CleansFolderNames(string name, string expected)
    {
        var state = WithPinned(NamedFolder(name, "a", "b"));

        Assert.Equal(expected, ((PinnedFolder)state.Pinned[0]).Name);
    }

    [Fact]
    public void Constructor_CutsAnOverlongFolderName()
    {
        var state = WithPinned(NamedFolder(new string('x', 80), "a", "b"));

        Assert.Equal(new string('x', 64), ((PinnedFolder)state.Pinned[0]).Name);
    }

    [Fact]
    public void Constructor_KeepsFolderItemsImmutable()
    {
        var items = new List<string> { "a", "b" };
        var state = WithPinned(new PinnedFolder(Guid.NewGuid(), "F", items));

        items.Add("c");

        Assert.Equal("F[a,b]", Layout(state));
    }
}
