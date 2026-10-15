using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.State;

/// <summary>Random walks mixing every pinned operation; the cleanup invariants must hold after each step.</summary>
public sealed class InvariantTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void MixedRandomWalk_KeepsTheInvariants(int seed)
    {
        var random = new Random(seed);
        var clock = new FakeClock(new DateTimeOffset(2026, 10, 12, 9, 0, 0, TimeSpan.Zero));
        var appIds = Enumerable.Range(0, 12).Select(i => "app" + i).ToArray();
        var installed = appIds.ToHashSet(StringComparer.OrdinalIgnoreCase);
        var state = new StartState();

        for (var step = 0; step < 3000; step++)
        {
            var pinned = state.Pinned;
            var anyId = appIds[random.Next(appIds.Length)];
            switch (random.Next(10))
            {
                case 0 or 1:
                    state.Pin(random.Next(2) == 0 ? anyId : anyId.ToUpperInvariant());
                    break;
                case 2:
                    state.Unpin(anyId);
                    break;
                case 3 when pinned.OfType<PinnedFolder>().FirstOrDefault() is { } folder && random.Next(4) == 0:
                    state.UnpinFolder(folder.Key);
                    break;
                case 3 when pinned.OfType<PinnedFolder>().FirstOrDefault() is { } folder && random.Next(3) == 0:
                    state.UngroupFolder(folder.Key);
                    break;
                case 3 when pinned.Count > 0:
                    var entry = pinned[random.Next(pinned.Count)];
                    state.DropAtEnd(entry is PinnedFolder g && random.Next(2) == 0
                        ? DragSource.FromFolder(g.Key, g.Items[random.Next(g.Items.Count)])
                        : DragSource.FromGrid(entry.Key));
                    break;
                case 4:
                    // Uninstall or reinstall an app, then reconcile (complete or not) after some time.
                    if (!installed.Remove(anyId))
                        installed.Add(anyId);
                    clock.Advance(TimeSpan.FromHours(random.Next(30)));
                    state.Reconcile(new AppInventory(installed.Select(id => App(id)), isComplete: random.Next(3) > 0), clock);
                    break;
                default:
                    if (pinned.Count == 0)
                        break;
                    var target = pinned[random.Next(pinned.Count)];
                    var sourceEntry = pinned[random.Next(pinned.Count)];
                    var source = sourceEntry is PinnedFolder f && random.Next(2) == 0
                        ? DragSource.FromFolder(f.Key, f.Items[random.Next(f.Items.Count)])
                        : DragSource.FromGrid(sourceEntry.Key);
                    state.Drop(source, target.Key, (DropPosition)random.Next(3));
                    break;
            }

            AssertInvariants(state);
        }
    }

    private static void AssertInvariants(StartState state)
    {
        var apps = state.Pinned.SelectMany(e => e is PinnedFolder folder ? folder.Items : [((PinnedApp)e).AppId]).ToList();
        Assert.Equal(apps.Count, apps.Distinct(StringComparer.OrdinalIgnoreCase).Count());
        Assert.All(state.Pinned.OfType<PinnedFolder>(), folder => Assert.True(folder.Items.Count >= 2));
        Assert.Equal(state.Pinned.Count, state.Pinned.Select(e => e.Key).Distinct().Count());
        Assert.DoesNotContain(state.Pinned, e => e.Key == Guid.Empty);
        // Pinned implies dismissed from Newly installed.
        Assert.All(apps, id => Assert.Contains(id, state.DismissedNew));
    }
}
