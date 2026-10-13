using System.Collections.ObjectModel;
using System.Windows.Input;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The Pinned section (handoff "Section header", "Pinned grid", "Open-folder panel"; step 9). Built from
/// <see cref="StartState.VisiblePinned"/> on every <see cref="Update"/>, reusing the tile view models by entry key
/// (and folder apps by appId), so the grid keeps its containers when the state or the inventory changes.
/// <list type="bullet">
/// <item><see cref="Tiles"/>: the first <see cref="CollapsedCount"/> entries, or all of them while
/// <see cref="ShowAll"/>. The Show all / Show less button exists only when there are more
/// (<see cref="HasMore"/>).</item>
/// <item>At most one folder is open (<see cref="OpenFolder"/>); clicking its tile again or Close closes it.</item>
/// <item><see cref="IsEmpty"/>: nothing (visibly) pinned; the view shows "Right-click an app and choose Pin to
/// Start". Not before the first scan and state load, so a starting app never flashes it.</item>
/// <item>Show all and the open folder are temporary (handoff "State and data"): <see cref="ResetTransientState"/>
/// clears them when the menu closes.</item>
/// </list>
/// UI thread.
/// </summary>
public sealed class PinnedViewModel : ObservableObject
{
    /// <summary>Entries shown while collapsed.</summary>
    public const int CollapsedCount = 12;

    /// <summary>Icon sizes in DIPs: grid tiles, open-folder panel tiles, folder-tile preview cells (IconCache.DipSizes).</summary>
    public const double TileIconSize = 34;
    public const double FolderIconSize = 32;
    public const double MiniIconSize = 11;

    private readonly IconProvider _icons;
    private readonly Func<AppEntry, Task> _launch;
    private Dictionary<Guid, IPinnedTileViewModel> _byKey = [];
    private IReadOnlyList<IPinnedTileViewModel> _entries = [];
    private bool _showAll;
    private bool _isEmpty;
    private PinnedFolderViewModel? _openFolder;
    private double _iconScale = 1;
    private bool _launching;

    /// <param name="icons">Icon source (the app's IconCache).</param>
    /// <param name="launch">Launches an app and closes the menu if that worked (SystemActions + PanelController).</param>
    public PinnedViewModel(IconProvider icons, Func<AppEntry, Task> launch)
    {
        _icons = icons;
        _launch = launch;
        ToggleShowAllCommand = new RelayCommand(() => ShowAll = !ShowAll);
        CloseFolderCommand = new RelayCommand(CloseFolder);
    }

    /// <summary>Every visible entry, in order (the grid shows <see cref="Tiles"/>).</summary>
    public IReadOnlyList<IPinnedTileViewModel> Entries => _entries;

    /// <summary>The tiles in the grid: the first <see cref="CollapsedCount"/> entries, or all while <see cref="ShowAll"/>.</summary>
    public ObservableCollection<IPinnedTileViewModel> Tiles { get; } = [];

    /// <summary>More entries than fit collapsed: the header shows the Show all / Show less button.</summary>
    public bool HasMore => _entries.Count > CollapsedCount;

    /// <summary>Expanded ("Show less") or collapsed ("Show all"). Only true while <see cref="HasMore"/>.</summary>
    public bool ShowAll
    {
        get => _showAll;
        set
        {
            if (!Set(ref _showAll, value && HasMore))
                return;
            OnPropertyChanged(nameof(ToggleLabel));
            ApplySlice();
        }
    }

    public string ToggleLabel => _showAll ? "Show less" : "Show all";

    public ICommand ToggleShowAllCommand { get; }

    /// <summary>The state and inventory are known and nothing is (visibly) pinned.</summary>
    public bool IsEmpty
    {
        get => _isEmpty;
        private set => Set(ref _isEmpty, value);
    }

    /// <summary>The folder whose panel is open under the grid, or null.</summary>
    public PinnedFolderViewModel? OpenFolder
    {
        get => _openFolder;
        private set
        {
            var old = _openFolder;
            if (!Set(ref _openFolder, value))
                return;
            if (old is not null)
                old.IsOpen = false;
            if (value is not null)
                value.IsOpen = true;
        }
    }

    public ICommand CloseFolderCommand { get; }

