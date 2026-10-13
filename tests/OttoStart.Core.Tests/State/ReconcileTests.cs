using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

/// <summary>DECISIONS "first-seen date" and "Uninstall cleanup only after a 24-hour grace period".</summary>
public sealed class ReconcileTests
{
    private static readonly DateTimeOffset T0 = new(2026, 10, 12, 9, 0, 0, TimeSpan.Zero);

    private readonly FakeClock _clock = new(T0);

    /// <summary>State with "gone" pinned in a folder, renamed, launched, and first seen.</summary>
    private StartState KnownApps()
    {
        var state = WithPinned(A("keep"), F("gone", "other"));
        state.RenameApp("gone", "Gone", "My app");
        state.MarkLaunched("gone");
        state.Reconcile(Scan("keep", "gone", "other"), _clock);
        return state;
    }

    private static void AssertFullyKept(StartState state, string appId)
    {
        Assert.True(state.IsPinned(appId));
        Assert.Contains(appId, state.DismissedNew);
        Assert.True(state.HasRename(appId));
        Assert.True(state.IsLaunched(appId));
        Assert.True(state.FirstSeen.ContainsKey(appId));
    }

    // ---- firstSeen ----

    [Fact]
    public void FirstSeen_IsTheInstallDate_WhenItIsInThePast()
    {
        var state = new StartState();
        var installed = T0.AddDays(-2);

        Assert.True(state.Reconcile(new AppInventory([App("a", installed: installed)], isComplete: true), _clock).Changed);

        Assert.Equal(installed, state.FirstSeen["a"]);
    }

    [Fact]
    public void FirstSeen_IsNow_WhenTheInstallDateIsInTheFuture()
    {
        var state = new StartState();

        state.Reconcile(new AppInventory([App("a", installed: T0.AddDays(3))], isComplete: true), _clock);

        Assert.Equal(T0, state.FirstSeen["a"]);
        Assert.Equal(TimeSpan.Zero, state.FirstSeen["a"].Offset);
    }

    [Fact]
    public void FirstSeen_NeverChangesAfterwards()
    {
        // An update re-creates the shortcut (or bumps Package.InstalledDate): still not new.
        var state = new StartState();
        state.Reconcile(new AppInventory([App("a", installed: T0.AddDays(-30))], isComplete: true), _clock);
        _clock.Advance(TimeSpan.FromDays(10));

        var result = state.Reconcile(new AppInventory([App("A", installed: _clock.Now)], isComplete: true), _clock);

        Assert.False(result.Changed);
        Assert.Equal(T0.AddDays(-30), state.FirstSeen["a"]);
        Assert.Single(state.FirstSeen);
    }

    [Fact]
    public void FirstSeen_IsAlsoSetFromAnIncompleteScan()
    {
        var state = new StartState();

        state.Reconcile(Incomplete("a"), _clock);

        Assert.True(state.FirstSeen.ContainsKey("a"));
    }

    [Fact]
    public void Reconcile_WithNothingNew_ReportsNoChange()
    {
        var state = new StartState();
        state.Reconcile(Scan("a", "b"), _clock);
        _clock.Advance(TimeSpan.FromHours(1));

        var result = state.Reconcile(Scan("a", "b"), _clock);

        Assert.False(result.Changed);
        Assert.Empty(result.Purged);
    }

    // ---- missingSince and purge ----

    [Fact]
    public void CompleteScanWithoutTheApp_MarksItMissing_AndKeepsItsState()
    {
        var state = KnownApps();
        _clock.Advance(TimeSpan.FromMinutes(5));

        var result = state.Reconcile(Scan("keep", "other"), _clock);

        Assert.True(result.Changed);
        Assert.Empty(result.Purged);
        Assert.Equal(_clock.Now, state.MissingSince["gone"]);
        AssertFullyKept(state, "gone");
    }

