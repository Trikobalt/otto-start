namespace OttoStart.Core.Inventory;

/// <summary>
/// The app list: deduplicated by appId (first entry wins), with same-named folders merged
/// case-insensitively. Folders exist only when they contain apps. Build a new inventory to add
/// more sources, e.g. <c>new AppInventory(shortcuts.Apps.Concat(packaged), isComplete: true)</c>.
/// </summary>
public sealed class AppInventory
{
    private static readonly StringComparer NameComparer = StringComparer.CurrentCultureIgnoreCase;

    private readonly Dictionary<string, AppEntry> _byId;

    /// <summary>
    /// "Nothing scanned yet": no apps and <see cref="IsComplete"/> false, so reconciling with it can
    /// never start uninstall cleanup. A complete empty scan must be built explicitly
    /// (<c>new AppInventory([], isComplete: true)</c>).
    /// </summary>
    public static AppInventory NotScanned { get; } = new([], isComplete: false);

    /// <param name="apps">The scanned apps.</param>
    /// <param name="isComplete">Whether every source was read to the end (no default on purpose).</param>
    public AppInventory(IEnumerable<AppEntry> apps, bool isComplete)
    {
        IsComplete = isComplete;
        var seen = new HashSet<string>(AppIds.Comparer);
        var folderNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var unique = new List<AppEntry>();

        foreach (var app in apps)
        {
            if (!seen.Add(app.AppId))
                continue;

            var entry = app;
            if (entry.FolderName is { } folder)
            {
                // The first spelling seen names the merged folder.
                if (!folderNames.TryGetValue(folder, out var canonical))
                    folderNames[folder] = canonical = folder;
                if (canonical != folder)
                    entry = entry with { FolderName = canonical };
            }

            unique.Add(entry);
        }

        unique.Sort(CompareByName);
        Apps = unique;
        _byId = unique.ToDictionary(a => a.AppId, AppIds.Comparer);
        FolderlessApps = unique.Where(a => a.FolderName is null).ToList();
        Folders = unique
            .Where(a => a.FolderName is not null)
            .GroupBy(a => a.FolderName!)
            .Select(g => new AppFolder(g.Key, g.ToList()))
            .OrderBy(f => f.Name, NameComparer)
            .ToList();
    }

    /// <summary>
    /// False if a source could not be read to the end (a Start Menu root vanished or became
    /// unreadable mid-listing, the package query failed, AppsFolder enumeration broke off, ...).
    /// Then <see cref="Apps"/> is only what was read: an appId missing from an incomplete inventory
    /// may still be installed, so callers must skip uninstall cleanup (pins, renames, launched,
    /// first-seen) for it. A truly absent root is complete and empty; skipping one unreadable shortcut
    /// file still counts as complete.
    /// </summary>
    public bool IsComplete { get; }

    /// <summary>Every app, sorted by name.</summary>
    public IReadOnlyList<AppEntry> Apps { get; }

    /// <summary>Non-empty folders sorted by name; apps inside sorted by name.</summary>
    public IReadOnlyList<AppFolder> Folders { get; }

    /// <summary>Apps outside any folder, sorted by name.</summary>
    public IReadOnlyList<AppEntry> FolderlessApps { get; }

    /// <summary>True if the inventory has an app with this appId (<see cref="AppIds.Comparer"/>).</summary>
    public bool Contains(string appId) => _byId.ContainsKey(appId);

    /// <summary>The app with this appId, or null.</summary>
    public AppEntry? Find(string appId) => _byId.GetValueOrDefault(appId);

    private static int CompareByName(AppEntry a, AppEntry b)
    {
        var byName = NameComparer.Compare(a.Name, b.Name);
        return byName != 0 ? byName : AppIds.Comparer.Compare(a.AppId, b.AppId);
    }
}
