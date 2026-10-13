namespace OttoStart.Core.Inventory;

/// <summary>
/// Builds and compares appIds (PLAN.md, Approach). Desktop: normalized target path, plus a space and
/// the arguments when there are any. No resolvable target: the .lnk path relative to its Start Menu
/// root. Internet shortcuts: the URL. Packaged apps (step 3): the AUMID.
/// </summary>
public static class AppIds
{
    /// <summary>Use for every appId comparison, dictionary, and set.</summary>
    public static readonly StringComparer Comparer = StringComparer.OrdinalIgnoreCase;

    public static string ForTarget(string targetPath, string? arguments)
    {
        var path = NormalizePath(targetPath);
        var args = arguments?.Trim();
        return string.IsNullOrEmpty(args) ? path : path + " " + args;
    }

    public static string ForShortcutPath(string root, string shortcutPath) =>
        Path.GetRelativePath(NormalizePath(root), NormalizePath(shortcutPath));

    public static string ForUrl(string url) => url.Trim();

    /// <summary>Expands environment variables, makes the path absolute, and lower-cases it.</summary>
    public static string NormalizePath(string path)
    {
        var expanded = Environment.ExpandEnvironmentVariables(path.Trim().Trim('"'));
        try
        {
            expanded = Path.GetFullPath(expanded);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
        {
            // Keep the expanded text; it is still a usable identity.
        }

        return Path.TrimEndingDirectorySeparator(expanded).ToLowerInvariant();
    }
}
