namespace OttoStart.Core.Inventory;

/// <summary>
/// The app list: deduplicated by appId (first entry wins), with same-named folders merged
/// case-insensitively. Folders exist only when they contain apps. Build a new inventory to add
/// more sources, e.g. <c>new AppInventory(shortcuts.Apps.Concat(packaged))</c>.
/// </summary>
public sealed class AppInventory
{
    private static readonly StringComparer NameComparer = StringComparer.CurrentCultureIgnoreCase;

    public static AppInventory Empty { get; } = new([]);

    public AppInventory(IEnumerable<AppEntry> apps)
    {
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
        FolderlessApps = unique.Where(a => a.FolderName is null).ToList();
        Folders = unique
            .Where(a => a.FolderName is not null)
            .GroupBy(a => a.FolderName!)
            .Select(g => new AppFolder(g.Key, g.ToList()))
            .OrderBy(f => f.Name, NameComparer)
            .ToList();
    }

    /// <summary>Every app, sorted by name.</summary>
    public IReadOnlyList<AppEntry> Apps { get; }

    /// <summary>Non-empty folders sorted by name; apps inside sorted by name.</summary>
    public IReadOnlyList<AppFolder> Folders { get; }

    /// <summary>Apps outside any folder, sorted by name.</summary>
    public IReadOnlyList<AppEntry> FolderlessApps { get; }

    private static int CompareByName(AppEntry a, AppEntry b)
    {
        var byName = NameComparer.Compare(a.Name, b.Name);
        return byName != 0 ? byName : AppIds.Comparer.Compare(a.AppId, b.AppId);
    }
}
