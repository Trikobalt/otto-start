using Windows.ApplicationModel;

namespace OttoStart.Host;

/// <summary>
/// Packaged-app changes: the current user's <see cref="PackageCatalog"/> install, uninstall, update and
/// status events call <c>onChange</c> (thread-pool threads; the owner debounces). If the catalog can't be
/// opened (e.g. an API that needs package identity), <see cref="IsActive"/> is false and the host relies
/// on its rate-limited re-scan when the menu is opened.
/// </summary>
public sealed class PackageWatcher : IDisposable
{
    private readonly Action _onChange;
    private readonly PackageCatalog? _catalog;

    public PackageWatcher(Action onChange, Logger log)
    {
        _onChange = onChange;
        try
        {
            _catalog = PackageCatalog.OpenForCurrentUser();
            _catalog.PackageInstalling += OnInstalling;
            _catalog.PackageUninstalling += OnUninstalling;
            _catalog.PackageUpdating += OnUpdating;
            _catalog.PackageStatusChanged += OnStatusChanged;
        }
        catch (Exception ex)
        {
            // WinRT failures surface as COMException, UnauthorizedAccessException, etc.
            log.Error("PackageCatalog unavailable; packaged apps re-scan only when the menu opens", ex);
            _catalog = null;
        }
    }

    public bool IsActive => _catalog is not null;

    public void Dispose()
    {
        if (_catalog is null)
            return;
        try
        {
            _catalog.PackageInstalling -= OnInstalling;
            _catalog.PackageUninstalling -= OnUninstalling;
            _catalog.PackageUpdating -= OnUpdating;
            _catalog.PackageStatusChanged -= OnStatusChanged;
        }
        catch (Exception)
        {
            // Shutting down; nothing to do.
        }
    }

    private void OnInstalling(PackageCatalog sender, PackageInstallingEventArgs args)
    {
        if (args.IsComplete)
            _onChange();
    }

    private void OnUninstalling(PackageCatalog sender, PackageUninstallingEventArgs args)
    {
        if (args.IsComplete)
            _onChange();
    }

    private void OnUpdating(PackageCatalog sender, PackageUpdatingEventArgs args)
    {
        if (args.IsComplete)
            _onChange();
    }

    private void OnStatusChanged(PackageCatalog sender, PackageStatusChangedEventArgs args) => _onChange();
}
