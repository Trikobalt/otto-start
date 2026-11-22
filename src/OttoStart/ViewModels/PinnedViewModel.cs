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
/// <item>Dragging (step 12, handoff "Dragging in Pinned"): the view calls <see cref="BeginDrag"/>, <see cref="DragOver"/>
/// for the tile under the cursor, then <see cref="Drop"/> or <see cref="EndDrag"/>. Meanwhile the header shows
/// <see cref="DragHint"/> instead of Show all, the dragged tile is marked <see cref="TileDragState.IsSource"/> and the
/// target shows its <see cref="TileDragState.Indicator"/>. Only the tiles shown (<see cref="Tiles"/>) are targets. A drop
/// that creates a folder opens it and shows the "Folder created" hint on it (<see cref="HintFolder"/>). A drop in the
/// section that hits no tile appends the item to the end of the top level (DECISIONS 2026-10-14 "Drag feel in Pinned");
/// outside the section the view never calls <see cref="Drop"/>, so the drag just ends.</item>
/// <item>Reorder inside the open folder (DECISIONS 2026-10-17): an app dragged from the open folder onto a sibling tile of
/// that folder moves next to it (<see cref="FolderDragOver"/>, <see cref="FolderDrop"/>: before/after split at 50%, never a
/// merge). Its own tile shows nothing and a drop there changes nothing.</item>
/// </list>
/// UI thread.
/// </summary>
public sealed class PinnedViewModel : ObservableObject
{
    /// <summary>Default grid: 8 columns, 4 rows before "Show all" (settings defaults).</summary>
    public const int DefaultColumns = 8;
    public const int DefaultRows = 4;

    /// <summary>Icon sizes in DIPs: grid tiles, open-folder panel tiles, folder-tile preview cells (IconCache.DipSizes).</summary>
    public const double TileIconSize = 34;
    public const double FolderIconSize = 32;
    public const double MiniIconSize = 11;

    private readonly IconProvider _icons;
    private readonly Func<AppEntry, Task> _launch;
    private readonly Func<DragSource, Guid, DropPosition, DropResult> _drop;
    private readonly Func<DragSource, DropResult> _dropAtEnd;
    private readonly Func<DragSource, string, DropPosition, DropResult> _reorderInFolder;
    private StartState? _state;
    private DragSource? _drag;
    private bool _dragIsFolder;
    private IPinnedTileViewModel? _target;
    private FolderAppViewModel? _folderTarget;
    private PinnedFolderViewModel? _hintFolder;
    private Dictionary<Guid, IPinnedTileViewModel> _byKey = [];
    private IReadOnlyList<IPinnedTileViewModel> _entries = [];
    private int _columns = DefaultColumns;
    private int _visibleRows = DefaultRows;
    private bool _showAll;
    private bool _isEmpty;
    private PinnedFolderViewModel? _openFolder;
    private double _iconScale = 1;

    /// <param name="icons">Icon source (the app's IconCache).</param>
    /// <param name="launch">Launches an app and closes the menu if that worked (SystemActions + PanelController), through the
    /// panel-wide <see cref="LaunchGate"/>.</param>
    /// <param name="drop">Applies a drop to the state, saves and refreshes (<c>AppModel.Drop</c>, which raises the update
    /// that calls <see cref="Update"/> before it returns). Null: drops are not applied.</param>
    /// <param name="dropAtEnd">Applies a drop on no tile (<c>AppModel.DropAtEnd</c>, same contract). Null: not applied.</param>
    /// <param name="reorderInFolder">Applies a drop on a sibling in the open folder (<c>AppModel.ReorderInFolder</c>, same
    /// contract). Null: not applied.</param>
    public PinnedViewModel(IconProvider icons, Func<AppEntry, Task> launch,
        Func<DragSource, Guid, DropPosition, DropResult>? drop = null, Func<DragSource, DropResult>? dropAtEnd = null,
        Func<DragSource, string, DropPosition, DropResult>? reorderInFolder = null)
    {
        _icons = icons;
        _launch = launch;
        _drop = drop ?? ((_, _, _) => DropResult.NotApplied);
        _dropAtEnd = dropAtEnd ?? (_ => DropResult.NotApplied);
        _reorderInFolder = reorderInFolder ?? ((_, _, _) => DropResult.NotApplied);
        ToggleShowAllCommand = new RelayCommand(() => ShowAll = !ShowAll);
        CloseFolderCommand = new RelayCommand(CloseFolder);
    }

    /// <summary>Every visible entry, in order (the grid shows <see cref="Tiles"/>).</summary>
    public IReadOnlyList<IPinnedTileViewModel> Entries => _entries;

    /// <summary>Grid columns (the Pinned columns setting, 4 to 8); the grid has fixed 106 DIP columns.</summary>
    public int Columns
    {
        get => _columns;
        private set => Set(ref _columns, value);
    }

