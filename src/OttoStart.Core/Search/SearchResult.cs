using OttoStart.Core.Inventory;

namespace OttoStart.Core.Search;

/// <summary>
/// One search result row: the app, the name to show (rename applied), and the line under it — the
/// app's folder, or <see cref="AppSearch.NoFolderName"/> ("Apps") for folderless apps.
/// </summary>
public sealed record SearchResult(AppEntry App, string DisplayName, string FolderName);
