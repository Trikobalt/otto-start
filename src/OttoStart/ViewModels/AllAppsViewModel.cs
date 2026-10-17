using System.Collections.ObjectModel;
using System.Windows.Input;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The All list (handoff "All list", overrides #2 and #3; step 10).
/// <list type="bullet">
/// <item><see cref="Items"/>: one A→Z list of the folders and the top-level apps (DECISIONS 2026-10-17). A folder sorts by its
/// name, an app by its display name (current culture, ignoring case); on the same name the folder comes first, and appId
/// breaks ties between apps, so the order is stable. <see cref="Folders"/> and <see cref="Apps"/> are the same rows split
/// by kind (each A→Z).</item>
/// <item>Folders are the real top-level Start Menu folders (merged) with at least two distinct apps. The app of a folder
/// with exactly one is shown as a top-level app instead, like the apps outside any folder (packaged apps included).
/// Children are A→Z by display name.</item>
/// <item>Every folder starts collapsed. The expand state is kept by folder name (case-insensitive, like the
/// inventory's folder merge) for the whole session: across updates, searches and menu opens; never saved.</item>
/// <item>The header button reads "Collapse all" while any folder is open, otherwise "Expand all"
/// (<see cref="ToggleLabel"/>), and applies to every folder.</item>
/// <item>Rows of apps that meet the Newly installed rule show the "New" tag (<see cref="ListAppViewModel.IsNew"/>),
/// in folders too.</item>
/// </list>
/// View models are reused by folder name and appId, so the list keeps its containers on a re-scan, launch or rename.
/// UI thread.
/// </summary>
public sealed class AllAppsViewModel : ObservableObject
{
    /// <summary>Icon sizes in DIPs: apps without a folder, folder children.</summary>
    public const double AppIconSize = 28;
    public const double ChildIconSize = 24;

    private static readonly StringComparer NameComparer = StringComparer.CurrentCultureIgnoreCase;

    private readonly IconProvider _icons;
    private readonly Func<AppEntry, Task> _launch;
    private readonly HashSet<string> _expanded = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, AllFolderViewModel> _folders = new(StringComparer.OrdinalIgnoreCase);
    private Dictionary<string, ListAppViewModel> _apps = new(AppIds.Comparer);
    private double _iconScale = 1;
    private bool _anyExpanded;

    /// <param name="icons">Icon source (the app's IconCache).</param>
    /// <param name="launch">Launches an app and closes the menu if that worked.</param>
    public AllAppsViewModel(IconProvider icons, Func<AppEntry, Task> launch)
    {
        _icons = icons;
        _launch = launch;
        ToggleAllCommand = new RelayCommand(ToggleAll);
    }

    /// <summary>The rows in visual order: folders (<see cref="AllFolderViewModel"/>) and top-level apps (<see cref="ListAppViewModel"/>), A→Z together.</summary>
    public ObservableCollection<object> Items { get; } = [];

    /// <summary>The folder rows, A→Z.</summary>
    public ObservableCollection<AllFolderViewModel> Folders { get; } = [];

    /// <summary>The top-level apps (no folder, or the only app of its folder), A→Z by display name.</summary>
    public ObservableCollection<ListAppViewModel> Apps { get; } = [];

    /// <summary>At least one folder is open.</summary>
    public bool AnyExpanded
    {
        get => _anyExpanded;
        private set
        {
            if (Set(ref _anyExpanded, value))
                OnPropertyChanged(nameof(ToggleLabel));
        }
    }

    /// <summary>"Collapse all" while any folder is open, otherwise "Expand all".</summary>
    public string ToggleLabel => _anyExpanded ? "Collapse all" : "Expand all";

    /// <summary>Collapses every folder if any is open, otherwise expands every folder.</summary>
    public ICommand ToggleAllCommand { get; }

    /// <summary>DPI scale of the panel's monitor; icons are requested at it.</summary>
    public double IconScale
    {
        get => _iconScale;
        set
        {
            if (!Set(ref _iconScale, value))
                return;
            foreach (var folder in Folders)
                folder.UpdateIcons(value);
            foreach (var app in Apps)
                app.UpdateIcon(value);
        }
    }

    /// <summary>
    /// Rebuilds the list from the inventory (display names and New tags from the state). Shows nothing until
    /// <paramref name="isReady"/> (state loaded and inventory scanned).
    /// </summary>
    public void Update(StartState state, AppInventory inventory, bool isReady, TimeProvider clock)
    {
        var folders = isReady ? inventory.Folders : [];
        var topLevel = new List<AppEntry>(isReady ? inventory.FolderlessApps : []);
        var nextFolders = new Dictionary<string, AllFolderViewModel>(StringComparer.OrdinalIgnoreCase);
        var folderItems = new List<AllFolderViewModel>(folders.Count);
        foreach (var folder in folders.OrderBy(f => f.Name, NameComparer))
        {
            if (nextFolders.ContainsKey(folder.Name))
                continue;
            var apps = folder.Apps.DistinctBy(a => a.AppId, AppIds.Comparer).ToList();
            if (apps.Count < 2)
            {
                // A folder with one app shows that app at the top level (DECISIONS 2026-10-17).
                topLevel.AddRange(apps);
                continue;
            }

            if (!_folders.TryGetValue(folder.Name, out var item))
                item = new AllFolderViewModel(folder.Name, _icons, ToggleFolder, Launch);
            item.Update(folder.Name, Sorted(apps, state, clock), _iconScale);
            item.IsExpanded = _expanded.Contains(folder.Name);
            nextFolders[folder.Name] = item;
            folderItems.Add(item);
        }

        var nextApps = new Dictionary<string, ListAppViewModel>(AppIds.Comparer);
        var appItems = new List<ListAppViewModel>();
        foreach (var (app, name, isNew) in Sorted(topLevel, state, clock))
        {
            if (nextApps.ContainsKey(app.AppId))
                continue;
            if (_apps.TryGetValue(app.AppId, out var item))
            {
                item.Update(app, name, _iconScale);
                item.IsNew = isNew;
            }
            else
            {
                item = new ListAppViewModel(app, name, isNew, AppIconSize, _iconScale, _icons, Launch);
            }

            nextApps[app.AppId] = item;
            appItems.Add(item);
        }

        _folders = nextFolders;
        _apps = nextApps;
        CollectionSync.Sync(Folders, folderItems);
        CollectionSync.Sync(Apps, appItems);
        CollectionSync.Sync(Items, Merge(folderItems, appItems));
        UpdateAnyExpanded();
    }

    /// <summary>Opens or closes one folder (a click on its row).</summary>
    public void ToggleFolder(AllFolderViewModel folder) => SetExpanded(folder, !folder.IsExpanded);

    /// <summary>The header button: "Collapse all" closes every folder, "Expand all" opens every folder.</summary>
    public void ToggleAll()
    {
        var expand = !_anyExpanded;
        if (!expand)
            _expanded.Clear();
        foreach (var folder in Folders)
        {
            if (expand)
                _expanded.Add(folder.Name);
            folder.IsExpanded = expand;
        }

        UpdateAnyExpanded();
    }

    private void SetExpanded(AllFolderViewModel folder, bool expanded)
    {
        if (expanded)
            _expanded.Add(folder.Name);
        else
            _expanded.Remove(folder.Name);
        folder.IsExpanded = expanded;
        UpdateAnyExpanded();
    }

    private void UpdateAnyExpanded() => AnyExpanded = Folders.Any(f => f.IsExpanded);

    private void Launch(AppItemViewModel item) => _ = _launch(item.App);

    /// <summary>
    /// Merges the folders and the apps (each already A→Z) into one A→Z list: by name, and on the same name the folder
    /// first. The apps keep their order among themselves (appId already broke their ties).
    /// </summary>
    internal static List<object> Merge(IReadOnlyList<AllFolderViewModel> folders, IReadOnlyList<ListAppViewModel> apps)
    {
        var merged = new List<object>(folders.Count + apps.Count);
        int f = 0, a = 0;
        while (f < folders.Count || a < apps.Count)
        {
            if (a >= apps.Count || (f < folders.Count && NameComparer.Compare(folders[f].Name, apps[a].Name) <= 0))
                merged.Add(folders[f++]);
            else
                merged.Add(apps[a++]);
        }

        return merged;
    }

    /// <summary>A→Z by display name (current culture, ignoring case), then by appId; with the New flag.</summary>
    private static List<(AppEntry App, string Name, bool IsNew)> Sorted(IEnumerable<AppEntry> apps, StartState state, TimeProvider clock)
    {
        var list = apps.Select(app => (App: app, Name: state.DisplayName(app), IsNew: state.IsNew(app, clock))).ToList();
        list.Sort((a, b) =>
        {
            var byName = NameComparer.Compare(a.Name, b.Name);
            return byName != 0 ? byName : AppIds.Comparer.Compare(a.App.AppId, b.App.AppId);
        });
        return list;
    }
}
