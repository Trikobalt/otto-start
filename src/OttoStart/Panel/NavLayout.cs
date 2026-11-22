using OttoStart.ViewModels;

namespace OttoStart.Panel;

/// <summary>
/// The panel body as the focus model sees it right now (<see cref="PanelNavigator"/>): the visible zones in visual
/// order, each with its items. Empty zones are left out. Built from the view models on every navigation key
/// (<see cref="From"/>), so it always matches what is shown. Pure (no WPF).
/// </summary>
public sealed class NavLayout
{
    public NavLayout(IEnumerable<NavSection> sections) => Sections = sections.Where(s => s.Count > 0).ToList();

    /// <summary>The body's zones in visual order (non-empty only).</summary>
    public IReadOnlyList<NavSection> Sections { get; }

    public NavSection? Find(NavZone zone) => Sections.FirstOrDefault(s => s.Zone == zone);

    /// <summary>The item zone (not a header button) holding <paramref name="item"/>, and its index, or null.</summary>
    public NavPosition? PositionOf(object item)
    {
        foreach (var section in Sections)
        {
            if (section.IsButton)
                continue;
            for (var i = 0; i < section.Count; i++)
            {
                if (ReferenceEquals(section.Items[i], item))
                    return new NavPosition(section.Zone, i);
            }
        }

        return null;
    }

    /// <summary>The item at a position, or null if there is none (the search field, the power button, a stale index).</summary>
    public object? ItemAt(NavPosition position) =>
        Find(position.Zone) is { } section && position.Index >= 0 && position.Index < section.Count ? section.Items[position.Index] : null;

    /// <summary>
    /// The layout of the panel as the view shows it: while searching only the results; otherwise Show all (when shown),
    /// the pinned grid, the open folder's Close button and grid, Newly installed, Expand all (when there are folders),
    /// and the All tree (folders and apps A→Z together) with the children of expanded folders.
    /// </summary>
    public static NavLayout From(PanelViewModel panel)
    {
        if (panel.IsSearch)
            return new NavLayout([new NavSection(NavZone.Results, panel.Search.Results.ToList<object>())]);

        var pinned = panel.Pinned;
        var sections = new List<NavSection>();
        if (pinned.HasMore && !pinned.IsDragging)
            sections.Add(new NavSection(NavZone.ShowAll, [pinned]));
        sections.Add(new NavSection(NavZone.Pinned, pinned.Tiles.ToList<object>(), pinned.Columns));
        if (pinned.OpenFolder is { } folder)
        {
            sections.Add(new NavSection(NavZone.FolderClose, [folder]));
            sections.Add(new NavSection(NavZone.Folder, folder.Items.ToList<object>(), pinned.Columns));
        }

        if (panel.NewlyInstalled.HasItems)
            sections.Add(new NavSection(NavZone.NewlyInstalled, panel.NewlyInstalled.Items.ToList<object>(), panel.NewlyInstalled.Columns));

        var all = panel.All;
        if (all.Folders.Count > 0)
            sections.Add(new NavSection(NavZone.ExpandAll, [all]));
        var rows = new List<object>();
        var tree = new List<TreeRow>();
        // Folders and top-level apps in one A→Z list (DECISIONS 2026-10-17); an expanded folder's children follow it.
        foreach (var item in all.Items)
        {
            if (item is not AllFolderViewModel f)
            {
                rows.Add(item);
                tree.Add(new TreeRow(false, false));
                continue;
            }

            var folderRow = rows.Count;
            rows.Add(f);
            tree.Add(new TreeRow(true, f.IsExpanded));
            if (!f.IsExpanded)
                continue;
            foreach (var child in f.Children)
            {
                rows.Add(child);
                tree.Add(new TreeRow(false, false, folderRow));
            }
        }

        sections.Add(new NavSection(NavZone.All, rows, 1, tree));
        return new NavLayout(sections);
    }
}
