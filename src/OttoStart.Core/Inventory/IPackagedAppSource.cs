namespace OttoStart.Core.Inventory;

/// <summary>
/// The raw system data behind packaged apps. <see cref="WindowsPackagedAppSource"/> reads the real
/// machine; tests use fakes. <see cref="PackagedAppScanner"/> joins the two lists. Implementations
/// do not throw: a read that fails partway returns what was read with
/// <see cref="ScanResult{T}.IsComplete"/> false.
/// </summary>
public interface IPackagedAppSource
{
    /// <summary>Every child of shell:AppsFolder (desktop and packaged), as the Start menu sees them.</summary>
    ScanResult<AppsFolderItem> GetAppsFolderItems();

    /// <summary>Main packages (no framework, resource, or bundle packages) installed for the current user.</summary>
    ScanResult<PackageInfo> GetPackages();
}