    /// <summary>DPI scale of the panel's monitor; icons are requested at it (PanelViewModel.IconScale).</summary>
    public double IconScale
    {
        get => _iconScale;
        set
        {
            if (!Set(ref _iconScale, value))
                return;
            foreach (var entry in _entries)
            {
                switch (entry)
                {
                    case PinnedAppViewModel app:
                        app.UpdateIcon(value);
                        break;
                    case PinnedFolderViewModel folder:
                        folder.UpdateIcons(value);
                        break;
                }
            }
        }
    }

    /// <summary>
    /// Rebuilds the section from the state and the inventory (after a load, a re-scan, a launch or any state change).
    /// <paramref name="isReady"/>: the state is loaded and the inventory scanned (before that, nothing is shown and
    /// the empty line stays hidden).
    /// </summary>
    public void Update(StartState state, AppInventory inventory, bool isReady)
    {
        var visible = isReady ? state.VisiblePinned(inventory) : [];
        var next = new Dictionary<Guid, IPinnedTileViewModel>();
        var entries = new List<IPinnedTileViewModel>(visible.Count);
        foreach (var entry in visible)
        {
            _byKey.TryGetValue(entry.Key, out var existing);
            IPinnedTileViewModel? tile = entry switch
            {
                PinnedApp app => UpdateApp(existing as PinnedAppViewModel, app, state, inventory),
                PinnedFolder folder => UpdateFolder(existing as PinnedFolderViewModel, folder, state, inventory),
                _ => null,
            };
            if (tile is null || !next.TryAdd(entry.Key, tile))
                continue;
            entries.Add(tile);
        }

        var hadMore = HasMore;
        _byKey = next;
        _entries = entries;
        OnPropertyChanged(nameof(Entries));
        if (hadMore != HasMore)
            OnPropertyChanged(nameof(HasMore));
        if (!HasMore)
            ShowAll = false;
        IsEmpty = isReady && entries.Count == 0;

        // The open folder went away (unpinned, or all its apps are missing): close its panel.
        if (_openFolder is { } open && (!next.TryGetValue(open.Key, out var current) || current != open))
            OpenFolder = null;
        ApplySlice();
    }

    /// <summary>Opens <paramref name="folder"/> (closing any other), or closes it if it is the open one.</summary>
    public void ToggleFolder(PinnedFolderViewModel folder) =>
        OpenFolder = _openFolder == folder || !_byKey.ContainsKey(folder.Key) ? null : folder;

    public void CloseFolder() => OpenFolder = null;

    /// <summary>The menu closed: back to collapsed, no folder open (temporary state, handoff "State and data").</summary>
    public void ResetTransientState()
    {
        OpenFolder = null;
        ShowAll = false;
    }

    /// <summary>A tile was clicked: launch it, ignoring further clicks until that launch has finished.</summary>
    internal async void Launch(AppItemViewModel item)
    {
        if (_launching)
            return;
        _launching = true;
        try
        {
            await _launch(item.App);
        }
        finally
        {
            _launching = false;
        }
    }

    private PinnedAppViewModel? UpdateApp(PinnedAppViewModel? existing, PinnedApp entry, StartState state, AppInventory inventory)
    {
        if (inventory.Find(entry.AppId) is not { } app)
            return null;
        var name = state.DisplayName(app);
        if (existing is null)
            return new PinnedAppViewModel(entry.Key, app, name, _iconScale, _icons, Launch);
        existing.Update(app, name, _iconScale);
        return existing;
    }

    private PinnedFolderViewModel? UpdateFolder(PinnedFolderViewModel? existing, PinnedFolder entry, StartState state, AppInventory inventory)
    {
        var apps = new List<(AppEntry, string)>(entry.Items.Count);
        foreach (var appId in entry.Items)
        {
            if (inventory.Find(appId) is { } app)
                apps.Add((app, state.DisplayName(app)));
        }

        if (apps.Count == 0)
            return null;
        var folder = existing ?? new PinnedFolderViewModel(entry.Key, _icons, ToggleFolder, Launch);
        folder.Update(entry.Name, apps, _iconScale);
        return folder;
    }

    /// <summary>Shows the first <see cref="CollapsedCount"/> entries or all; an open folder whose tile is no longer shown closes.</summary>
    private void ApplySlice()
    {
        var shown = _showAll ? _entries : _entries.Take(CollapsedCount).ToList();
        CollectionSync.Sync(Tiles, shown);
        if (_openFolder is { } open && !Tiles.Contains(open))
            OpenFolder = null;
    }
}
