using System.Collections.ObjectModel;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The Newly installed section (handoff "Newly installed"; step 10): <see cref="StartState.NewlyInstalled"/>, newest
/// first, as a 3-column grid. The whole section (header and top line included) is hidden while <see cref="HasItems"/>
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

    /// <param name="icons">Icon source (the app's IconCache).</param>
    /// <param name="launch">Launches an app and closes the menu if that worked.</param>
    public NewlyInstalledViewModel(IconProvider icons, Func<AppEntry, Task> launch)
    {
        _icons = icons;
        _launch = launch;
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
        var apps = isReady ? state.NewlyInstalled(inventory, clock) : [];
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
