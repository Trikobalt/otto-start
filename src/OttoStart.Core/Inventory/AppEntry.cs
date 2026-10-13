namespace OttoStart.Core.Inventory;

/// <summary>
/// One launchable app. Desktop apps come from Start Menu shortcuts; packaged apps use the same
/// type with <see cref="IsPackaged"/> set and the shortcut fields (<see cref="ShortcutPath"/>,
/// <see cref="TargetPath"/>, <see cref="Arguments"/>, <see cref="Url"/>, <see cref="IconPath"/>) left null.
/// </summary>
public sealed record AppEntry
{
    /// <summary>Stable identity used for dedupe, pins, renames, and launches. See <see cref="AppIds"/>.</summary>
    public required string AppId { get; init; }

    /// <summary>The original (shell display) name, before any user rename.</summary>
    public required string Name { get; init; }

    /// <summary>Top-level Start Menu folder the app is shown in, or null for folderless apps.</summary>
    public string? FolderName { get; init; }

    /// <summary>Shortcut creation time for desktop apps; package install date for packaged apps.</summary>
    public required DateTimeOffset InstallDate { get; init; }

    /// <summary>Full path of the .lnk or .url file, if the app came from a shortcut.</summary>
    public string? ShortcutPath { get; init; }

    /// <summary>Resolved target path (environment variables expanded). Null for advertised or target-less shortcuts.</summary>
    public string? TargetPath { get; init; }

    public string? Arguments { get; init; }

    /// <summary>The URL of a .url internet shortcut (app protocols such as steam:// only).</summary>
    public string? Url { get; init; }

    /// <summary>Icon file from the shortcut, if it names one; otherwise the icon comes from the target.</summary>
    public string? IconPath { get; init; }

    public int IconIndex { get; init; }

    /// <summary>True for packaged (Store/MSIX) apps from shell:AppsFolder; <see cref="AppId"/> is then the AUMID.</summary>
    public bool IsPackaged { get; init; }

    /// <summary>
    /// The AUMID. Packaged apps: always set (equal to <see cref="AppId"/>). Shortcuts: the .lnk's
    /// System.AppUserModel.ID property, if it has one (used to dedupe against packaged apps).
    /// </summary>
    public string? AppUserModelId { get; init; }

    /// <summary>The package's install folder (packaged apps only), for "Open file location".</summary>
    public string? InstallFolder { get; init; }
}
