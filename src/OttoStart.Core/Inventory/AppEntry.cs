namespace OttoStart.Core.Inventory;

/// <summary>
/// One launchable app. Desktop apps come from Start Menu shortcuts; packaged apps (step 3)
/// use the same type with <see cref="ShortcutPath"/> and <see cref="TargetPath"/> left null.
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
}
