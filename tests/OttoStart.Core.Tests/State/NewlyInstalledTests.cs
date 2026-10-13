using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

/// <summary>Handoff README "Newly installed", with DECISIONS "first-seen date".</summary>
public sealed class NewlyInstalledTests
{
    /// <summary>A zone 10 hours ahead of UTC, no DST, so local and UTC calendar days differ.</summary>
    private static readonly TimeZoneInfo PlusTen =
        TimeZoneInfo.CreateCustomTimeZone("Test+10", TimeSpan.FromHours(10), "Test+10", "Test+10");

    /// <summary>Local time in <see cref="PlusTen"/>.</summary>
    private static DateTimeOffset Local(int month, int day, int hour, int minute = 0) =>
        new(2026, month, day, hour, minute, 0, TimeSpan.FromHours(10));

    private static (StartState State, AppInventory Inventory) Seen(params (string Id, DateTimeOffset Installed)[] apps)
    {
        var inventory = new AppInventory(apps.Select(a => App(a.Id, installed: a.Installed)), isComplete: true);
        var state = new StartState();
        state.Reconcile(inventory, new FakeClock(Local(10, 12, 12)));
        return (state, inventory);
    }

    [Theory]
    [InlineData(0, "Installed today")]
    [InlineData(1, "Installed yesterday")]
    [InlineData(2, "Installed 2 days ago")]
    [InlineData(3, "Installed 3 days ago")]
    [InlineData(10, "Installed 10 days ago")]
    public void InstalledText(int days, string expected) => Assert.Equal(expected, StartState.InstalledText(days));

    [Fact]
    public void DaysAgo_CountsLocalCalendarDays_NotHours()
    {
        var clock = new FakeClock(Local(10, 12, 0, 10), PlusTen);

        // 40 minutes ago, but yesterday's date.
        Assert.Equal(1, StartState.DaysAgo(Local(10, 11, 23, 30), clock));
        // 23 hours ago, same date.
        clock.Now = Local(10, 12, 23, 50);
        Assert.Equal(0, StartState.DaysAgo(Local(10, 12, 0, 50), clock));
        // 47 hours ago is yesterday's date; 49 hours ago is two dates back.
        Assert.Equal(1, StartState.DaysAgo(Local(10, 11, 0, 50), clock));
        Assert.Equal(2, StartState.DaysAgo(Local(10, 10, 22, 50), clock));
    }

    [Fact]
    public void DaysAgo_UsesTheClocksTimeZone_NotUtc()
    {
        // 2026-10-11 15:00 UTC = 10-12 01:00 local; now 10-12 13:00 UTC = 10-12 23:00 local.
        var firstSeen = new DateTimeOffset(2026, 10, 11, 15, 0, 0, TimeSpan.Zero);
        var now = new DateTimeOffset(2026, 10, 12, 13, 0, 0, TimeSpan.Zero);

        Assert.Equal(0, StartState.DaysAgo(firstSeen, new FakeClock(now, PlusTen)));
        Assert.Equal(1, StartState.DaysAgo(firstSeen, new FakeClock(now, TimeZoneInfo.Utc)));
    }

    [Fact]
    public void DaysAgo_AcrossADaylightSavingChange()
    {
        // Europe leaves DST on 2026-10-25: that local day has 25 hours.
        var berlin = TimeZoneInfo.FindSystemTimeZoneById("W. Europe Standard Time");
        var firstSeen = new DateTimeOffset(2026, 10, 24, 23, 30, 0, TimeSpan.FromHours(2));
        var clock = new FakeClock(new DateTimeOffset(2026, 10, 25, 23, 30, 0, TimeSpan.FromHours(1)), berlin);

        Assert.Equal(1, StartState.DaysAgo(firstSeen, clock));
    }

    [Fact]
    public void DaysAgo_IsNeverNegative()
    {
        // The clock went back after firstSeen was stored.
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);

