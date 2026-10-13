using OttoStart.Core.Search;

namespace OttoStart.ViewModels;

/// <summary>
/// The panel's root view model (DataContext of <c>PanelWindow</c>). Step 8 holds the header state and the
/// panel geometry; steps 9–10 add the body's view models (Pinned, Newly installed, All, search results)
/// here as properties, bound in the window's body region.
/// </summary>
public sealed class PanelViewModel : ObservableObject
{
    private string _searchText = "";
    private double _panelWidth = 680;
    private double _maxPanelHeight = double.PositiveInfinity;
    private double _iconScale = 1;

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
        set => Set(ref _iconScale, value);
    }
}
