using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

public class PackagedAppScannerTests
{
    private const string CalcFamily = "Microsoft.WindowsCalculator_8wekyb3d8bbwe";
    private const string CalcAumid = CalcFamily + "!App";

    [Fact]
    public void PackagedItem_BecomesAFolderlessPackagedApp()
    {
        var installed = new DateTimeOffset(2026, 9, 1, 10, 0, 0, TimeSpan.Zero);
        var source = new FakePackagedAppSource()
            .Package(CalcFamily, installed, @"C:\Program Files\WindowsApps\Calc")
            .Item(CalcAumid, "Calculator");

        var app = Assert.Single(new PackagedAppScanner(source).Scan().Items);

        Assert.Equal(CalcAumid, app.AppId);
        Assert.Equal(CalcAumid, app.AppUserModelId);
        Assert.Equal("Calculator", app.Name);
        Assert.Equal(installed, app.InstallDate);
        Assert.Equal(@"C:\Program Files\WindowsApps\Calc", app.InstallFolder);
        Assert.True(app.IsPackaged);
        Assert.Null(app.FolderName);
        Assert.Null(app.ShortcutPath);
        Assert.Null(app.TargetPath);
        Assert.Null(app.Arguments);
        Assert.Null(app.Url);
        Assert.Null(app.IconPath);
    }

    [Fact]
    public void DesktopEntries_AreExcluded()
    {
        var source = new FakePackagedAppSource()
            .Package(CalcFamily)
            .Item(@"{1AC14E77-02E7-4E5D-B744-2EB1AE5198B7}\cmd.exe", "Command Prompt")
            .Item(@"C:\Python314\python.exe", "Python")
            .Item("Microsoft.Windows.Explorer", "File Explorer")
            .Item("308046B0AF4A39CB;PrivateBrowsingAUMID", "Firefox Private Browsing")
            .Item("steam://rungameid/1594320", "Game")
            .Item(CalcAumid, "Calculator");

        var app = Assert.Single(new PackagedAppScanner(source).Scan().Items);

        Assert.Equal(CalcAumid, app.AppId);
    }

    [Fact]
    public void AumidOfAPackageThatIsNotAnInstalledMainPackage_IsExcluded()
    {
        // e.g. a framework package, or a package removed between the two reads.
        var source = new FakePackagedAppSource()
            .Package(CalcFamily)
            .Item("Microsoft.VCLibs.140.00_8wekyb3d8bbwe!App", "Framework")
            .Item(CalcAumid, "Calculator");

        Assert.Equal([CalcAumid], new PackagedAppScanner(source).Scan().Items.Select(a => a.AppId));
    }

    [Fact]
    public void FamilyMatch_IsCaseInsensitive()
    {
        var source = new FakePackagedAppSource()
            .Package("windows.immersivecontrolpanel_cw5n1h2txyewy")
            .Item("Windows.ImmersiveControlPanel_cw5n1h2txyewy!microsoft.windows.immersivecontrolpanel", "Settings");

        Assert.Single(new PackagedAppScanner(source).Scan().Items);
    }

    [Fact]
    public void SeveralAppsInOnePackage_AreAllKept()
    {
        var source = new FakePackagedAppSource()
            .Package("AppleInc.iCloud_nzyj5cx40ttqa")
            .Item("AppleInc.iCloud_nzyj5cx40ttqa!iCloud", "iCloud")
            .Item("AppleInc.iCloud_nzyj5cx40ttqa!iCloudPasswords", "iCloud Passwords");

        Assert.Equal(["iCloud", "iCloud Passwords"], new PackagedAppScanner(source).Scan().Items.Select(a => a.Name));
    }

    [Fact]
    public void RepeatedAumid_AppearsOnce()
    {
        var source = new FakePackagedAppSource()
            .Package(CalcFamily)
            .Item(CalcAumid, "Calculator")
            .Item(CalcAumid.ToUpperInvariant(), "Calculator again");

        Assert.Equal("Calculator", Assert.Single(new PackagedAppScanner(source).Scan().Items).Name);
    }

    [Fact]
    public void TwoPackagesOfOneFamily_UseTheNewerInstall()
    {
        var older = new DateTimeOffset(2026, 1, 1, 0, 0, 0, TimeSpan.Zero);
        var newer = older.AddDays(30);
        var source = new FakePackagedAppSource()
            .Package(CalcFamily, older, "old")
            .Package(CalcFamily, newer, "new")
            .Package(CalcFamily, older, "older again")
            .Item(CalcAumid, "Calculator");

        var app = Assert.Single(new PackagedAppScanner(source).Scan().Items);

        Assert.Equal(newer, app.InstallDate);
        Assert.Equal("new", app.InstallFolder);
    }

    [Fact]
    public void BlankDisplayName_FallsBackToTheAppPartOfTheAumid()
    {
        var source = new FakePackagedAppSource().Package(CalcFamily).Item(CalcAumid, " ");

        Assert.Equal("App", Assert.Single(new PackagedAppScanner(source).Scan().Items).Name);
    }

    [Fact]
    public void EmptySource_GivesNoApps()
    {
        Assert.Empty(new PackagedAppScanner(new FakePackagedAppSource()).Scan().Items);
    }

    [Fact]
    public void CompleteSources_GiveACompleteScan()
    {
        var source = new FakePackagedAppSource().Package(CalcFamily).Item(CalcAumid, "Calculator");

        Assert.True(new PackagedAppScanner(source).Scan().IsComplete);
    }

    [Fact]
    public void FailedPackageQuery_IsIncomplete_AndKeepsWhatWasRead()
    {
        // e.g. the deployment service failed after listing Calculator's package.
        var source = new FakePackagedAppSource { PackagesComplete = false }
            .Package(CalcFamily)
            .Item(CalcAumid, "Calculator")
            .Item("Microsoft.WindowsTerminal_8wekyb3d8bbwe!App", "Terminal");

        var result = new PackagedAppScanner(source).Scan();

        Assert.False(result.IsComplete);
        Assert.Equal([CalcAumid], result.Items.Select(a => a.AppId));
    }

    [Fact]
    public void FailedPackageQueryWithNothingRead_IsIncompleteAndEmpty()
    {
        var source = new FakePackagedAppSource { PackagesComplete = false }.Item(CalcAumid, "Calculator");

        var result = new PackagedAppScanner(source).Scan();

        Assert.False(result.IsComplete);
        Assert.Empty(result.Items);
    }

    [Fact]
    public void BrokenAppsFolderEnumeration_IsIncomplete()
    {
        var source = new FakePackagedAppSource { ItemsComplete = false }.Package(CalcFamily).Item(CalcAumid, "Calculator");

        var result = new PackagedAppScanner(source).Scan();

        Assert.False(result.IsComplete);
        Assert.Single(result.Items);
    }

    [Fact]
    public void EmptyButCompleteSources_AreComplete()
    {
        // No packaged apps at all is a real answer, not a failure.
        Assert.True(new PackagedAppScanner(new FakePackagedAppSource()).Scan().IsComplete);
    }

    [Theory]
    [InlineData("Family_pub!App", "Family_pub")]
    [InlineData("Microsoft.Windows.Explorer", null)]
    [InlineData(@"C:\Python314\python.exe", null)]
    [InlineData("!App", null)]
    [InlineData("Family_pub!", null)]
    [InlineData("", null)]
    public void TryGetPackageFamily_SplitsAtTheBang(string aumid, string? expected)
    {
        Assert.Equal(expected, PackagedAppScanner.TryGetPackageFamily(aumid));
    }
}
