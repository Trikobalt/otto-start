using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

/// <summary>DECISIONS 2026-10-14 "Ungroup a pinned folder".</summary>
public sealed class UngroupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "OttoStartTests", Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
            Directory.Delete(_dir, recursive: true);
    }

    [Fact]
    public void Ungroup_PutsTheAppsAtTheFoldersPlace_InTheFoldersOrder()
    {
        var folder = NamedFolder("Office", "c", "a", "b");
        var state = WithPinned(A("x"), folder, A("y"));

        Assert.True(state.UngroupFolder(folder.Key));

        Assert.Equal("x c a b y", Layout(state));
        Assert.All(state.Pinned, e => Assert.IsType<PinnedApp>(e));
    }

    [Theory]
    [InlineData(0, "a b x y")]
    [InlineData(2, "x y a b")]
    public void Ungroup_FirstOrLastEntry(int index, string expected)
    {
        var folder = F("a", "b");
        var entries = new List<PinnedEntry> { A("x"), A("y") };
        entries.Insert(index, folder);
        var state = WithPinned([.. entries]);

        Assert.True(state.UngroupFolder(folder.Key));

        Assert.Equal(expected, Layout(state));
    }

    [Fact]
    public void Ungroup_RemovesTheFolderAndItsName_KeepsAppRenames()
    {
        var folder = NamedFolder("Games", "a", "b");
        var state = new StartState([folder, A("x")], renames: [new("a", "Alpha")]);

        Assert.True(state.UngroupFolder(folder.Key));

        Assert.Empty(state.Pinned.OfType<PinnedFolder>());
        Assert.Null(state.FindEntry(folder.Key));
        Assert.DoesNotContain("Games", Layout(state));
        Assert.Equal("Alpha", state.DisplayName("a", "a"));
        Assert.True(state.IsPinned("a"));
        Assert.True(state.IsPinned("b"));
    }

    [Fact]
    public void Ungroup_GivesEachAppANewUniqueKey()
    {
        var folder = F("a", "b", "c");
        var x = A("x");
        var state = WithPinned(x, folder);

        state.UngroupFolder(folder.Key);

        var keys = state.Pinned.Select(e => e.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.Equal(x.Key, keys[0]);
        Assert.DoesNotContain(folder.Key, keys);
        Assert.DoesNotContain(Guid.Empty, keys);
    }

    [Fact]
    public void Ungroup_KeepsHiddenApps_AsPinned()
    {
        // "b" is missing from the scan: it comes out of the folder too and stays hidden until it returns or is purged.
        var folder = F("a", "b");
        var state = WithPinned(folder);

        state.UngroupFolder(folder.Key);

        Assert.Equal("a b", Layout(state));
        Assert.Equal("a", Layout(state.VisiblePinned(Scan("a"))));
    }

    [Fact]
    public void Ungroup_AnAppKey_OrUnknownKey_DoesNothing()
    {
        var app = A("x");
        var state = WithPinned(app, F("a", "b"));

        Assert.False(state.UngroupFolder(app.Key));
        Assert.False(state.UngroupFolder(Guid.NewGuid()));
        Assert.Equal("x Folder[a,b]", Layout(state));
    }

    [Fact]
    public void Ungroup_IsSaved()
    {
        var path = Path.Combine(_dir, "state.json");
        var store = new StateStore(path, TimeProvider.System);
        var folder = NamedFolder("Office", "a", "b");
        var state = WithPinned(A("x"), folder);
        Assert.True(store.Save(state));

        Assert.True(state.UngroupFolder(folder.Key));
        Assert.True(store.Save(state));

        var loaded = new StateStore(path, TimeProvider.System).Load();
        Assert.Equal(StateLoadStatus.Loaded, loaded.Status);
        Assert.Equal("x a b", Layout(loaded.State));
        Assert.DoesNotContain("Office", File.ReadAllText(path));
    }
}
