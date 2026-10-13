using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

/// <summary>An <see cref="IPackagedAppSource"/> that returns fixed lists.</summary>
public sealed class FakePackagedAppSource : IPackagedAppSource
{
    public List<AppsFolderItem> Items { get; } = [];
    public List<PackageInfo> Packages { get; } = [];

    /// <summary>False simulates an AppsFolder enumeration that broke off.</summary>
    public bool ItemsComplete { get; set; } = true;

    /// <summary>False simulates a package query that failed partway.</summary>
    public bool PackagesComplete { get; set; } = true;

    public FakePackagedAppSource Item(string parsingName, string displayName)
    {
        Items.Add(new AppsFolderItem(parsingName, displayName));
        return this;
    }

    public FakePackagedAppSource Package(string familyName, DateTimeOffset? installed = null, string? folder = null)
    {
        Packages.Add(new PackageInfo(familyName, installed ?? DateTimeOffset.UnixEpoch, folder));
        return this;
    }

    public ScanResult<AppsFolderItem> GetAppsFolderItems() => new(Items, ItemsComplete);

    public ScanResult<PackageInfo> GetPackages() => new(Packages, PackagesComplete);
}
