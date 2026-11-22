using System.Windows.Input;
using OttoStart.Core.Inventory;
using OttoStart.Core.Search;
using OttoStart.Core.Settings;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The panel's root view model (DataContext of <c>PanelWindow</c>): the header state, the panel geometry, and the
/// body's sections: the browse view (<see cref="Pinned"/>, <see cref="NewlyInstalled"/>, <see cref="All"/>) and the
/// search results (<see cref="Search"/>), which replace the browse view while <see cref="IsSearch"/>.
/// <list type="bullet">
/// <item><see cref="Update"/> refreshes every section from the app's model (after a load, a re-scan or any state
/// change) and remembers its inputs, so the search can re-run on each keystroke and the date-dependent parts
/// (Newly installed, New tags) can be re-evaluated on open (<see cref="PrepareToOpen"/>).</item>
/// <item>Switching to the search view and back leaves the browse view alone: the All list keeps its expand state, and
/// the view keeps the browse view's scroll offset (it has its own scroller).</item>
/// </list>
/// UI thread.
/// </summary>
public sealed class PanelViewModel : ObservableObject
{
    private readonly TimeProvider _clock;
    private string _searchText = "";
    private double _panelWidth = 884;
    private double _panelHeight = 600;
    private double _iconScale = 1;
    private StartState _state = new();
    private AppInventory _inventory = AppInventory.NotScanned;
    private bool _isReady;
    private DateTime? _evaluatedDay;
    private bool _dateDirty;

    public PanelViewModel(PinnedViewModel pinned, NewlyInstalledViewModel newlyInstalled, AllAppsViewModel all,
        SearchViewModel search, TimeProvider clock)
    {
        Pinned = pinned;
        NewlyInstalled = newlyInstalled;
        All = all;
        Search = search;
        _clock = clock;
        ApplyIconScale();
        LaunchFirstResultCommand = new RelayCommand(() => LaunchFirstResult());
    }

    /// <summary>The Pinned section.</summary>
    public PinnedViewModel Pinned { get; }

    /// <summary>The Newly installed section (hidden when empty).</summary>
    public NewlyInstalledViewModel NewlyInstalled { get; }

    /// <summary>The All list.</summary>
    public AllAppsViewModel All { get; }

    /// <summary>The search results, shown instead of the browse view while <see cref="IsSearch"/>.</summary>
    public SearchViewModel Search { get; }

    /// <summary>The search field's text (two-way, updated on every keystroke). Cleared when the panel closes.</summary>
    public string SearchText
    {
        get => _searchText;
        set
        {
            var wasSearch = IsSearch;
            if (!Set(ref _searchText, value ?? ""))
                return;
            if (IsSearch)
                Search.Update(_searchText, _state, _inventory);
            if (wasSearch != IsSearch)
                OnPropertyChanged(nameof(IsSearch));
        }
    }

    /// <summary>True while the trimmed query is non-empty: the body shows the search results.</summary>
    public bool IsSearch => AppSearch.IsSearch(_searchText);

    /// <summary>Enter in the search field: launches the first search result (if searching and there is one).</summary>
    public ICommand LaunchFirstResultCommand { get; }

    /// <summary>
    /// Applies the layout settings (the controller calls this every time the menu opens, before placing it): Pinned columns
    /// and rows, and the Newly installed cell count. Rebuilds Newly installed when its cell count changed.
    /// </summary>
    public void ApplySettings(Settings settings)
    {
        settings = settings.Clamped();
        Pinned.SetLayout(settings.PinnedColumns, settings.PinnedRowsMax);
        if (NewlyInstalled.Columns == settings.NewlyInstalledCells)
            return;
        NewlyInstalled.Columns = settings.NewlyInstalledCells;
        NewlyInstalled.Update(_state, _inventory, _isReady, _clock);
    }

    /// <summary>Panel width in DIPs: pinned columns × 106 + 36, capped at the clear area − 16, on the panel's monitor.</summary>
    public double PanelWidth
    {
        get => _panelWidth;
        set => Set(ref _panelWidth, value);
    }

    /// <summary>
    /// Panel height in DIPs: fixed at the menu height % of the work area (capped at the clear area − 16), whatever the content;
    /// the body scrolls.
    /// </summary>
    public double PanelHeight
    {
        get => _panelHeight;
        set => Set(ref _panelHeight, value);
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
                ApplyIconScale();
        }
    }

    /// <summary>
    /// Rebuilds every section from the state and the inventory. <paramref name="isReady"/>: the state is loaded and the
    /// inventory scanned (before that the browse sections show nothing).
    /// </summary>
    public void Update(StartState state, AppInventory inventory, bool isReady)
    {
        _state = state;
        _inventory = inventory;
        _isReady = isReady;
        _evaluatedDay = Today();
        _dateDirty = false;
        Pinned.Update(state, inventory, isReady);
        NewlyInstalled.Update(state, inventory, isReady, _clock);
        All.Update(state, inventory, isReady, _clock);
        if (IsSearch)
            Search.Update(_searchText, state, inventory);
    }

    /// <summary>
    /// The panel is about to open. The Newly installed rule counts local calendar days, so an app can age out (or a
    /// date line change) without any scan or state change: if the local date changed since the last
    /// <see cref="Update"/>, update again. Otherwise this costs one date comparison.
    /// </summary>
    public void PrepareToOpen()
    {
        if (_evaluatedDay is { } day && (_dateDirty || day != Today()))
            Update(_state, _inventory, _isReady);
    }

    /// <summary>
    /// The system time or time zone changed (the caller has cleared the cached local zone). A zone change can move
    /// first-seen dates to another local day even when today's date stays the same, so the next
    /// <see cref="PrepareToOpen"/> re-evaluates unconditionally.
    /// </summary>
    public void InvalidateDate() => _dateDirty = true;

    /// <summary>Launches the first search result. Returns whether there was one.</summary>
    public bool LaunchFirstResult() => IsSearch && Search.LaunchFirst();

    /// <summary>
    /// The menu closed: clear the temporary state (search text, Show all, open pinned folder) so the next open starts
    /// fresh. The All list's expand state is session-only and stays (overrides #3).
    /// </summary>
    public void ResetTransientState()
    {
        SearchText = "";
        Pinned.ResetTransientState();
    }

    private DateTime Today() => TimeZoneInfo.ConvertTime(_clock.GetUtcNow(), _clock.LocalTimeZone).Date;

    private void ApplyIconScale()
    {
        Pinned.IconScale = _iconScale;
        NewlyInstalled.IconScale = _iconScale;
        All.IconScale = _iconScale;
        Search.IconScale = _iconScale;
    }
}