    /// <summary>The setting "Pinned rows before Show all": the most rows shown collapsed.</summary>
    public int RowsMax { get; private set; } = DefaultRows;

    /// <summary>Rows shown while collapsed: <see cref="RowsMax"/>, or fewer when the window's automatic row reduction (handoff §6) lowered it (<see cref="SetVisibleRows"/>).</summary>
    public int VisibleRows
    {
        get => _visibleRows;
        private set => Set(ref _visibleRows, value);
    }

    /// <summary>Entries shown while collapsed: <see cref="Columns"/> × <see cref="VisibleRows"/>; the grid only takes the rows its tiles fill.</summary>
    public int CollapsedCount => Columns * VisibleRows;

    /// <summary>
    /// Applies the layout settings (read each time the menu opens): column count and collapsed rows. Re-slices the grid
    /// and updates <see cref="HasMore"/> (the Show all button) when they changed.
    /// </summary>
    public void SetLayout(int columns, int visibleRows)
    {
        RowsMax = Math.Max(1, visibleRows);
        ApplyLayout(Math.Max(1, columns), RowsMax);
    }

    /// <summary>
    /// Automatic row reduction: collapsed rows, between 1 and <see cref="RowsMax"/> (the window picks the largest that keeps the
    /// menu strip's buttons visible). Re-slices the grid and updates <see cref="HasMore"/> like <see cref="SetLayout"/>.
    /// </summary>
    public void SetVisibleRows(int rows) => ApplyLayout(_columns, Math.Clamp(rows, 1, RowsMax));

    private void ApplyLayout(int columns, int visibleRows)
    {
        if (columns == _columns && visibleRows == _visibleRows)
            return;
        var hadMore = HasMore;
        Columns = columns;
        VisibleRows = visibleRows;
        if (hadMore != HasMore)
            OnPropertyChanged(nameof(HasMore));
        if (!HasMore && _showAll)
        {
            _showAll = false;
            OnPropertyChanged(nameof(ShowAll));
            OnPropertyChanged(nameof(ToggleLabel));
        }

        ApplySlice();
    }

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

