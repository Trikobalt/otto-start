namespace OttoStart.ViewModels;

/// <summary>
/// A tile's drag visuals (step 12), set by <see cref="PinnedViewModel"/> while a drag is in progress: the drop indicator
/// it shows as a target, and whether it is the tile being dragged (shown at 35% opacity). UI thread.
/// </summary>
public sealed class TileDragState : ObservableObject
{
    private DropIndicator _indicator;
    private bool _isSource;

    public DropIndicator Indicator
    {
        get => _indicator;
        internal set => Set(ref _indicator, value);
    }

    public bool IsSource
    {
        get => _isSource;
        internal set => Set(ref _isSource, value);
    }
}
