namespace OttoStart.Panel;

/// <summary>
/// One zone of the panel body as the focus model sees it: its items (view models, in order), its column count (1 = a
/// list), and for the All tree the shape of each visible row. Single buttons (Show all, Close, Expand all) are sections
/// of one item that only Tab reaches.
/// </summary>
public sealed class NavSection
{
    public NavSection(NavZone zone, IReadOnlyList<object> items, int columns = 1, IReadOnlyList<TreeRow>? tree = null)
    {
        if (columns < 1)
            throw new ArgumentOutOfRangeException(nameof(columns));
        if (tree is not null && tree.Count != items.Count)
            throw new ArgumentException("One tree row per item.", nameof(tree));
        Zone = zone;
        Items = items;
        Columns = columns;
        Tree = tree;
    }

    public NavZone Zone { get; }

    public IReadOnlyList<object> Items { get; }

    public int Count => Items.Count;

    /// <summary>Columns of a grid; 1 for a list or the tree.</summary>
    public int Columns { get; }

    /// <summary>The rows' shape (All tree only), parallel to <see cref="Items"/>.</summary>
    public IReadOnlyList<TreeRow>? Tree { get; }

    /// <summary>A single header button: reached with Tab only, never with the arrow keys.</summary>
    public bool IsButton => Zone is NavZone.ShowAll or NavZone.FolderClose or NavZone.ExpandAll;
}
