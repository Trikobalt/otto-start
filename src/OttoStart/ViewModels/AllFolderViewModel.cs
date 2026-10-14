using System.Collections.ObjectModel;
using System.Windows.Input;
using OttoStart.Core.Inventory;

namespace OttoStart.ViewModels;

/// <summary>
/// A folder row in the All list: name, app count, caret, and its children (24 DIP rows, A→Z by display name). The
/// whole row toggles it (<see cref="ToggleCommand"/>). The child view models are created on the first expand only
/// (most folders are never opened), then kept in sync on every update and reused by appId. UI thread.
/// </summary>
public sealed class AllFolderViewModel : ObservableObject
{
    private readonly IconProvider _icons;
    private readonly Action<AppItemViewModel> _launch;
    private IReadOnlyList<(AppEntry App, string Name, bool IsNew)> _apps = [];
    private Dictionary<string, ListAppViewModel> _byAppId = new(AppIds.Comparer);
    private double _iconScale = 1;
    private string _name;
    private int _count;
    private bool _isExpanded;
    private bool _realized;

    internal AllFolderViewModel(string name, IconProvider icons, Action<AllFolderViewModel> toggle, Action<AppItemViewModel> launch)
    {
        _name = name;
        _icons = icons;
        _launch = launch;
        ToggleCommand = new RelayCommand(() => toggle(this));
    }

    /// <summary>The folder name (the merged Start Menu folder's display name).</summary>
    public string Name
    {
        get => _name;
        private set => Set(ref _name, value);
    }

    /// <summary>Number of apps in the folder (the count on the right).</summary>
    public int Count
    {
        get => _count;
        private set => Set(ref _count, value);
    }

    /// <summary>"{name}, {n} apps" (handoff "Accessibility"; the tree item announces expanded/collapsed itself).</summary>
    public string AutomationName => $"{Name}, {AutomationText.AppCount(Count)}";

    /// <summary>The folder is open: the caret points down and the children are shown.</summary>
    public bool IsExpanded
    {
        get => _isExpanded;
        internal set
        {
            if (!_realized && value)
            {
                // Create the rows before announcing the change, so the view shows them in the same layout pass.
                _realized = true;
                SyncChildren();
            }

            Set(ref _isExpanded, value);
        }
    }

    /// <summary>The children have been created (the folder was expanded at least once).</summary>
    internal bool IsRealized => _realized;

    /// <summary>The apps, A→Z by display name. Empty until the folder is first expanded.</summary>
    public ObservableCollection<ListAppViewModel> Children { get; } = [];

    /// <summary>Opens or closes the folder.</summary>
    public ICommand ToggleCommand { get; }

    /// <summary>New contents (already sorted). Children are synced only once they exist.</summary>
    internal void Update(string name, IReadOnlyList<(AppEntry App, string Name, bool IsNew)> apps, double dpiScale)
    {
        Name = name;
        Count = apps.Count;
        OnPropertyChanged(nameof(AutomationName));
        _apps = apps;
        _iconScale = dpiScale;
        if (_realized)
            SyncChildren();
    }

    internal void UpdateIcons(double dpiScale)
    {
        _iconScale = dpiScale;
        foreach (var child in Children)
            child.UpdateIcon(dpiScale);
    }

    private void SyncChildren()
    {
        var next = new Dictionary<string, ListAppViewModel>(AppIds.Comparer);
        var items = new List<ListAppViewModel>(_apps.Count);
        foreach (var (app, name, isNew) in _apps)
        {
            if (next.ContainsKey(app.AppId))
                continue;
            if (_byAppId.TryGetValue(app.AppId, out var item))
            {
                item.Update(app, name, _iconScale);
                item.IsNew = isNew;
            }
            else
            {
                item = new ListAppViewModel(app, name, isNew, AllAppsViewModel.ChildIconSize, _iconScale, _icons, _launch);
            }

            next[app.AppId] = item;
            items.Add(item);
        }

        _byAppId = next;
        CollectionSync.Sync(Children, items);
    }
}