    [Fact]
    public void MissingFor24Hours_PurgesAllOfItsState_AndCleansUpFolders()
    {
        var state = KnownApps();
        state.Reconcile(Scan("keep", "other"), _clock);
        _clock.Advance(TimeSpan.FromHours(24));

        var result = state.Reconcile(Scan("keep", "other"), _clock);

        Assert.True(result.Changed);
        Assert.Equal(["gone"], result.Purged);
        Assert.False(state.IsPinned("gone"));
        Assert.False(state.HasRename("gone"));
        Assert.False(state.IsLaunched("gone"));
        Assert.DoesNotContain("gone", state.DismissedNew);
        Assert.False(state.FirstSeen.ContainsKey("gone"));
        Assert.False(state.MissingSince.ContainsKey("gone"));
        // The folder [gone, other] was left with one app and turned into it.
        Assert.Equal("keep other", Layout(state));
    }

    [Fact]
    public void MissingForJustUnder24Hours_IsKept()
    {
        var state = KnownApps();
        state.Reconcile(Scan("keep", "other"), _clock);
        _clock.Advance(TimeSpan.FromHours(24) - TimeSpan.FromSeconds(1));

        var result = state.Reconcile(Scan("keep", "other"), _clock);

        Assert.False(result.Changed);
        Assert.Empty(result.Purged);
        AssertFullyKept(state, "gone");
    }

    [Fact]
    public void IncompleteScans_NeverStartTheGracePeriod()
    {
        var state = KnownApps();
        for (var i = 0; i < 5; i++)
        {
            _clock.Advance(TimeSpan.FromDays(1));
            Assert.Empty(state.Reconcile(Incomplete("keep", "other"), _clock).Purged);
        }

        Assert.Empty(state.MissingSince);
        AssertFullyKept(state, "gone");

        // The first complete scan starts it; the purge is 24 hours after that.
        var started = _clock.Now;
        state.Reconcile(Scan("keep", "other"), _clock);
        Assert.Equal(started, state.MissingSince["gone"]);
        _clock.Advance(TimeSpan.FromHours(23));
        Assert.Empty(state.Reconcile(Scan("keep", "other"), _clock).Purged);
        _clock.Advance(TimeSpan.FromHours(1));
        Assert.Equal(["gone"], state.Reconcile(Scan("keep", "other"), _clock).Purged);
    }

    [Fact]
    public void IncompleteScans_NeverPurge_EvenAfterTheGracePeriod()
    {
        var state = KnownApps();
        state.Reconcile(Scan("keep", "other"), _clock);
        _clock.Advance(TimeSpan.FromDays(3));

        var result = state.Reconcile(Incomplete("keep", "other"), _clock);

        Assert.False(result.Changed);
        Assert.Empty(result.Purged);
        Assert.Equal(T0, state.MissingSince["gone"]);
        AssertFullyKept(state, "gone");

        // The next complete scan purges it (missing since T0).
        Assert.Equal(["gone"], state.Reconcile(Scan("keep", "other"), _clock).Purged);
    }

    [Fact]
    public void Reappearing_ClearsMissingSince_AndRestartsTheClock()
    {
        var state = KnownApps();
        state.Reconcile(Scan("keep", "other"), _clock);
        _clock.Advance(TimeSpan.FromHours(20));

        Assert.True(state.Reconcile(Scan("keep", "GONE", "other"), _clock).Changed);
        Assert.Empty(state.MissingSince);

        // Missing again: a fresh 24 hours from now.
        _clock.Advance(TimeSpan.FromHours(1));
        var again = _clock.Now;
        state.Reconcile(Scan("keep", "other"), _clock);
        _clock.Advance(TimeSpan.FromHours(23));
        Assert.Empty(state.Reconcile(Scan("keep", "other"), _clock).Purged);
        Assert.Equal(again, state.MissingSince["gone"]);
        AssertFullyKept(state, "gone");
    }

    [Fact]
    public void ReappearingInAnIncompleteScan_AlsoClearsMissingSince()
    {
        // What an incomplete scan did find is really there.
        var state = KnownApps();
        state.Reconcile(Scan("keep", "other"), _clock);

        state.Reconcile(Incomplete("gone"), _clock);

        Assert.Empty(state.MissingSince);
    }

    [Fact]
    public void AfterAPurge_AReinstallCountsAsNewAgain()
    {
        var state = KnownApps();
        state.Reconcile(Scan("keep", "other"), _clock);
        _clock.Advance(TimeSpan.FromDays(2));
        state.Reconcile(Scan("keep", "other"), _clock);

        state.Reconcile(new AppInventory([App("keep"), App("other"), App("gone", installed: _clock.Now)], isComplete: true), _clock);

        Assert.Equal(_clock.Now, state.FirstSeen["gone"]);
        Assert.True(state.IsNew(App("gone", installed: _clock.Now), _clock));
    }

