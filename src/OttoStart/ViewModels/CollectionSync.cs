using System.Collections.ObjectModel;

namespace OttoStart.ViewModels;

/// <summary>
/// Brings an <see cref="ObservableCollection{T}"/> to a new order with few changes (items compared by reference), so
/// an ItemsControl keeps the containers of items that stay and only creates or drops the ones that changed. On the
/// non-virtualizing grids every Move detaches and reattaches a container, so the common cases are minimal: removals
/// are only Removes, additions only Inserts, and moving one item (to the front, the end or anywhere) is one Move.
/// </summary>
public static class CollectionSync
{
    /// <summary>Makes <paramref name="target"/> equal to <paramref name="desired"/> (same items, same order). Returns whether anything changed.</summary>
    public static bool Sync<T>(ObservableCollection<T> target, IReadOnlyList<T> desired) where T : class
    {
        var changed = false;

        // 1. Remove what is not wanted (from the end, so indexes stay valid). What is left is in desired.
        var wanted = new HashSet<T>(desired, ReferenceEqualityComparer.Instance);
        for (var i = target.Count - 1; i >= 0; i--)
        {
            if (wanted.Contains(target[i]))
                continue;
            target.RemoveAt(i);
            changed = true;
        }

        // 2. Place each desired item. Invariant: target[0..i) == desired[0..i).
        var desiredIndex = new Dictionary<T, int>(ReferenceEqualityComparer.Instance);
        for (var i = desired.Count - 1; i >= 0; i--)
            desiredIndex[desired[i]] = i;
        for (var i = 0; i < desired.Count; i++)
        {
            var item = desired[i];
            if (i < target.Count && ReferenceEquals(target[i], item))
                continue;

            var from = IndexOf(target, item, i + 1);
            if (from == i + 1 && desiredIndex.TryGetValue(target[i], out var later) && later > i)
            {
                // target[i] is the one out of place (the rest follows it shifted by one): move it, not the rest.
                target.Move(i, Math.Min(later, target.Count - 1));
            }
            else if (from >= 0)
            {
                target.Move(from, i);
            }
            else
            {
                target.Insert(i, item);
            }

            changed = true;
        }

        // Only reachable with repeated items in desired (not used by the views; kept correct anyway).
        while (target.Count > desired.Count)
        {
            target.RemoveAt(target.Count - 1);
            changed = true;
        }

        return changed;
    }

    private static int IndexOf<T>(ObservableCollection<T> list, T item, int start) where T : class
    {
        for (var i = start; i < list.Count; i++)
        {
            if (ReferenceEquals(list[i], item))
                return i;
        }

        return -1;
    }
}
