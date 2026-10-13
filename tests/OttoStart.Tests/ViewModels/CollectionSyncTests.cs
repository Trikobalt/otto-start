using System.Collections.ObjectModel;
using System.Collections.Specialized;
using OttoStart.ViewModels;

namespace OttoStart.Tests.ViewModels;

public class CollectionSyncTests
{
    private sealed record Item(string Name);

    private static readonly Dictionary<char, Item> All =
        "abcdefghijklmnopqrstuvwxyz".ToDictionary(c => c, c => new Item(c.ToString()));

    private static List<Item> Items(string names) => names.Select(c => All[c]).ToList();

    /// <summary>Syncs <paramref name="from"/> to <paramref name="to"/>; returns the result and the events, e.g. "Remove Move".</summary>
    private static (List<Item> Result, string Events) Run(string from, string to)
    {
        var target = new ObservableCollection<Item>(Items(from));
        var events = new List<NotifyCollectionChangedAction>();
        target.CollectionChanged += (_, e) => events.Add(e.Action);
        var changed = CollectionSync.Sync(target, Items(to));
        Assert.Equal(events.Count > 0, changed);
        return (target.ToList(), string.Join(" ", events));
    }

    [Theory]
    [InlineData("", "abc")]
    [InlineData("abc", "")]
    [InlineData("abc", "abc")]
    [InlineData("abc", "cab")]
    [InlineData("abc", "acb")]
    [InlineData("abcde", "edcba")]
    [InlineData("abc", "abdc")]
    [InlineData("abcd", "bd")]
    [InlineData("abc", "dae")]
    public void Sync_MakesTheCollectionEqualToTheDesiredOrder(string from, string to)
    {
        var (result, events) = Run(from, to);
        Assert.Equal(Items(to), result);
        Assert.Equal(from != to, events.Length > 0);
    }

    [Theory]
    [InlineData("abcd", "acd", "Remove")]                       // removal in the middle
    [InlineData("abcdefghijkl", "bcdefghijkl", "Remove")]       // unpin tile 1 of 12
    [InlineData("abcdefghijkl", "bcdefghijklm", "Remove Add")]  // ... and the 13th moves up into the collapsed grid
    [InlineData("abcdef", "ace", "Remove Remove Remove")]
    [InlineData("abc", "abcd", "Add")]                          // pin one more
    [InlineData("abcd", "axbcd", "Add")]
    [InlineData("abcdef", "bcdefa", "Move")]                    // first to the end (step 12 drag)
    [InlineData("abcdef", "fabcde", "Move")]                    // last to the front
    [InlineData("abcdef", "acdebf", "Move")]                    // one item further back
    [InlineData("abcdef", "aebcdf", "Move")]                    // one item further forward
    [InlineData("abc", "abc", "")]
    public void Sync_CommonChanges_AreMinimal(string from, string to, string expectedEvents)
    {
        var (result, events) = Run(from, to);
        Assert.Equal(Items(to), result);
        Assert.Equal(expectedEvents, events);
    }

    [Fact]
    public void Sync_KeepsTheSameInstances_AndNeverResetsOrReplaces()
    {
        var target = new ObservableCollection<Item>(Items("abcd"));
        var before = target.ToList();
        var actions = new List<NotifyCollectionChangedAction>();
        target.CollectionChanged += (_, e) => actions.Add(e.Action);

        CollectionSync.Sync(target, Items("daec"));

        Assert.Equal(Items("daec"), target);
        Assert.Same(before[3], target[0]);
        Assert.DoesNotContain(NotifyCollectionChangedAction.Reset, actions);
        Assert.DoesNotContain(NotifyCollectionChangedAction.Replace, actions);
        Assert.Equal(1, actions.Count(a => a == NotifyCollectionChangedAction.Add));    // only e is new
        Assert.Equal(1, actions.Count(a => a == NotifyCollectionChangedAction.Remove)); // only b goes
    }

    [Fact]
    public void Sync_RandomOrders_AlwaysEndInTheDesiredOrder_AndRemovalsAreOnlyRemoves()
    {
        var random = new Random(9);
        var pool = All.Values.Take(12).ToArray();
        for (var round = 0; round < 20_000; round++)
        {
            var from = pool.OrderBy(_ => random.Next()).Take(random.Next(0, 13)).ToList();
            var pureRemoval = random.Next(4) == 0;
            var to = pureRemoval
                ? from.Where(_ => random.Next(3) > 0).ToList()
                : pool.OrderBy(_ => random.Next()).Take(random.Next(0, 13)).ToList();

            var target = new ObservableCollection<Item>(from);
            var actions = new List<NotifyCollectionChangedAction>();
            target.CollectionChanged += (_, e) => actions.Add(e.Action);
            CollectionSync.Sync(target, to);

            Assert.Equal(to, target);
            if (pureRemoval)
            {
                Assert.All(actions, a => Assert.Equal(NotifyCollectionChangedAction.Remove, a));
                Assert.Equal(from.Count - to.Count, actions.Count);
            }
        }
    }
}
