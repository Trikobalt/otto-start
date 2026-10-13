using System.Runtime.InteropServices;

namespace OttoStart.Core.Inventory;

/// <summary>
/// Scans Start Menu Programs folders into an <see cref="AppInventory"/>. Read-only.
/// Includes .lnk files and .url files with an app-protocol URL (e.g. steam://); everything else
/// (desktop.ini, web and document links, .txt, ...) is ignored (DECISIONS 2026-10-12, "Which Start
/// Menu files count as apps"). A file that cannot be read is skipped; it never aborts the scan.
/// </summary>
public sealed class StartMenuScanner
{
    private static readonly EnumerationOptions Recursive = new()
    {
        RecurseSubdirectories = true,
        IgnoreInaccessible = true,
        // The default skips Hidden and System, but Start Menu folders customized by desktop.ini
        // carry the System attribute and must still be recursed.
        AttributesToSkip = FileAttributes.None,
        MaxRecursionDepth = 32,
    };

    /// <summary>URL schemes of web and document links, which are not apps.</summary>
    private static readonly HashSet<string> ExcludedUrlSchemes = new(StringComparer.OrdinalIgnoreCase)
    {
        "http", "https", "file", "ftp", "mailto", "news",
    };

    private readonly IReadOnlyList<string> _roots;
    private readonly Func<string, IEnumerable<string>> _listFiles;

    /// <summary>Scans the all-users and current-user Start Menu Programs folders.</summary>
    public StartMenuScanner()
        : this(DefaultRoots())
    {
    }

    /// <summary>Scans the given roots, in order. Earlier roots win when an appId repeats.</summary>
    public StartMenuScanner(IEnumerable<string> roots)
        : this(roots, ListFiles)
    {
    }

    /// <summary>Tests: <paramref name="listFiles"/> replaces the recursive file listing of a root.</summary>
    internal StartMenuScanner(IEnumerable<string> roots, Func<string, IEnumerable<string>> listFiles)
    {
        _roots = roots.Where(r => !string.IsNullOrWhiteSpace(r)).ToList();
        _listFiles = listFiles;
    }

    public static IReadOnlyList<string> DefaultRoots() =>
    [
        Environment.GetFolderPath(Environment.SpecialFolder.CommonPrograms),
        Environment.GetFolderPath(Environment.SpecialFolder.Programs),
    ];

    /// <summary>
    /// Scans every root. The inventory is incomplete (<see cref="AppInventory.IsComplete"/> false) if
    /// a root vanished or became unreadable while it was being listed; it then holds what was read.
    /// A root that does not exist is complete and empty. Skipping one unreadable shortcut, or a
    /// subfolder that is always inaccessible, still counts as complete.
    /// </summary>
    public AppInventory Scan()
    {
        var complete = true;
        var entries = new List<AppEntry>();
        foreach (var root in _roots)
        {
            entries.AddRange(ScanRoot(root, out var rootComplete));
            complete &= rootComplete;
        }

        return new AppInventory(entries, complete);
    }

    /// <summary>True if a .url file with this URL counts as an app (an app-protocol scheme).</summary>
    public static bool IsAppUrl(string url)
    {
        var colon = url.IndexOf(':');
        // No scheme, or a one-letter "scheme" that is really a drive letter (C:\manual.pdf).
        if (colon < 2)
            return false;

        var scheme = url[..colon];
        return char.IsAsciiLetter(scheme[0])
            && scheme.All(c => char.IsAsciiLetterOrDigit(c) || c is '+' or '-' or '.')
            && !ExcludedUrlSchemes.Contains(scheme);
    }

    /// <summary>All files under the root; nothing if the root does not exist.</summary>
    private static IEnumerable<string> ListFiles(string root) =>
        Directory.Exists(root) ? Directory.EnumerateFiles(root, "*", Recursive) : [];

    private List<AppEntry> ScanRoot(string root, out bool complete)
    {
        complete = true;
        var files = new List<string>();
        try
        {
            foreach (var file in _listFiles(root))
                files.Add(file);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The root vanished or became unreadable mid-listing: keep what was listed, but an app
            // missing from this scan may still be installed. The watcher will re-scan.
            complete = false;
        }

        files.Sort(StringComparer.OrdinalIgnoreCase);

        var folderNames = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var entries = new List<AppEntry>();
        foreach (var file in files)
        {
            AppEntry? entry;
            try
            {
                entry = ReadEntry(root, file, folderNames);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException
                                           or COMException or ArgumentException)
            {
                // One bad file (deleted mid-scan, odd name, unreadable) must not abort the scan.
                entry = null;
            }

            if (entry is not null)
                entries.Add(entry);
        }

        return entries;
    }

    private static AppEntry? ReadEntry(string root, string file, Dictionary<string, string> folderNames)
    {
        var extension = Path.GetExtension(file);
        ShortcutInfo? info;
        string appId;

        if (extension.Equals(".lnk", StringComparison.OrdinalIgnoreCase))
        {
            info = ShortcutReader.ReadLink(file);
            if (info is null)
                return null;
            appId = info.TargetPath is { } target
                ? AppIds.ForTarget(target, info.Arguments)
                : AppIds.ForShortcutPath(root, file);
        }
        else if (extension.Equals(".url", StringComparison.OrdinalIgnoreCase))
        {
            info = ShortcutReader.ReadUrl(file);
            if (info?.Url is not { } url || !IsAppUrl(url))
                return null;
            appId = AppIds.ForUrl(url);
        }
        else
        {
            return null;
        }

        // GetCreationTimeUtc does not throw for a missing file (it returns 1601-01-01), so check:
        // the file may have been deleted since it was read.
        var fileInfo = new FileInfo(file);
        if (!fileInfo.Exists)
            return null;

        return new AppEntry
        {
            AppId = appId,
            Name = ShortcutReader.GetDisplayName(file, Path.GetFileNameWithoutExtension(file)),
            FolderName = TopLevelFolderName(root, file, folderNames),
            InstallDate = new DateTimeOffset(fileInfo.CreationTimeUtc, TimeSpan.Zero),
            ShortcutPath = file,
            TargetPath = info.TargetPath is null ? null : Environment.ExpandEnvironmentVariables(info.TargetPath),
            Arguments = info.Arguments,
            Url = info.Url,
            IconPath = info.IconPath,
            IconIndex = info.IconIndex,
            AppUserModelId = info.AppUserModelId,
        };
    }

    /// <summary>Display name of the first folder under the root, or null for files directly in it.</summary>
    private static string? TopLevelFolderName(string root, string file, Dictionary<string, string> cache)
    {
        var relative = Path.GetRelativePath(root, file);
        var separator = relative.IndexOfAny([Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar]);
        if (separator < 0)
            return null;

        var folder = relative[..separator];
        if (!cache.TryGetValue(folder, out var name))
            cache[folder] = name = ShortcutReader.GetDisplayName(Path.Combine(root, folder), folder);
        return name;
    }
}
