namespace OttoStart.Core.Inventory;

/// <summary>
/// Turns shell:AppsFolder items into packaged <see cref="AppEntry"/>s. An item counts only if its
/// parsing name is an AUMID (<c>PackageFamilyName!AppId</c>) whose family is an installed main
/// package; desktop entries (paths, desktop AUMIDs) are left to <see cref="StartMenuScanner"/>.
/// AppsFolder already omits AppListEntry="none" apps and has no framework packages. Read-only.
/// </summary>
public sealed class PackagedAppScanner(IPackagedAppSource source)
{
    /// <summary>Scans the real machine.</summary>
    public PackagedAppScanner()
        : this(new WindowsPackagedAppSource())
    {
    }

    /// <summary>
    /// Packaged apps in AppsFolder order, one per AUMID. All folderless. Incomplete if either the
    /// AppsFolder listing or the package query was incomplete: a packaged app missing from the
    /// result may then still be installed.
    /// </summary>
    public ScanResult<AppEntry> Scan()
    {
        var packageList = source.GetPackages();
        var items = source.GetAppsFolderItems();

        var packages = new Dictionary<string, PackageInfo>(StringComparer.OrdinalIgnoreCase);
        foreach (var package in packageList.Items)
        {
            // Two versions of one family can be registered briefly during an update; use the newer.
            if (!packages.TryGetValue(package.FamilyName, out var existing)
                || package.InstalledDate > existing.InstalledDate)
                packages[package.FamilyName] = package;
        }

        var seen = new HashSet<string>(AppIds.Comparer);
        var apps = new List<AppEntry>();
        foreach (var item in items.Items)
        {
            var aumid = item.ParsingName.Trim();
            if (TryGetPackageFamily(aumid) is not { } family
                || !packages.TryGetValue(family, out var package)
                || !seen.Add(aumid))
                continue;

            apps.Add(new AppEntry
            {
                AppId = aumid,
                Name = string.IsNullOrWhiteSpace(item.DisplayName) ? aumid[(aumid.IndexOf('!') + 1)..] : item.DisplayName,
                InstallDate = package.InstalledDate,
                IsPackaged = true,
                AppUserModelId = aumid,
                InstallFolder = package.InstallFolder,
            });
        }

        return new ScanResult<AppEntry>(apps, packageList.IsComplete && items.IsComplete);
    }

    /// <summary>The package family of an AUMID (<c>Family!App</c>), or null if it is not one.</summary>
    public static string? TryGetPackageFamily(string aumid)
    {
        // Whether the family is really installed is checked against the package list by the caller.
        var bang = aumid.IndexOf('!');
        return bang <= 0 || bang == aumid.Length - 1 ? null : aumid[..bang];
    }
}
