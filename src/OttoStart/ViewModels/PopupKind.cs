namespace OttoStart.ViewModels;

/// <summary>Which popup is open (one at a time).</summary>
public enum PopupKind
{
    None,

    /// <summary>The right-click menu of an app (any surface).</summary>
    AppMenu,

    /// <summary>The right-click menu of a pinned folder.</summary>
    FolderMenu,

    /// <summary>The rename popup (it replaces a right-click menu at the same position).</summary>
    Rename,

    /// <summary>The power menu under the power button.</summary>
    Power,
}
