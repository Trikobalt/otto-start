using System.Collections.ObjectModel;
using System.Windows.Input;
using OttoStart.Core.Inventory;
using OttoStart.Icons;

namespace OttoStart.ViewModels;

/// <summary>
/// A pinned folder tile: its name, its (visible) apps for the open-folder panel, and the 2×2 preview of the first
/// four apps (mini icons at <see cref="PinnedViewModel.MiniIconSize"/>). Clicking it opens or closes it
/// (<see cref="PinnedViewModel.ToggleFolder"/>). App view models are reused by appId across updates. UI thread.
/// </summary>
public sealed class PinnedFolderViewModel : ObservableObject, IPinnedTileViewModel
{
    private readonly IconProvider _icons;
    private readonly Action<AppItemViewModel> _launch;
    private Dictionary<string, FolderAppViewModel> _byAppId = new(AppIds.Comparer);
    private string _name = "";
    private bool _isOpen;
    private bool _showsCreatedHint;

    internal PinnedFolderViewModel(Guid key, IconProvider icons, Action<PinnedFolderViewModel> toggle,
        Action<AppItemViewModel> launch)
    {
        Key = key;
        _icons = icons;
        _launch = launch;
        ActivateCommand = new RelayCommand(() => toggle(this));
    }

    public Guid Key { get; }

    public string Name
    {
        get => _name;
        private set => Set(ref _name, value);
    }

    /// <summary>"{name}, folder, {n} apps" (handoff "Accessibility").</summary>
    public string AutomationName => $"{Name}, folder, {AutomationText.AppCount(Items.Count)}";

    /// <summary>The folder's apps in order (missing apps hidden), for the open-folder panel.</summary>
    public ObservableCollection<FolderAppViewModel> Items { get; } = [];

    /// <summary>Icons of the first four apps, for the tile's 2×2 preview.</summary>
    public ObservableCollection<AppIcon> Preview { get; } = [];

    /// <summary>The folder's panel is open; its tile keeps the hover background meanwhile.</summary>
    public bool IsOpen
    {
        get => _isOpen;
        internal set => Set(ref _isOpen, value);
    }

    /// <summary>
    /// The folder was just created by a drop: its open panel shows "Folder created — right-click it to rename"
    /// (<see cref="PinnedViewModel.HintFolder"/>).
    /// </summary>
    public bool ShowsCreatedHint
    {
        get => _showsCreatedHint;
        internal set => Set(ref _showsCreatedHint, value);
    }

    public TileDragState Drag { get; } = new();

    /// <summary>Opens the folder, or closes it if it is open.</summary>
    public ICommand ActivateCommand { get; }

    internal void Update(string name, IReadOnlyList<(AppEntry App, string Name)> apps, double dpiScale)
    {
        Name = name;
        var next = new Dictionary<string, FolderAppViewModel>(AppIds.Comparer);
        var items = new List<FolderAppViewModel>(apps.Count);
        foreach (var (app, displayName) in apps)
        {
            if (next.ContainsKey(app.AppId))
                continue;
            if (_byAppId.TryGetValue(app.AppId, out var item))
                item.Update(app, displayName, dpiScale);
            else
                item = new FolderAppViewModel(Key, app, displayName, dpiScale, _icons, _launch);
            next[app.AppId] = item;
            items.Add(item);
        }

        _byAppId = next;
        CollectionSync.Sync(Items, items);
        UpdatePreview(dpiScale);
        OnPropertyChanged(nameof(AutomationName));
    }

    internal void UpdateIcons(double dpiScale)
    {
        foreach (var item in Items)
            item.UpdateIcon(dpiScale);
        UpdatePreview(dpiScale);
    }

    private void UpdatePreview(double dpiScale) =>
        CollectionSync.Sync(Preview, Items.Take(4).Select(item => _icons(item.App, PinnedViewModel.MiniIconSize, dpiScale)).ToList());
}
