using System.Windows.Input;
using OttoStart.Core.Inventory;
using OttoStart.Icons;

namespace OttoStart.ViewModels;

/// <summary>
/// An app shown as a tile: the inventory entry, its display name (rename applied) and its icon at a fixed DIP size.
/// Clicking it (<see cref="ActivateCommand"/>) launches it. Instances are reused while the app stays in place, and
/// <see cref="Update"/> refreshes them after a re-scan, a rename or a DPI change. UI thread.
/// </summary>
public abstract class AppItemViewModel : ObservableObject
{
    private readonly IconProvider _icons;
    private AppEntry _app;
    private string _name;
    private AppIcon _icon;

    protected AppItemViewModel(AppEntry app, string name, double iconSize, double dpiScale, IconProvider icons,
        Action<AppItemViewModel> activate)
    {
        _app = app;
        _name = name;
        _icons = icons;
        IconSize = iconSize;
        _icon = icons(app, iconSize, dpiScale);
        ActivateCommand = new RelayCommand(() => activate(this));
    }

    public AppEntry App
    {
        get => _app;
        private set => Set(ref _app, value);
    }

    public string AppId => _app.AppId;

    /// <summary>The display name: the user's rename, or the original name.</summary>
    public string Name
    {
        get => _name;
        private set => Set(ref _name, value);
    }

    /// <summary>
    /// What UI Automation announces for the item (step 13): the display name, plus what the section adds (Newly installed:
    /// ", new, installed today"; the All list: ", new" while the New tag shows).
    /// </summary>
    public virtual string AutomationName => Name;

    /// <summary>The original name when the app is renamed (UI Automation HelpText), else empty.</summary>
    public string AutomationHelpText => _name != _app.Name ? _app.Name : "";

    /// <summary>The icon (placeholder until <see cref="AppIcon.Image"/> is set).</summary>
    public AppIcon Icon
    {
        get => _icon;
        private set => Set(ref _icon, value);
    }

    /// <summary>Icon size in DIPs.</summary>
    public double IconSize { get; }

    /// <summary>Launches the app.</summary>
    public ICommand ActivateCommand { get; }

    internal void Update(AppEntry app, string name, double dpiScale)
    {
        App = app;
        Name = name;
        Icon = _icons(app, IconSize, dpiScale);
        OnAutomationTextChanged();
    }

    /// <summary>Raises the change of <see cref="AutomationName"/> and <see cref="AutomationHelpText"/>.</summary>
    protected void OnAutomationTextChanged()
    {
        OnPropertyChanged(nameof(AutomationName));
        OnPropertyChanged(nameof(AutomationHelpText));
    }

    internal void UpdateIcon(double dpiScale) => Icon = _icons(_app, IconSize, dpiScale);
}
