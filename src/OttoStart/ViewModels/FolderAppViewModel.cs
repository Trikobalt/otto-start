using OttoStart.Core.Inventory;

namespace OttoStart.ViewModels;

/// <summary>
/// An app inside a pinned folder, shown in the open-folder panel (32 DIP icon). <see cref="FolderKey"/> and
/// <see cref="AppItemViewModel.AppId"/> identify it to the Core rules (e.g. <c>DragSource.FromFolder</c>).
/// </summary>
public sealed class FolderAppViewModel : AppItemViewModel
{
    internal FolderAppViewModel(Guid folderKey, AppEntry app, string name, double dpiScale, IconProvider icons,
        Action<AppItemViewModel> activate)
        : base(app, name, PinnedViewModel.FolderIconSize, dpiScale, icons, activate)
    {
        FolderKey = folderKey;
    }

    public Guid FolderKey { get; }

    /// <summary>Drag visuals: only <see cref="TileDragState.IsSource"/> applies (folder panel tiles are not drop targets).</summary>
    public TileDragState Drag { get; } = new();
}