    /// <summary>
    /// A new pin must be seen (DECISIONS 2026-11-21, round-3 override 6): if the pinned app <paramref name="appId"/> is behind
    /// "Show all", expand the section ("Show less" state). Does nothing when it is already shown or not pinned at top level.
    /// </summary>
    public void RevealApp(string appId)
    {
        var index = -1;
        for (var i = 0; i < _entries.Count; i++)
        {
            if (_entries[i] is PinnedAppViewModel app && AppIds.Comparer.Equals(app.AppId, appId))
            {
                index = i;
                break;
            }
        }

        if (index >= CollapsedCount && HasMore)
            ShowAll = true;
    }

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
            if (_hintFolder is not null && _hintFolder != value)
                DismissFolderHint();
        }
    }

    public ICommand CloseFolderCommand { get; }

    /// <summary>A drag is in progress (the header shows <see cref="DragHint"/> instead of Show all / Show less).</summary>
    public bool IsDragging => _drag is not null;

    /// <summary>What is being dragged, or null.</summary>
    public DragSource? Dragging => _drag;

    /// <summary>
    /// Whether <paramref name="item"/> (the open-folder panel's item under the cursor) is in the folder the dragged app came
    /// from: its own tile or a sibling. Over these the view calls <see cref="FolderDragOver"/> and <see cref="FolderDrop"/>
    /// (a sibling reorders, its own tile changes nothing; DECISIONS 2026-10-17), never <see cref="Drop"/>.
    /// </summary>
    public bool IsInDraggedAppsFolder(object? item) =>
        _drag is { IsFromFolder: true } source && item is FolderAppViewModel app && app.FolderKey == source.Key;

    /// <summary>The header hint while dragging: "Drop to reorder" for a folder, else "Drop on an app to make a folder".</summary>
    public string DragHint => PinnedDrag.HintText(_dragIsFolder);

    /// <summary>The folder whose open panel shows the "Folder created — right-click it to rename" hint, or null.</summary>
    public PinnedFolderViewModel? HintFolder
    {
        get => _hintFolder;
        private set
        {
            var old = _hintFolder;
            if (!Set(ref _hintFolder, value))
                return;
            if (old is not null)
                old.ShowsCreatedHint = false;
            if (value is not null)
                value.ShowsCreatedHint = true;
        }
    }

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
        _state = isReady ? state : null;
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
        if (_drag is not null)
            ApplyDragVisuals();
    }

    /// <summary>Opens <paramref name="folder"/> (closing any other), or closes it if it is the open one.</summary>
    public void ToggleFolder(PinnedFolderViewModel folder) =>
        OpenFolder = _openFolder == folder || !_byKey.ContainsKey(folder.Key) ? null : folder;

    public void CloseFolder() => OpenFolder = null;

    /// <summary>The menu closed: back to collapsed, no folder open, no drag (temporary state, handoff "State and data").</summary>
    public void ResetTransientState()
    {
        EndDrag();
        OpenFolder = null;
        ShowAll = false;
    }

    /// <summary>
    /// A drag starts on <paramref name="tile"/>: a grid tile (<see cref="PinnedAppViewModel"/>,
    /// <see cref="PinnedFolderViewModel"/>) or an app in the open-folder panel (<see cref="FolderAppViewModel"/>). Returns
    /// false (nothing starts) for anything else, a tile no longer shown, before the state is loaded, or while a drag runs.
    /// </summary>
    public bool BeginDrag(object tile)
    {
        if (_drag is not null || _state is null)
            return false;
        DragSource? source = tile switch
        {
            FolderAppViewModel app when _byKey.TryGetValue(app.FolderKey, out var entry) &&
                                        entry is PinnedFolderViewModel folder && folder.Items.Contains(app)
                => DragSource.FromFolder(app.FolderKey, app.AppId),
            IPinnedTileViewModel grid when _byKey.TryGetValue(grid.Key, out var entry) && entry == grid && Tiles.Contains(grid)
                => DragSource.FromGrid(grid.Key),
            _ => null,
        };
        if (source is null)
            return false;

        DismissFolderHint();
        _drag = source;
        _dragIsFolder = tile is PinnedFolderViewModel;
        ApplyDragVisuals();
        OnPropertyChanged(nameof(IsDragging));
        OnPropertyChanged(nameof(Dragging));
        OnPropertyChanged(nameof(DragHint));
        return true;
    }

    /// <summary>
    /// The cursor is over <paramref name="target"/> (null: over no tile) at <paramref name="relativeX"/> across it (0 = its
    /// left edge, 1 = its right edge). Shows and returns the indicator: insertion line before/after, or the merge
    /// highlight (left 28% / middle 44% / right 28%, or a 50% split when the drop can't merge). Nothing over the dragged
    /// tile itself or a tile not shown.
    /// </summary>
    public DropIndicator DragOver(IPinnedTileViewModel? target, double relativeX)
    {
        var indicator = IndicatorFor(target, relativeX);
        SetTarget(indicator == DropIndicator.None ? null : target, indicator);
        return indicator;
    }

    /// <summary>
    /// The cursor is over <paramref name="target"/>, an app tile in the folder the dragged app came from (see
    /// <see cref="IsInDraggedAppsFolder"/>), at <paramref name="relativeX"/> across it. Shows and returns the insertion line
    /// before (left half) or after (right half) it; nothing over the dragged app's own tile.
    /// </summary>
    public DropIndicator FolderDragOver(FolderAppViewModel target, double relativeX)
    {
        var indicator = FolderIndicatorFor(target, relativeX);
        SetFolderTarget(indicator == DropIndicator.None ? null : target, indicator);
        return indicator;
    }

    /// <summary>
    /// Drops on <paramref name="target"/>, an app tile of the dragged app's folder (see <see cref="FolderDragOver"/>), and
    /// ends the drag: on a sibling the app moves before or after it within the folder (applied, saved and the section
    /// updated); on its own tile nothing changes.
    /// </summary>
    public DropResult FolderDrop(FolderAppViewModel target, double relativeX)
    {
        var source = _drag;
        var position = PinnedDrag.PositionOf(FolderIndicatorFor(target, relativeX));
        EndDrag();
        if (source is null || position is not { } at)
            return DropResult.NotApplied;
        return _reorderInFolder(source, target.AppId, at);
    }

    /// <summary>The cursor left the grid: no tile shows an indicator.</summary>
    public void ClearDropTarget() => SetTarget(null, DropIndicator.None);

    /// <summary>
    /// Drops in the Pinned section on <paramref name="target"/> at <paramref name="relativeX"/> (see <see cref="DragOver"/>)
    /// and ends the drag. <paramref name="target"/> null: the drop hit no tile (empty grid space, a gap, the open folder's
    /// panel): the item goes to the end of the top level, and a collapsed grid expands so it stays in sight. On a tile
    /// where no indicator shows (the dragged tile itself, a tile not shown) nothing changes. Otherwise the drop is
    /// applied, saved and the section updated; if it created a folder, that folder opens and shows the "Folder created"
    /// hint.
    /// </summary>
    public DropResult Drop(IPinnedTileViewModel? target, double relativeX)
    {
        var source = _drag;
        var position = PinnedDrag.PositionOf(IndicatorFor(target, relativeX));
        var shown = source is not null && _state is not null && IsShown(source);
        EndDrag();
        if (source is null)
            return DropResult.NotApplied;
        if (target is null)
            return shown ? DropAtEnd(source) : DropResult.NotApplied;
        if (position is not { } at)
            return DropResult.NotApplied;

        var result = _drop(source, target.Key, at);
        if (result.CreatedFolderKey is { } created && _byKey.TryGetValue(created, out var entry) &&
            entry is PinnedFolderViewModel folder && Tiles.Contains(folder))
        {
            OpenFolder = folder;
            HintFolder = folder;
        }

        return result;
    }

    private DropResult DropAtEnd(DragSource source)
    {
        var result = _dropAtEnd(source);
        if (result.Applied && HasMore)
            ShowAll = true;
        return result;
    }

    /// <summary>The drag ended (dropped, cancelled with Esc, released elsewhere, or the menu closed): clear its visuals.</summary>
    public void EndDrag()
    {
        if (_drag is null)
            return;
        _drag = null;
        _dragIsFolder = false;
        SetTarget(null, DropIndicator.None);
        ApplyDragVisuals();
        OnPropertyChanged(nameof(IsDragging));
        OnPropertyChanged(nameof(Dragging));
        OnPropertyChanged(nameof(DragHint));
    }

    /// <summary>Hides the "Folder created" hint (its time is up, the next press in the panel, the folder closed, a new drag).</summary>
    public void DismissFolderHint() => HintFolder = null;

    private DropIndicator IndicatorFor(IPinnedTileViewModel? target, double relativeX)
    {
        if (_drag is not { } source || _state is not { } state || target is null || !Tiles.Contains(target))
            return DropIndicator.None;
        if (!source.IsFromFolder && source.Key == target.Key)
            return DropIndicator.None;
        // The dragged item vanished mid-drag (a re-scan hid it; its entry stays in the state for the grace period): a
        // drop would move an entry the user can't see, so nothing is offered.
        if (!IsShown(source))
            return DropIndicator.None;
        return PinnedDrag.IndicatorFor(relativeX, state.CanMerge(source, target.Key));
    }

    private DropIndicator FolderIndicatorFor(FolderAppViewModel target, double relativeX)
    {
        if (_drag is not { IsFromFolder: true } source || _state is null || target.FolderKey != source.Key ||
            AppIds.Comparer.Equals(target.AppId, source.AppId) || !IsShown(source) ||
            _byKey[source.Key] is not PinnedFolderViewModel folder || !folder.Items.Contains(target))
            return DropIndicator.None;
        return PinnedDrag.IndicatorFor(relativeX, canMerge: false);
    }

    /// <summary>The dragged item is still on screen: its grid tile, or its app in a shown folder.</summary>
    private bool IsShown(DragSource source)
    {
        if (!_byKey.TryGetValue(source.Key, out var entry) || !Tiles.Contains(entry))
            return false;
        return !source.IsFromFolder ||
               (entry is PinnedFolderViewModel folder && folder.Items.Any(i => AppIds.Comparer.Equals(i.AppId, source.AppId)));
    }

    private void SetTarget(IPinnedTileViewModel? target, DropIndicator indicator)
    {
        if (_folderTarget is not null)
        {
            _folderTarget.Drag.Indicator = DropIndicator.None;
            _folderTarget = null;
        }

        if (_target is not null && _target != target)
            _target.Drag.Indicator = DropIndicator.None;
        _target = target;
        if (target is not null)
            target.Drag.Indicator = indicator;
    }

    private void SetFolderTarget(FolderAppViewModel? target, DropIndicator indicator)
    {
        SetTarget(null, DropIndicator.None);
        _folderTarget = target;
        if (target is not null)
            target.Drag.Indicator = indicator;
    }

    /// <summary>
    /// Marks the dragged tile (35% opacity) and drops the target if its tile, or the dragged item, went away (a re-scan
    /// mid-drag).
    /// </summary>
    private void ApplyDragVisuals()
    {
        var source = _drag;
        foreach (var entry in _entries)
        {
            entry.Drag.IsSource = source is { IsFromFolder: false } && source.Key == entry.Key;
            if (entry is PinnedFolderViewModel folder)
            {
                foreach (var item in folder.Items)
                {
                    item.Drag.IsSource = source is { IsFromFolder: true } && source.Key == folder.Key &&
                                         AppIds.Comparer.Equals(source.AppId, item.AppId);
                }
            }
        }

        if (_target is not null && (source is null || !Tiles.Contains(_target) || !IsShown(source)))
            SetTarget(null, DropIndicator.None);
        if (_folderTarget is not null && (source is null || !IsShown(source) || _byKey[source.Key] is not PinnedFolderViewModel open ||
                                          !open.Items.Contains(_folderTarget)))
            SetTarget(null, DropIndicator.None);
    }

    /// <summary>A tile was clicked: launch it (the app's <see cref="LaunchGate"/> ignores clicks while a launch runs).</summary>
    internal void Launch(AppItemViewModel item) => _ = _launch(item.App);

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
