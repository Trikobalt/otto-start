namespace OttoStart.Core.State;

/// <summary>
/// What is being dragged: a top-level pinned entry (app or folder), or an app inside a pinned
/// folder (dragged from the open-folder panel).
/// </summary>
public sealed record DragSource
{
    private DragSource(Guid key, string? appId)
    {
        Key = key;
        AppId = appId;
    }

    /// <summary>The dragged top-level entry's key, or the key of the folder the app is dragged out of.</summary>
    public Guid Key { get; }

    /// <summary>The app dragged out of a folder; null when a top-level entry is dragged.</summary>
    public string? AppId { get; }

    public bool IsFromFolder => AppId is not null;

    /// <summary>A tile in the pinned grid (app or folder).</summary>
    public static DragSource FromGrid(Guid entryKey) => new(entryKey, null);

    /// <summary>An app inside the folder <paramref name="folderKey"/>.</summary>
    public static DragSource FromFolder(Guid folderKey, string appId) => new(folderKey, appId);
}
