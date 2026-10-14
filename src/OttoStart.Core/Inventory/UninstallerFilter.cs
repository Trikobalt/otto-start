namespace OttoStart.Core.Inventory;

/// <summary>
/// Recognizes Start Menu shortcuts that are uninstallers, which Otto Start hides everywhere, like
/// Windows does (DECISIONS 2026-10-13, "Hide uninstaller shortcuts, like Windows"). Pure: looks only
/// at the strings it is given. Manuals, readmes and website shortcuts are not uninstallers.
/// </summary>
public static class UninstallerFilter
{
    private const string Uninstall = "uninstall";

    /// <summary>
    /// True if the shortcut is an uninstaller: any of <paramref name="names"/> (display name, file
    /// name) starts with "uninstall"; or the target file is unins*.exe (covers uninst*.exe,
    /// uninstall*.exe, unins000.exe); or the target is msiexec.exe with an /x or /uninstall argument.
    /// All case-insensitive. Prefixes only, so an uninstaller app such as "Foo Program Uninstaller"
    /// stays visible. A .url shortcut has no target, so only its names count.
    /// </summary>
    public static bool IsUninstaller(IEnumerable<string?> names, string? targetPath, string? arguments)
    {
        if (names.Any(n => n is not null && n.Trim().StartsWith(Uninstall, StringComparison.OrdinalIgnoreCase)))
            return true;

        var target = TargetFileName(targetPath);
        if (target is null)
            return false;

        if (target.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            && target.StartsWith("unins", StringComparison.OrdinalIgnoreCase))
            return true;

        return target.Equals("msiexec.exe", StringComparison.OrdinalIgnoreCase) && HasMsiUninstallSwitch(arguments);
    }

    /// <summary>
    /// True if msiexec arguments ask for a removal: a token /x, -x, /x{GUID}, /xpackage.msi,
    /// /uninstall or -uninstall. /x is msiexec's only option starting with x.
    /// </summary>
    internal static bool HasMsiUninstallSwitch(string? arguments)
    {
        if (string.IsNullOrWhiteSpace(arguments))
            return false;

        foreach (var token in arguments.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries))
        {
            if (token.Length < 2 || token[0] is not ('/' or '-'))
                continue;
            var option = token.AsSpan(1);
            if (option.StartsWith("x", StringComparison.OrdinalIgnoreCase)
                || option.Equals(Uninstall, StringComparison.OrdinalIgnoreCase))
                return true;
        }

        return false;
    }

    /// <summary>The target's file name (quotes and environment variables resolved), or null.</summary>
    private static string? TargetFileName(string? targetPath)
    {
        if (string.IsNullOrWhiteSpace(targetPath))
            return null;
        var path = Environment.ExpandEnvironmentVariables(targetPath.Trim().Trim('"'));
        var name = Path.GetFileName(path);
        return name.Length == 0 ? null : name;
    }
}