        Assert.Equal(0, StartState.DaysAgo(Local(10, 14, 12), clock));
    }

    [Fact]
    public void NewForFourLocalDays_Today_To_ThreeDaysAgo()
    {
        var (state, inventory) = Seen(("d0", Local(10, 12, 8)), ("d3", Local(10, 9, 0, 1)), ("d4", Local(10, 8, 23, 59)));
        var clock = new FakeClock(Local(10, 12, 23), PlusTen);

        var list = state.NewlyInstalled(inventory, clock);

        Assert.Equal(["d0", "d3"], list.Select(n => n.App.AppId));
        Assert.Equal(["Installed today", "Installed 3 days ago"], list.Select(n => n.DateText));
        Assert.Equal([0, 3], list.Select(n => n.DaysAgo));
        Assert.False(state.IsNew(inventory.Find("d4")!, clock));
    }

    [Fact]
    public void LeavesTheSection_WhenTheFourthLocalDayStarts()
    {
        var (state, inventory) = Seen(("a", Local(10, 12, 23, 59)));
        var clock = new FakeClock(Local(10, 15, 23, 59), PlusTen);
        var app = inventory.Find("a")!;

        Assert.True(state.IsNew(app, clock));
        clock.Advance(TimeSpan.FromMinutes(1));
        Assert.False(state.IsNew(app, clock));
    }

    [Fact]
    public void NewestFirst_ThenByDisplayName()
    {
        var (state, inventory) = Seen(("old", Local(10, 10, 9)), ("new", Local(10, 12, 9)), ("mid", Local(10, 11, 9)),
            ("b", Local(10, 11, 7)), ("a", Local(10, 11, 7)));
        state.RenameApp("b", "b", "0 first");

        var list = state.NewlyInstalled(inventory, new FakeClock(Local(10, 12, 12), PlusTen));

        Assert.Equal(["new", "mid", "b", "a", "old"], list.Select(n => n.App.AppId));
        Assert.Equal(["Installed today", "Installed yesterday", "Installed yesterday", "Installed yesterday", "Installed 2 days ago"],
            list.Select(n => n.DateText));
    }

    [Fact]
    public void Launched_IsNotNew()
    {
        var (state, inventory) = Seen(("a", Local(10, 12, 8)), ("b", Local(10, 12, 8)));
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);

        state.MarkLaunched("A");

        Assert.Equal(["b"], state.NewlyInstalled(inventory, clock).Select(n => n.App.AppId));
    }

    [Fact]
    public void Pinned_AtTopLevelOrInAFolder_IsNotNew()
    {
        var (state, inventory) = Seen(("a", Local(10, 12, 8)), ("b", Local(10, 12, 8)), ("c", Local(10, 12, 8)), ("x", Local(10, 12, 8)));
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);
        state.Pin("a");
        state.Pin("b");
        state.Pin("old");
        state.Drop(DragSource.FromGrid(state.Pinned[2].Key), state.Pinned[1].Key, DropPosition.Merge);

        Assert.Equal("a Folder[b,old]", Layout(state));
        Assert.Equal(["c", "x"], state.NewlyInstalled(inventory, clock).Select(n => n.App.AppId));
    }

    [Fact]
    public void PinThenUnpin_StaysOutOfNewlyInstalled()
    {
        // DECISIONS "Step 4 product details": pinning removes an app from Newly installed for good.
        var (state, inventory) = Seen(("a", Local(10, 12, 8)), ("b", Local(10, 12, 8)));
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);
        state.Pin("A");
        Assert.Equal(["b"], state.NewlyInstalled(inventory, clock).Select(n => n.App.AppId));

        state.Unpin("a");

        Assert.Equal(["b"], state.NewlyInstalled(inventory, clock).Select(n => n.App.AppId));
        Assert.False(state.IsNew(inventory.Find("a")!, clock));
        Assert.Contains("a", state.DismissedNew);
    }

    [Fact]
    public void PinThenUnpin_ViaAFolder_StaysOutOfNewlyInstalled()
    {
        var (state, inventory) = Seen(("a", Local(10, 12, 8)), ("b", Local(10, 12, 8)), ("c", Local(10, 12, 8)));
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);
        state.Pin("a");
        state.Pin("b");
        state.Drop(DragSource.FromGrid(state.Pinned[1].Key), state.Pinned[0].Key, DropPosition.Merge);
        var folder = (PinnedFolder)state.Pinned[0];

        state.UnpinFolder(folder.Key);

        Assert.Empty(state.Pinned);
        Assert.Equal(["c"], state.NewlyInstalled(inventory, clock).Select(n => n.App.AppId));
    }

    [Fact]
    public void PinningAnAlreadyPinnedApp_ChangesNothing()
    {
        var state = new StartState();
        state.Pin("a");

        Assert.False(state.Pin("a"));
        Assert.Single(state.DismissedNew);
    }

    [Fact]
    public void AppsPinnedInALoadedState_CountAsDismissed()
    {
        // A hand-written or older state.json has pins but no dismissedNew list.
        var state = new StartState([A("a"), F("b", "c")], dismissedNew: ["d", " "]);
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);

        Assert.Equal(["a", "b", "c", "d"], state.DismissedNew.Order());
        state.Unpin("b");
        Assert.False(state.IsNew(App("b", installed: Local(10, 12, 8)), clock));
    }

    [Fact]
    public void UsesFirstSeen_NotTheCurrentInstallDate()
    {
        var (state, _) = Seen(("a", Local(9, 1, 8)));
        var updated = new AppInventory([App("a", installed: Local(10, 12, 9))], isComplete: true);
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);

        state.Reconcile(updated, clock);

        Assert.Empty(state.NewlyInstalled(updated, clock));
    }

    [Fact]
    public void WithoutFirstSeen_FallsBackToTheInstallDate()
    {
        var state = new StartState();
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);

        Assert.True(state.IsNew(App("a", installed: Local(10, 11, 8)), clock));
        Assert.False(state.IsNew(App("b", installed: Local(10, 1, 8)), clock));
    }

    [Fact]
    public void AppsMissingFromTheInventory_AreNotListed()
    {
        var (state, _) = Seen(("a", Local(10, 12, 8)), ("b", Local(10, 12, 8)));
        var clock = new FakeClock(Local(10, 12, 12), PlusTen);

        Assert.Equal(["b"], state.NewlyInstalled(Scan("b"), clock).Select(n => n.App.AppId));
    }
}
