using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

/// <summary>
/// Runs against this machine's real Start Menu folders and packages (read-only). Independent of the
/// OS language (apps are found by AUMID, names compared to the found entry's own name). Optional apps
/// are checked only when installed; otherwise the test is reported as Skipped, not Passed.
/// Exclude with <c>dotnet test --filter "Category!=Integration"</c>.
/// </summary>
[Trait("Category", "Integration")]
public class PackagedAppsIntegrationTests
{
    private const string SettingsAumid = "windows.immersivecontrolpanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel";
    private const string CalculatorFamily = "Microsoft.WindowsCalculator_8wekyb3d8bbwe";
    private const string TerminalFamily = "Microsoft.WindowsTerminal_8wekyb3d8bbwe";

    private static readonly Lazy<AppInventory> Inventory = new(AppInventoryBuilder.ScanAll);
    private static readonly Lazy<ScanResult<PackageInfo>> Packages = new(() => new WindowsPackagedAppSource().GetPackages());

    [Fact]
    public void Scan_IsComplete()
    {
        Assert.True(Inventory.Value.IsComplete);
    }

    [Fact]
    public void Settings_AppearsExactlyOnce()
    {
        // Settings is a system package on every Windows 10/11 edition.
        AssertExactlyOnce(a => AppIds.Comparer.Equals(a.AppId, SettingsAumid));
    }

    [SkippableFact]
    public void Calculator_AppearsExactlyOnce_IfInstalled()
    {
        SkipUnlessInstalled(CalculatorFamily);
        AssertExactlyOnce(a => IsInFamily(a, CalculatorFamily));
    }

    [SkippableFact]
    public void Terminal_AppearsExactlyOnce_IfInstalled()
    {
        SkipUnlessInstalled(TerminalFamily);
        AssertExactlyOnce(a => IsInFamily(a, TerminalFamily));
    }

    [Fact]
    public void EveryPackagedApp_IsUniqueAndBelongsToAPackage()
    {
        var families = Packages.Value.Items.Select(p => p.FamilyName).ToHashSet(StringComparer.OrdinalIgnoreCase);
        var packaged = Inventory.Value.Apps.Where(a => a.IsPackaged).ToList();

        Assert.NotEmpty(packaged);
        Assert.Equal(packaged.Count, packaged.Select(a => a.AppId).Distinct(AppIds.Comparer).Count());
        Assert.All(packaged, a => Assert.Contains(PackagedAppScanner.TryGetPackageFamily(a.AppId)!, families));
        Assert.All(packaged, a => Assert.Null(a.ShortcutPath));
    }

    /// <summary>One packaged entry matches, and no other entry (e.g. a .lnk) has its name.</summary>
    private static void AssertExactlyOnce(Func<AppEntry, bool> match)
    {
        var app = Assert.Single(Inventory.Value.Apps, a => match(a));
        Assert.True(app.IsPackaged);
        Assert.NotNull(app.InstallFolder);
        Assert.True(app.InstallDate > DateTimeOffset.UnixEpoch);
        Assert.Single(Inventory.Value.Apps, a => a.Name == app.Name);
    }

    private static bool IsInFamily(AppEntry app, string family) =>
        app.AppId.StartsWith(family + "!", StringComparison.OrdinalIgnoreCase);

    private static void SkipUnlessInstalled(string family)
    {
        Assert.True(Packages.Value.IsComplete, "Package query was incomplete.");
        Skip.IfNot(Packages.Value.Items.Any(p => p.FamilyName.Equals(family, StringComparison.OrdinalIgnoreCase)),
            $"{family} is not installed on this machine.");
    }
}
