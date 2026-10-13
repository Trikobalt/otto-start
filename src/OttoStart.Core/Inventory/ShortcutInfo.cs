namespace OttoStart.Core.Inventory;

/// <summary>What a shortcut file says, before it becomes an <see cref="AppEntry"/>.</summary>
internal sealed record ShortcutInfo(
    string? TargetPath,
    string? Arguments,
    string? Url,
    string? IconPath,
    int IconIndex,
    bool IsAdvertised,
    string? AppUserModelId = null);
