using System.Collections.ObjectModel;
using OttoStart.Core.Inventory;
using OttoStart.Core.Search;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The search results view (handoff "Search results"; step 10): <see cref="AppSearch.Search"/> for the current query,
/// with the count label. Rows are reused by appId while typing, so each keystroke only adds and removes what changed.
/// The results stay as they are while no search is active (the view is hidden then). UI thread.
/// </summary>
public sealed class SearchViewModel : ObservableObject
{
    /// <summary>Icon size in DIPs.</summary>
    public const double IconSize = 28;

    private readonly IconProvider _icons;
    private readonly Func<AppEntry, Task> _launch;
    private Dictionary<string, SearchResultViewModel> _byAppId = new(AppIds.Comparer);
    private double _iconScale = 1;
    private string _label = "";

    /// <param name="icons">Icon source (the app's IconCache).</param>
    /// <param name="launch">Launches an app and closes the menu if that worked.</param>
    public SearchViewModel(IconProvider icons, Func<AppEntry, Task> launch)
    {
        _icons = icons;
        _launch = launch;
    }

    /// <summary>The matching apps in result order.</summary>
    public ObservableCollection<SearchResultViewModel> Results { get; } = [];

    /// <summary>"1 APP", "N APPS" or "NO APPS FOUND" (the handoff's label, upper-cased for the view).</summary>
    public string Label
    {
        get => _label;
        private set => Set(ref _label, value);
    }

    /// <summary>The count as announced by the label's live region: "1 app", "N apps" or "No apps found" (not upper-cased).</summary>
    public string AnnouncedLabel => AppSearch.CountText(Results.Count);

    /// <summary>DPI scale of the panel's monitor; icons are requested at it.</summary>
    public double IconScale
    {
        get => _iconScale;
        set
        {
            if (!Set(ref _iconScale, value))
                return;
            foreach (var item in Results)
                item.UpdateIcon(value);
        }
    }

    /// <summary>Runs the search for <paramref name="query"/> (any app in the inventory, by display or original name).</summary>
    public void Update(string? query, StartState state, AppInventory inventory)
    {
        var results = AppSearch.Search(query, inventory, state);
        var next = new Dictionary<string, SearchResultViewModel>(AppIds.Comparer);
        var items = new List<SearchResultViewModel>(results.Count);
        foreach (var result in results)
        {
            if (_byAppId.TryGetValue(result.App.AppId, out var item))
            {
                item.Update(result.App, result.DisplayName, _iconScale);
                item.FolderName = result.FolderName;
            }
            else
            {
                item = new SearchResultViewModel(result.App, result.DisplayName, result.FolderName, _iconScale, _icons, Launch);
            }

            if (next.TryAdd(result.App.AppId, item))
                items.Add(item);
        }

        _byAppId = next;
        CollectionSync.Sync(Results, items);
        Label = AppSearch.CountText(items.Count).ToUpperInvariant();
        OnPropertyChanged(nameof(AnnouncedLabel));
    }

    /// <summary>Enter in the search field: launches the first result, if there is one. Returns whether it did.</summary>
    public bool LaunchFirst()
    {
        if (Results.Count == 0)
            return false;
        Launch(Results[0]);
        return true;
    }

    private void Launch(AppItemViewModel item) => _ = _launch(item.App);
}
