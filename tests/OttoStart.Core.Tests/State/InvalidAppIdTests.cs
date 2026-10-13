using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

/// <summary>appIds and names with an unpaired surrogate can't be saved losslessly, so they are rejected.</summary>
public sealed class InvalidAppIdTests
{
    private const string LoneHigh = @"c:\app" + "\uD800" + ".exe";
    private const string LoneLow = @"c:\app" + "\uDC00" + ".exe";
    private const string Emoji = @"c:\app😀.exe";

    private readonly FakeClock _clock = new(new DateTimeOffset(2026, 10, 12, 9, 0, 0, TimeSpan.Zero));

    /// <summary>
    /// Built in code: attribute arguments are stored as UTF-8 in metadata, which would turn a lone
    /// surrogate into U+FFFD before the test sees it.
    /// </summary>
    private static readonly string[] InvalidIds = [LoneHigh, LoneLow, "\uD800", "a\uDC00\uD800b"];

    [Theory]
    [InlineData(0)]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void InvalidAppIds_AreIgnoredEverywhere(int index)
    {
        var appId = InvalidIds[index];
        var state = new StartState();

        Assert.False(state.Pin(appId));
        Assert.Equal(RenameResult.Invalid, state.RenameApp(appId, "App", "Name"));
        Assert.False(state.MarkLaunched(appId));
        state.Reconcile(new AppInventory([App(appId), App("ok")], isComplete: true), _clock);

        Assert.Empty(state.Pinned);
        Assert.Empty(state.Renames);
        Assert.Empty(state.Launched);
        Assert.Equal(["ok"], state.FirstSeen.Keys);
        Assert.Empty(state.MissingSince);
    }

    [Fact]
    public void InvalidAppIds_AreDroppedWhenConstructed()
    {
        var state = new StartState([A(LoneHigh), F("a", LoneLow, "b")], renames: [new(LoneHigh, "x")],
            launched: [LoneLow], firstSeen: [new(LoneHigh, _clock.Now)], dismissedNew: [LoneHigh]);

        Assert.Equal("Folder[a,b]", Layout(state));
        Assert.Empty(state.Renames);
        Assert.Empty(state.Launched);
        Assert.Empty(state.FirstSeen);
        Assert.Equal(["a", "b"], state.DismissedNew.Order());
    }

    [Fact]
    public void NamesWithAnUnpairedSurrogate_AreInvalid()
    {
        var folder = F("a", "b");
        var state = WithPinned(folder);

        Assert.Equal(RenameResult.Invalid, state.RenameApp("a", "A", "bad\uD800"));
        Assert.Equal(RenameResult.Invalid, state.RenameFolder(folder.Key, "bad\uDC00"));
        Assert.Empty(state.Renames);
        Assert.Equal("Folder[a,b]", Layout(state));
    }

    [Fact]
    public void SurrogatePairs_AreFine()
    {
        var state = new StartState();

        Assert.True(state.Pin(Emoji));
        Assert.Equal(RenameResult.Changed, state.RenameApp(Emoji, "App", "😀 app"));
        Assert.True(state.MarkLaunched(Emoji));
    }
}
