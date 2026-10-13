using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

/// <summary>Handoff README, "Rename popup" and "Recommended defaults" (1–64 characters), plus the launched set.</summary>
public sealed class RenameTests
{
    [Fact]
    public void RenameApp_SavesTheTrimmedName_AndDisplayNameUsesIt()
    {
        var state = new StartState();
        var app = App("id", "Original");

        Assert.Equal(RenameResult.Changed, state.RenameApp("id", "Original", "  Inbox  "));

        Assert.Equal("Inbox", state.Renames["id"]);
        Assert.Equal("Inbox", state.DisplayName(app));
        Assert.Equal("Inbox", state.DisplayName("ID", "Original"));
        Assert.True(state.HasRename("Id"));
    }

    [Fact]
    public void DisplayName_WithoutRename_IsTheOriginalName()
    {
        var state = new StartState();

        Assert.Equal("Original", state.DisplayName(App("id", "Original")));
        Assert.False(state.HasRename("id"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("Original")]
    [InlineData("  Original ")]
    public void RenameApp_EmptyOrOriginal_ClearsTheCustomName(string text)
    {
        var state = new StartState();
        state.RenameApp("id", "Original", "Inbox");

        Assert.Equal(RenameResult.Changed, state.RenameApp("id", "Original", text));

        Assert.False(state.HasRename("id"));
        Assert.Equal("Original", state.DisplayName(App("id", "Original")));
    }

    [Fact]
    public void RenameApp_EmptyOrOriginal_WithoutACustomName_IsUnchanged()
    {
        var state = new StartState();

        Assert.Equal(RenameResult.Unchanged, state.RenameApp("id", "Original", ""));
        Assert.Equal(RenameResult.Unchanged, state.RenameApp("id", "Original", "Original"));
        Assert.Empty(state.Renames);
    }

    [Fact]
    public void RenameApp_OriginalComparisonIsExact()
    {
        // Only the same name clears it; a different case is a real rename (prototype: ===).
        var state = new StartState();

        Assert.Equal(RenameResult.Changed, state.RenameApp("id", "Original", "original"));
        Assert.Equal("original", state.Renames["id"]);
    }

    [Fact]
    public void RenameApp_SameAsCurrentRename_IsUnchanged()
    {
        var state = new StartState();
        state.RenameApp("id", "Original", "Inbox");

        Assert.Equal(RenameResult.Unchanged, state.RenameApp("ID", "Original", " Inbox"));
    }

    [Fact]
    public void RenameApp_LengthLimit_Is64CodePointsAfterTrimming()
    {
        var state = new StartState();

        Assert.Equal(RenameResult.Changed, state.RenameApp("a", "A", "  " + new string('x', 64) + "  "));
        Assert.Equal(RenameResult.TooLong, state.RenameApp("b", "B", new string('x', 65)));
        // 64 emoji = 128 UTF-16 chars but 64 code points.
        Assert.Equal(RenameResult.Changed, state.RenameApp("c", "C", string.Concat(Enumerable.Repeat("😀", 64))));
        Assert.Equal(RenameResult.TooLong, state.RenameApp("d", "D", string.Concat(Enumerable.Repeat("😀", 65))));

        Assert.Equal(["a", "c"], state.Renames.Keys.Order());
    }

    [Fact]
    public void RenameApp_TooLong_KeepsTheExistingRename()
    {
        var state = new StartState();
        state.RenameApp("id", "Original", "Inbox");

        Assert.Equal(RenameResult.TooLong, state.RenameApp("id", "Original", new string('x', 65)));

        Assert.Equal("Inbox", state.Renames["id"]);
    }

    [Fact]
    public void ResetRename_RemovesTheCustomName()
    {
        var state = new StartState();
        state.RenameApp("id", "Original", "Inbox");

        Assert.True(state.ResetRename("ID"));
        Assert.False(state.ResetRename("id"));
        Assert.Empty(state.Renames);
    }

    [Fact]
    public void RenameFolder_SavesTheTrimmedName()
    {
        var folder = F("a", "b");
        var state = WithPinned(folder);

        Assert.Equal(RenameResult.Changed, state.RenameFolder(folder.Key, "  Work "));

        Assert.Equal("Work[a,b]", Layout(state));
        Assert.Equal(folder.Key, state.Pinned[0].Key);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void RenameFolder_Empty_KeepsTheOldName(string text)
    {
        var folder = NamedFolder("Work", "a", "b");
        var state = WithPinned(folder);

        Assert.Equal(RenameResult.Unchanged, state.RenameFolder(folder.Key, text));

        Assert.Equal("Work[a,b]", Layout(state));
    }

    [Fact]
    public void RenameFolder_SameName_IsUnchanged()
    {
        var folder = NamedFolder("Work", "a", "b");
        var state = WithPinned(folder);

        Assert.Equal(RenameResult.Unchanged, state.RenameFolder(folder.Key, " Work "));
    }

    [Fact]
    public void RenameFolder_TooLong_IsRejected()
    {
        var folder = NamedFolder("Work", "a", "b");
        var state = WithPinned(folder);

        Assert.Equal(RenameResult.Changed, state.RenameFolder(folder.Key, new string('y', 64)));
        Assert.Equal(RenameResult.TooLong, state.RenameFolder(folder.Key, new string('x', 65)));

        Assert.Equal(new string('y', 64), ((PinnedFolder)state.Pinned[0]).Name);
    }

    [Fact]
    public void RenameFolder_UnknownKeyOrAnApp_IsNotFound()
    {
        var app = A("x");
        var state = WithPinned(app);

        Assert.Equal(RenameResult.NotFound, state.RenameFolder(app.Key, "Work"));
        Assert.Equal(RenameResult.NotFound, state.RenameFolder(Guid.NewGuid(), "Work"));
    }

    [Fact]
    public void FolderRename_DoesNotAffectAppRenames()
    {
        var folder = F("a", "b");
        var state = WithPinned(folder);

        state.RenameFolder(folder.Key, "Work");

        Assert.Empty(state.Renames);
    }

    [Fact]
    public void Constructor_DropsInvalidRenames_AndTrimsValidOnes()
    {
        var state = new StartState(null, renames:
        [
            new("a", " Inbox "),
            new("b", "  "),
            new("c", new string('x', 65)),
            new(" ", "Blank id"),
            new("A", "Duplicate"),
        ]);

        Assert.Equal("Inbox", Assert.Single(state.Renames).Value);
    }

    [Fact]
    public void MarkLaunched_IsASet_CaseInsensitive()
    {
        var state = new StartState();

        Assert.True(state.MarkLaunched("App"));
        Assert.False(state.MarkLaunched("app"));
        Assert.True(state.IsLaunched("APP"));
        Assert.Single(state.Launched);
    }
}
