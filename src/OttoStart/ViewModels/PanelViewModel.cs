using OttoStart.Core.Search;

namespace OttoStart.ViewModels;

/// <summary>
/// The panel's root view model (DataContext of <c>PanelWindow</c>): the header state, the panel geometry, and the
/// body's sections (<see cref="Pinned"/>; step 10 adds Newly installed, All and the search results).
/// </summary>
public sealed class PanelViewModel : ObservableObject
{
    private string _searchText = "";
    private double _panelWidth = 680;
    private double _maxPanelHeight = double.PositiveInfinity;
    private double _iconScale = 1;

    public PanelViewModel(PinnedViewModel pinned)
    {
        Pinned = pinned;
        pinned.IconScale = _iconScale;
    }

    /// <summary>The Pinned section.</summary>
    public PinnedViewModel Pinned { get; }

    /// <summary>The search field's text (two-way, updated on every keystroke). Cleared when the panel closes.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? ""))
                OnPropertyChanged(nameof(IsSearch));
        }
    }

    /// <summary>True while the trimmed query is non-empty: the body shows search results (step 10).</summary>
    public bool IsSearch => AppSearch.IsSearch(_searchText);

    /// <summary>Panel width in DIPs: min(680, 94% of the clear area) on the panel's monitor.</summary>
    public double PanelWidth
    {
        get => _panelWidth;
        set => Set(ref _panelWidth, value);
    }

    /// <summary>Maximum panel height in DIPs (clear area − 16); the body scrolls above it.</summary>
    public double MaxPanelHeight
    {
        get => _maxPanelHeight;
        set => Set(ref _maxPanelHeight, value);
    }

    /// <summary>
    /// DPI scale of the panel's monitor (1 = 96 DPI). Icons must be requested at this scale
    /// (<c>IconCache.Get(app, dipSize, IconScale)</c>); it changes when the panel opens on another monitor.
    /// </summary>
    public double IconScale
    {
        get => _iconScale;
        set
        {
            if (Set(ref _iconScale, value))
                Pinned.IconScale = value;
        }
    }

    /// <summary>The menu closed: clear the temporary state (search text, Show all, open folder) so the next open starts fresh.</summary>
    public void ResetTransientState()
    {
        SearchText = "";
        Pinned.ResetTransientState();
    }
}
