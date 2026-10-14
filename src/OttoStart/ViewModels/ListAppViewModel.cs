using OttoStart.Core.Inventory;

namespace OttoStart.ViewModels;

/// <summary>
/// An app row in the All list: a folderless app (28 DIP icon) or a folder's child (24 DIP icon). <see cref="IsNew"/>
/// shows the "New" tag (the Newly installed rule).
/// </summary>
public sealed class ListAppViewModel : AppItemViewModel
{
    private bool _isNew;

    internal ListAppViewModel(AppEntry app, string name, bool isNew, double iconSize, double dpiScale, IconProvider icons,
        Action<AppItemViewModel> activate)
        : base(app, name, iconSize, dpiScale, icons, activate)
    {
        _isNew = isNew;
    }

    /// <summary>The app meets the Newly installed rule: the row shows the "New" tag.</summary>
    public bool IsNew
    {
        get => _isNew;
        internal set
        {
            if (Set(ref _isNew, value))
                OnAutomationTextChanged();
        }
    }

    /// <summary>The display name, with ", new" while the row shows the New tag.</summary>
    public override string AutomationName => _isNew ? $"{Name}, new" : Name;
}
