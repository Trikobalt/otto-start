namespace OttoStart.Panel;

/// <summary>
/// The panel's keyboard focus model (step 13; DECISIONS "Keyboard focus model"). Pure: it maps the focused position and
/// a key to an outcome, and <c>PanelWindow</c> applies it.
/// <list type="bullet">
/// <item>The search field has focus on open, and typing always goes to it (the window routes text there).</item>
/// <item><b>Arrows</b> move through the item zones only (pinned grid, open folder, Newly installed, All tree, search
/// results), in visual order. In a grid Up/Down move by a row and Left/Right by one item, without leaving the zone; Down on
/// the last full row goes to the last item; past the first or last row the neighbouring zone is entered, keeping the
/// column as near as the grids allow (from a list: the first column). Up from the top goes back to the search field;
/// Down from the search field enters the body (the first result while searching).</item>
/// <item><b>Menu strip</b> (Settings, Windows Start menu, Power; always present, beside All or the results): Up/Down move
/// between its three buttons (no wrap); the other arrows do nothing.</item>
/// <item><b>All tree</b>: Up/Down through the visible rows; Right expands a collapsed folder, or on an expanded one moves to
/// its first child; Left collapses an expanded folder, or on a child moves to its folder.</item>
/// <item><b>Home/End</b>: the first/last item of the zone.</item>
/// <item><b>Tab/Shift+Tab</b> cycle through the search field, then each zone in visual order (header buttons included),
/// entering a zone at its first item, and last the strip (Settings, Windows Start menu, Power). So Shift+Tab from the search
/// field lands on Power.</item>
/// </list>
/// </summary>
public static class PanelNavigator
{
    public static NavOutcome Move(NavLayout layout, NavPosition from, NavKey key)
    {
        if (key is NavKey.Tab or NavKey.ShiftTab)
            return Tab(layout, from, key == NavKey.Tab ? 1 : -1);

        if (IsStrip(from.Zone))
        {
            var at = Array.IndexOf(StripZones, from.Zone) + (key == NavKey.Down ? 1 : key == NavKey.Up ? -1 : 0);
            return key is NavKey.Up or NavKey.Down && at >= 0 && at < StripZones.Length
                ? NavOutcome.FocusOn(new NavPosition(StripZones[at], 0))
                : NavOutcome.None;
        }

        if (from.Zone == NavZone.Search)
        {
            return key == NavKey.Down && ItemZones(layout).FirstOrDefault() is { } first
                ? NavOutcome.FocusOn(new NavPosition(first.Zone, 0))
                : NavOutcome.None;
        }

        var section = layout.Find(from.Zone);
        if (section is null || section.IsButton || from.Index < 0 || from.Index >= section.Count)
            return NavOutcome.None;
        var i = from.Index;
        var n = section.Count;
        var c = section.Columns;
        switch (key)
        {
            case NavKey.Home:
                return i == 0 ? NavOutcome.None : FocusOn(section, 0);
            case NavKey.End:
                return i == n - 1 ? NavOutcome.None : FocusOn(section, n - 1);
            case NavKey.Left:
            case NavKey.Right:
                return Sideways(section, i, key == NavKey.Right);
            case NavKey.Down:
                if (i + c < n)
                    return FocusOn(section, i + c);
                if (i / c < (n - 1) / c)
                    return FocusOn(section, n - 1);
                return Neighbour(layout, section, i, down: true) is { } next ? NavOutcome.FocusOn(next) : NavOutcome.None;
            case NavKey.Up:
                if (i - c >= 0)
                    return FocusOn(section, i - c);
                return Neighbour(layout, section, i, down: false) is { } previous
                    ? NavOutcome.FocusOn(previous)
                    : NavOutcome.FocusOn(NavPosition.Search);
            default:
                return NavOutcome.None;
        }
    }