    [Fact]
    public void AppIdsKnownOnlyFromRenamesOrPins_AreAlsoPurged()
    {
        // e.g. a hand-written state.json: the app was never seen by this install.
        var state = new StartState([A("pinned"), F("x", "y")], renames: [new("renamed", "Name")], launched: ["launched"],
            dismissedNew: ["dismissed"]);
        state.Reconcile(Scan("x"), _clock);
        _clock.Advance(TimeSpan.FromHours(24));

        var result = state.Reconcile(Scan("x"), _clock);

        Assert.Equal(["dismissed", "launched", "pinned", "renamed", "y"], result.Purged.Order());
        Assert.Equal(["x"], state.DismissedNew);
        Assert.Equal("x", Layout(state));
        Assert.Empty(state.Renames);
        Assert.Empty(state.Launched);
        Assert.Equal(["x"], state.FirstSeen.Keys);
    }

    [Fact]
    public void Matching_IsCaseInsensitive()
    {
        var state = KnownApps();

        var result = state.Reconcile(Scan("KEEP", "Gone", "OTHER"), _clock);

        Assert.False(result.Changed);
        Assert.Empty(state.MissingSince);
    }

    [Fact]
    public void EmptyCompleteScan_StartsTheClockForEverything_ButPurgesNothingYet()
    {
        var state = KnownApps();

        var result = state.Reconcile(new AppInventory([], isComplete: true), _clock);

        Assert.Empty(result.Purged);
        Assert.Equal(3, state.MissingSince.Count);
        Assert.Equal("keep Folder[gone,other]", Layout(state));
    }

    [Fact]
    public void NotScanned_NeverStartsTheGracePeriod()
    {
        var state = KnownApps();

        var result = state.Reconcile(AppInventory.NotScanned, _clock);

        Assert.False(result.Changed);
        Assert.Empty(state.MissingSince);
    }

    [Fact]
    public void ClockMovingBackwards_AfterMissingSince_OnlyDelaysThePurge()
    {
        var state = KnownApps();
        state.Reconcile(Scan("keep", "other"), _clock);
        Assert.Equal(T0, state.MissingSince["gone"]);

        // The clock is set back two days: the age is negative, so nothing is purged or re-marked.
        _clock.Now = T0.AddDays(-2);
        var result = state.Reconcile(Scan("keep", "other"), _clock);
        Assert.False(result.Changed);
        Assert.Equal(T0, state.MissingSince["gone"]);
        AssertFullyKept(state, "gone");

        _clock.Now = T0.AddHours(23);
        Assert.Empty(state.Reconcile(Scan("keep", "other"), _clock).Purged);
        _clock.Now = T0.AddHours(24);
        Assert.Equal(["gone"], state.Reconcile(Scan("keep", "other"), _clock).Purged);
    }

    // ---- Missing apps are hidden from the UI ----

    [Fact]
    public void VisiblePinned_HidesAppsNotInTheInventory_StateIsKept()
    {
        var folder = F("a", "b", "c");
        var state = WithPinned(A("x"), folder, A("y"), F("p", "q"));

        var visible = state.VisiblePinned(Scan("x", "a", "c"));

        Assert.Equal("x Folder[a,c]", Layout(visible));
        Assert.Equal(folder.Key, visible[1].Key);
        Assert.Equal("x Folder[a,b,c] y Folder[p,q]", Layout(state));
    }

    [Fact]
    public void VisiblePinned_FolderWithOneVisibleApp_StaysAFolder()
    {
        var folder = F("a", "b");
        var state = WithPinned(folder);

        var visible = state.VisiblePinned(Scan("B"));

        var shown = Assert.IsType<PinnedFolder>(Assert.Single(visible));
        Assert.Equal(folder.Key, shown.Key);
        Assert.Equal(["b"], shown.Items);
    }

    [Fact]
    public void VisiblePinned_WithEverythingPresent_IsThePinnedList()
    {
        var state = WithPinned(A("x"), F("a", "b"));

        Assert.Equal(state.Pinned, state.VisiblePinned(Scan("a", "b", "x")));
    }
}
