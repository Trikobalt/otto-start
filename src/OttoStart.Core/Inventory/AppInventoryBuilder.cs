namespace OttoStart.Core.Inventory;

/// <summary>Combines Start Menu shortcuts and packaged apps into one <see cref="AppInventory"/>.</summary>
public static class AppInventoryBuilder
{
    /// <summary>
    /// Scans both Start Menu folders and shell:AppsFolder on this machine. Read-only; takes ~1.5 s.
    /// <see cref="AppInventory.IsComplete"/> is false if either scan was incomplete; then skip
    /// uninstall cleanup for apps missing from the result.
    /// </summary>
    public static AppInventory ScanAll() => Scan(new StartMenuScanner(), new PackagedAppScanner());

    /// <summary>Runs both scanners and merges the results; complete only if both scans were.</summary>
    public static AppInventory Scan(StartMenuScanner shortcuts, PackagedAppScanner packaged)
    {
        var shortcutInventory = shortcuts.Scan();
        var packagedApps = packaged.Scan();
        return Merge(shortcutInventory.Apps, packagedApps.Items, shortcutInventory.IsComplete && packagedApps.IsComplete);
    }

    /// <summary>
    /// A .lnk whose System.AppUserModel.ID equals a packaged app's AUMID is the same app: the packaged
    /// entry is kept (AUMID appId, package install date and folder, AUMID activation) and the .lnk is
    /// dropped, but the packaged entry takes the .lnk's Start Menu folder so the folder layout on disk
    /// still shows. Shortcuts with a desktop (non-packaged) AUMID are never merged.
    /// <paramref name="isComplete"/> becomes the result's <see cref="AppInventory.IsComplete"/>.
    /// </summary>
    public static AppInventory Merge(IEnumerable<AppEntry> shortcutApps, IEnumerable<AppEntry> packagedApps,
        bool isComplete = true)
    {
        var packaged = packagedApps.ToList();
        var packagedIds = new HashSet<string>(packaged.Select(p => p.AppId), AppIds.Comparer);

        // AUMID -> folder of the first matching .lnk that sits in a folder.
        var folders = new Dictionary<string, string>(AppIds.Comparer);
        var shortcuts = new List<AppEntry>();
        foreach (var app in shortcutApps)
        {
            if (app.AppUserModelId is { } aumid && packagedIds.Contains(aumid))
            {
                if (app.FolderName is { } folder)
                    folders.TryAdd(aumid, folder);
                continue;
            }

            shortcuts.Add(app);
        }

        return new AppInventory(shortcuts.Concat(packaged.Select(p =>
            p.FolderName is null && folders.TryGetValue(p.AppId, out var folder) ? p with { FolderName = folder } : p)),
            isComplete);
    }
}