    /// <summary>
    /// Where keyboard focus goes after the open folder's Close button closed it from the keyboard (the button is gone): the
    /// folder's tile in the pinned grid, else the first pinned tile, else the search field. <paramref name="layout"/> is the
    /// layout after the close, so the next Tab continues from the pinned grid.
    /// </summary>
    public static NavPosition AfterFolderClosed(NavLayout layout, object folder) =>
        layout.PositionOf(folder) is { Zone: NavZone.Pinned } tile ? tile
        : layout.Find(NavZone.Pinned) is not null ? new NavPosition(NavZone.Pinned, 0)
        : NavPosition.Search;

    /// <summary>The strip's buttons, top to bottom.</summary>
    public static readonly NavZone[] StripZones = [NavZone.StripSettings, NavZone.StripStart, NavZone.Power];

    public static bool IsStrip(NavZone zone) => Array.IndexOf(StripZones, zone) >= 0;

    /// <summary>The Tab order: the search field, every zone in visual order, then the strip (it cycles back to the field).</summary>
    public static IReadOnlyList<NavZone> TabOrder(NavLayout layout) =>
        [NavZone.Search, .. layout.Sections.Select(s => s.Zone), .. StripZones];

    private static NavOutcome Tab(NavLayout layout, NavPosition from, int step)
    {
        var order = TabOrder(layout);
        var at = Math.Max(0, order.ToList().IndexOf(from.Zone));
        var next = order[(at + step + order.Count) % order.Count];
        return NavOutcome.FocusOn(new NavPosition(next, 0));
    }

    private static NavOutcome Sideways(NavSection section, int i, bool right)
    {
        if (section.Tree is { } tree)
        {
            var row = tree[i];
            if (right)
            {
                if (row.IsFolder && !row.IsExpanded)
                    return new NavOutcome(NavActionKind.Expand, new NavPosition(section.Zone, i));
                if (row.IsFolder && i + 1 < section.Count && tree[i + 1].Parent == i)
                    return FocusOn(section, i + 1);
                return NavOutcome.None;
            }

            if (row.IsFolder && row.IsExpanded)
                return new NavOutcome(NavActionKind.Collapse, new NavPosition(section.Zone, i));
            return row.Parent >= 0 ? FocusOn(section, row.Parent) : NavOutcome.None;
        }

        // Lists (search results) have no sideways movement; grids move by one item inside the zone.
        if (section.Columns == 1)
            return NavOutcome.None;
        var next = right ? i + 1 : i - 1;
        return next >= 0 && next < section.Count ? FocusOn(section, next) : NavOutcome.None;
    }

    /// <summary>
    /// The position to enter in the next (down) or previous (up) item zone, or null if there is none. Grids keep the
    /// column, scaled to the target's column count (Pinned's 8 → Newly installed's 3); from a list, the first column.
    /// Down enters the first row, Up the last row.
    /// </summary>
    private static NavPosition? Neighbour(NavLayout layout, NavSection from, int index, bool down)
    {
        var zones = ItemZones(layout).ToList();
        var at = zones.IndexOf(from);
        var target = down ? (at + 1 < zones.Count ? zones[at + 1] : null) : (at > 0 ? zones[at - 1] : null);
        if (target is null)
            return null;
        var column = 0;
        if (from.Columns > 1 && target.Columns > 1)
            column = Math.Min((int)((index % from.Columns + 0.5) * target.Columns / from.Columns), target.Columns - 1);
        if (down)
            return new NavPosition(target.Zone, Math.Min(column, target.Count - 1));
        var lastRowStart = (target.Count - 1) / target.Columns * target.Columns;
        return new NavPosition(target.Zone, Math.Min(lastRowStart + column, target.Count - 1));
    }

    private static IEnumerable<NavSection> ItemZones(NavLayout layout) => layout.Sections.Where(s => !s.IsButton);

    private static NavOutcome FocusOn(NavSection section, int index) => NavOutcome.FocusOn(new NavPosition(section.Zone, index));
}
