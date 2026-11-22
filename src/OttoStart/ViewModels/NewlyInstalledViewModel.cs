using System.Collections.ObjectModel;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The Newly installed section (handoff "Newly installed"; step 10): <see cref="StartState.NewlyInstalled"/>, newest
/// first, as one row of <see cref="Columns"/> (floor(pinned columns / 2)) cells; older new apps beyond that are not shown here. The whole section (header and top line included) is hidden while <see cref="HasItems"/>
/// is false. Cells are reused by appId, so a launch or a pin removes just that cell. The rule depends on today's date:
/// <see cref="PanelViewModel.PrepareToOpen"/> re-runs <see cref="Update"/> when the local date has changed. UI thread.
/// </summary>
public sealed class NewlyInstalledViewModel : ObservableObject
{
    /// <summary>Icon size in DIPs.</summary>
    public const double IconSize = 32;

    private readonly IconProvider _icons;
    private readonly Func<AppEntry, Task> _launch;
    private Dictionary<string, NewAppViewModel> _byAppId = new(AppIds.Comparer);
    private double _iconScale = 1;
    private bool _hasItems;
    private int _columns = 4;

    /// <param name="icons">Icon source (the app's IconCache).</param>
    /// <param name="launch">Launches an app and closes the menu if that worked.</param>
    public NewlyInstalledViewModel(IconProvider icons, Func<AppEntry, Task> launch)
    {
        _icons = icons;
        _launch = launch;
    }

    /// <summary>Cells in the single row: floor(pinned columns / 2). Takes effect on the next <see cref="Update"/>.</summary>
    public int Columns
    {
        get => _columns;
        set => Set(ref _columns, Math.Max(1, value));
    }

    /// <summary>The cells, newest first.</summary>
    public ObservableCollection<NewAppViewModel> Items { get; } = [];

    /// <summary>There is at least one new app; otherwise the whole section is hidden.</summary>
    public bool HasItems
    {
        get => _hasItems;
        private set => Set(ref _hasItems, value);
    }

    /// <summary>DPI scale of the panel's monitor; icons are requested at it.</summary>
    public double IconScale
    {
        get => _iconScale;
        set
        {
            if (!Set(ref _iconScale, value))
                return;
            foreach (var item in Items)
                item.UpdateIcon(value);
        }
    }

    /// <summary>Rebuilds the grid. Shows nothing until <paramref name="isReady"/> (state loaded and inventory scanned).</summary>
    public void Update(StartState state, AppInventory inventory, bool isReady, TimeProvider clock)
    {
        var apps = isReady ? state.NewlyInstalled(inventory, clock).Take(_columns).ToList() : [];
        var next = new Dictionary<string, NewAppViewModel>(AppIds.Comparer);
        var items = new List<NewAppViewModel>(apps.Count);
        foreach (var entry in apps)
        {
            var name = state.DisplayName(entry.App);
            if (_byAppId.TryGetValue(entry.App.AppId, out var item))
            {
                item.Update(entry.App, name, _iconScale);
                item.DateText = entry.DateText;
            }
            else
            {
                item = new NewAppViewModel(entry.App, name, entry.DateText, _iconScale, _icons, Launch);
            }

            if (next.TryAdd(entry.App.AppId, item))
                items.Add(item);
        }

        _byAppId = next;
        CollectionSync.Sync(Items, items);
        HasItems = items.Count > 0;
    }

    private void Launch(AppItemViewModel item) => _ = _launch(item.App);
}
