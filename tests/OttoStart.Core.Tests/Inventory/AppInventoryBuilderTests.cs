using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

public class AppInventoryBuilderTests
{
    private const string TerminalAumid = "Microsoft.WindowsTerminal_8wekyb3d8bbwe!App";

    private static AppEntry Shortcut(string id, string name, string? aumid = null, string? folder = null) => new()
    {
        AppId = id,
        Name = name,
        FolderName = folder,
        InstallDate = DateTimeOffset.UnixEpoch,
        ShortcutPath = $@"C:\Start\{name}.lnk",
        TargetPath = id,
        AppUserModelId = aumid,
    };

    private static AppEntry Packaged(string aumid, string name) => new()
    {
        AppId = aumid,
        Name = name,
        InstallDate = new DateTimeOffset(2026, 10, 3, 0, 0, 0, TimeSpan.Zero),
        IsPackaged = true,
        AppUserModelId = aumid,
        InstallFolder = @"C:\Program Files\WindowsApps\Terminal",
    };

    [Fact]
    public void PackagedAppsWithoutShortcuts_AreAddedAsFolderlessApps()
    {
        var inventory = AppInventoryBuilder.Merge(
            [Shortcut(@"c:\app.exe", "App")],
            [Packaged(TerminalAumid, "Terminal")]);

        Assert.Equal(["App", "Terminal"], inventory.FolderlessApps.Select(a => a.Name));
        Assert.True(inventory.Apps.Single(a => a.Name == "Terminal").IsPackaged);
    }

    [Fact]
    public void ShortcutWithAPackagedAumid_IsMergedIntoThePackagedApp()
    {
        var packaged = Packaged(TerminalAumid, "Terminal");

        var inventory = AppInventoryBuilder.Merge(
            [Shortcut(@"c:\wt.exe", "Windows Terminal", TerminalAumid)],
            [packaged]);

        Assert.Equal(packaged, Assert.Single(inventory.Apps));
    }

    [Fact]
    public void MergedApp_TakesTheShortcutsFolder()
    {
        var inventory = AppInventoryBuilder.Merge(
            [Shortcut(@"c:\wt.exe", "Windows Terminal", TerminalAumid, "Dev Tools")],
            [Packaged(TerminalAumid, "Terminal")]);

        var folder = Assert.Single(inventory.Folders);
        Assert.Equal("Dev Tools", folder.Name);
        var app = Assert.Single(folder.Apps);
        Assert.True(app.IsPackaged);
        Assert.Equal(TerminalAumid, app.AppId);
        Assert.Empty(inventory.FolderlessApps);
    }

    [Fact]
    public void SeveralShortcutsWithThePackagedAumid_AllMerge_FirstFolderWins()
    {
        var inventory = AppInventoryBuilder.Merge(
            [
                Shortcut(@"c:\a.exe", "A", TerminalAumid),
                Shortcut(@"c:\b.exe", "B", TerminalAumid, "First"),
                Shortcut(@"c:\c.exe", "C", TerminalAumid, "Second"),
            ],
            [Packaged(TerminalAumid, "Terminal")]);

        Assert.Equal("First", Assert.Single(inventory.Apps).FolderName);
    }

    [Fact]
    public void AumidMatch_IsCaseInsensitive()
    {
        var inventory = AppInventoryBuilder.Merge(
            [Shortcut(@"c:\wt.exe", "Windows Terminal", TerminalAumid.ToLowerInvariant())],
            [Packaged(TerminalAumid, "Terminal")]);

        Assert.Equal("Terminal", Assert.Single(inventory.Apps).Name);
    }

    [Fact]
    public void ShortcutWithADesktopAumid_IsNeverMerged()
    {
        var inventory = AppInventoryBuilder.Merge(
            [
                Shortcut(@"c:\chrome.exe", "Google Chrome", "Chrome"),
                Shortcut(@"c:\other\terminal.exe", "Terminal", "Contoso.Terminal"),
            ],
            [Packaged(TerminalAumid, "Terminal")]);

        Assert.Equal(3, inventory.Apps.Count);
        Assert.Equal(2, inventory.Apps.Count(a => a.Name == "Terminal"));
    }

    [Fact]
    public void Merge_CarriesTheCompletenessFlag()
    {
        Assert.True(AppInventoryBuilder.Merge([], []).IsComplete);
        Assert.False(AppInventoryBuilder.Merge([], [], isComplete: false).IsComplete);
    }

    [Theory]
    [InlineData(true, true, true, true)]
    [InlineData(false, true, true, false)]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, false)]
    public void Scan_IsCompleteOnlyIfBothScansAre(bool startMenuComplete, bool packagesComplete,
        bool itemsComplete, bool expected)
    {
        using var fx = new StartMenuFixture();
        fx.CreateLink(fx.CommonRoot, "App.lnk", fx.Target("app.exe"));
        IEnumerable<string> List(string root)
        {
            foreach (var file in Directory.EnumerateFiles(root))
                yield return file;
            if (!startMenuComplete)
                throw new DirectoryNotFoundException();
        }

        var source = new FakePackagedAppSource { PackagesComplete = packagesComplete, ItemsComplete = itemsComplete }
            .Package("Microsoft.WindowsTerminal_8wekyb3d8bbwe")
            .Item(TerminalAumid, "Terminal");

        var inventory = AppInventoryBuilder.Scan(new StartMenuScanner(fx.Roots, List), new PackagedAppScanner(source));

        Assert.Equal(expected, inventory.IsComplete);
        Assert.Equal(["App", "Terminal"], inventory.Apps.Select(a => a.Name));
    }

    [Fact]
    public void ShortcutsOnly_AreUnchanged()
    {
        var shortcuts = new[] { Shortcut(@"c:\a.exe", "A", "Chrome", "Web"), Shortcut(@"c:\b.exe", "B") };

        var inventory = AppInventoryBuilder.Merge(shortcuts, []);

        Assert.Equal(shortcuts, inventory.Apps);
    }
}
