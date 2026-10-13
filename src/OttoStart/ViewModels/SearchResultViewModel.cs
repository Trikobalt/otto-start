using OttoStart.Core.Inventory;

namespace OttoStart.ViewModels;

/// <summary>A search result row (28 DIP icon, name, and the folder line: the app's folder or "Apps").</summary>
public sealed class SearchResultViewModel : AppItemViewModel
{
    private string _folderName;

    internal SearchResultViewModel(AppEntry app, string name, string folderName, double dpiScale, IconProvider icons,
        Action<AppItemViewModel> activate)
        : base(app, name, SearchViewModel.IconSize, dpiScale, icons, activate)
    {
        _folderName = folderName;
    }

    /// <summary>The line under the name: the app's folder, or "Apps".</summary>
    public string FolderName
    {
        get => _folderName;
        internal set => Set(ref _folderName, value);
    }
}
