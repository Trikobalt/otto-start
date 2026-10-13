namespace OttoStart.ViewModels;

/// <summary>
/// A top-level tile in the Pinned grid: <see cref="PinnedAppViewModel"/> or <see cref="PinnedFolderViewModel"/>.
/// <see cref="Key"/> is the pinned entry's key in the state (<c>PinnedEntry.Key</c>), which the right-click menu
/// and dragging (steps 11–12) pass to the Core rules.
/// </summary>
public interface IPinnedTileViewModel
{
    Guid Key { get; }

    /// <summary>The label: the app's display name or the folder's name.</summary>
    string Name { get; }

    /// <summary>Drag visuals (step 12): the drop indicator it shows as a target, and whether it is being dragged.</summary>
    TileDragState Drag { get; }
}
