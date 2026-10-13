using OttoStart.Core.Inventory;

namespace OttoStart.ViewModels;

/// <summary>A pinned app tile in the top-level grid (34 DIP icon).</summary>
public sealed class PinnedAppViewModel : AppItemViewModel, IPinnedTileViewModel
{
    internal PinnedAppViewModel(Guid key, AppEntry app, string name, double dpiScale, IconProvider icons,
        Action<AppItemViewModel> activate)
        : base(app, name, PinnedViewModel.TileIconSize, dpiScale, icons, activate)
    {
        Key = key;
    }

    public Guid Key { get; }

    public TileDragState Drag { get; } = new();
}
