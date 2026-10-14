using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

/// <summary>DECISIONS 2026-10-13, "Hide uninstaller shortcuts, like Windows".</summary>
public sealed class UninstallerFilterTests : IDisposable
{
    private readonly StartMenuFixture _fx = new();

    public void Dispose() => _fx.Dispose();

    private AppInventory Scan() => new StartMenuScanner(_fx.Roots).Scan();

    [Theory]
    [InlineData(@"C:\Program Files\App\unins000.exe")]
    [InlineData(@"C:\Program Files\App\UNINS001.EXE")]
    [InlineData(@"C:\Program Files\App\uninst.exe")]
    [InlineData(@"C:\Program Files\App\Uninstaller.exe")]
    [InlineData(@"C:\Program Files\App\Uninstall App.exe")]
    [InlineData(@"""C:\Program Files\App\unins000.exe""")]
    public void UninstallerTargetFileName_IsAnUninstaller(string target)
    {
        Assert.True(UninstallerFilter.IsUninstaller(["App"], target, null));
    }

    [Theory]
    [InlineData(@"C:\Program Files\App\app.exe")]
    [InlineData(@"C:\Program Files\App\unins000.dat")]
    [InlineData(@"C:\Program Files\App\uninstall.txt")]
    [InlineData(@"C:\Program Files\App\Manual.pdf")]
    [InlineData(@"C:\Program Files\App\Readme.txt")]
    [InlineData(@"C:\Program Files\Uninstall\app.exe")]
    [InlineData(@"C:\Program Files\App\installer.exe")]
    [InlineData(@"C:\Program Files\App\AppUninstall.exe")]
    [InlineData(@"C:\Program Files (x86)\Wise\FooProgramUninstaller.exe")]
    [InlineData(null)]
    [InlineData("")]
    public void OrdinaryTargets_AreNotUninstallers(string? target)
    {
        Assert.False(UninstallerFilter.IsUninstaller(["App"], target, "/x"));
    }

    [Theory]
    [InlineData("/x {11111111-2222-3333-4444-555555555555}")]
    [InlineData("/X{11111111-2222-3333-4444-555555555555}")]
    [InlineData("-x {11111111-2222-3333-4444-555555555555}")]
    [InlineData("/qb /x app.msi")]
    [InlineData("/uninstall {11111111-2222-3333-4444-555555555555}")]
    [InlineData("-Uninstall app.msi")]
    public void MsiexecWithRemovalSwitch_IsAnUninstaller(string arguments)
    {
        Assert.True(UninstallerFilter.IsUninstaller(["App"], @"%SystemRoot%\System32\msiexec.exe", arguments));
        Assert.True(UninstallerFilter.IsUninstaller(["App"], @"C:\WINDOWS\system32\MsiExec.exe", arguments));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("/i {11111111-2222-3333-4444-555555555555}")]
    [InlineData("/fa app.msi")]
    [InlineData(@"/i C:\x\app.msi")]
    [InlineData("/update patch.msp")]
    public void MsiexecWithoutRemovalSwitch_IsNotAnUninstaller(string? arguments)
    {
        Assert.False(UninstallerFilter.IsUninstaller(["App"], @"C:\Windows\System32\msiexec.exe", arguments));
    }

    [Fact]
    public void RemovalSwitch_OnlyCountsForMsiexec()
    {
        Assert.False(UninstallerFilter.IsUninstaller(["App"], @"C:\Tools\app.exe", "/x"));
    }

    [Theory]
    [InlineData("Uninstall App")]
    [InlineData("uninstall")]
    [InlineData("UNINSTALL")]
    [InlineData("Uninstaller")]
    [InlineData("  Uninstall App")]
    public void NameStartingWithUninstall_IsAnUninstaller(string name)
    {
        Assert.True(UninstallerFilter.IsUninstaller([name], @"C:\Program Files\App\app.exe", null));
        Assert.True(UninstallerFilter.IsUninstaller(["App", name], null, null));
    }

    [Theory]
    [InlineData("App Manual")]
    [InlineData("Readme")]
    [InlineData("App Website")]
    [InlineData("App Installer")]
    [InlineData("Uninstal")]
    [InlineData("Install App")]
    [InlineData("App uninstall")]
    [InlineData("Foo Program Uninstaller")]
    public void OtherNames_AreNotUninstallers(string name)
    {
        Assert.False(UninstallerFilter.IsUninstaller([name, null], @"C:\Program Files\App\app.exe", null));
    }

    [Fact]
    public void Scan_HidesShortcutToUninsExe()
    {
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\App.lnk", _fx.Target("app.exe"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Remove App.lnk", _fx.Target("unins000.exe"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Remove Tool.lnk", _fx.Target("uninst.exe"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Remove Other.lnk", _fx.Target("Uninstaller.exe"));

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("App", app.Name);
    }

    [Fact]
    public void Scan_HidesMsiexecRemovalShortcut_KeepsRepair()
    {
        var msiexec = _fx.Target("msiexec.exe");
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Remove.lnk", msiexec, "/x {11111111-2222-3333-4444-555555555555}");
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Remove too.lnk", msiexec, "/X{11111111-2222-3333-4444-555555555555}");
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Repair.lnk", msiexec, "/fa {11111111-2222-3333-4444-555555555555}");

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("Repair", app.Name);
    }

    [Fact]
    public void Scan_HidesShortcutNamedUninstall_IncludingAdvertisedAndUrl()
    {
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Uninstall App.lnk", _fx.Target("helper.exe"));
        _fx.CreateAdvertisedLink(_fx.CommonRoot, @"Vendor\Uninstall Feature.lnk");
        _fx.WriteFile(_fx.UserRoot, @"Steam\Uninstall Game.url", "[InternetShortcut]\nURL=steam://uninstall/1\n");
        _fx.WriteFile(_fx.UserRoot, @"Steam\Game.url", "[InternetShortcut]\nURL=steam://rungameid/1\n");

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("Game", app.Name);
    }

    [Fact]
    public void Scan_HidesShortcutWhoseLocalizedNameSaysUninstall()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, @"Vendor\remove.lnk", _fx.Target("helper.exe"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\App.lnk", _fx.Target("app.exe"));
        var folder = Path.GetDirectoryName(lnk)!;
        _fx.WriteFile(_fx.CommonRoot, @"Vendor\desktop.ini",
            "[.ShellClassInfo]\r\n[LocalizedFileNames]\r\nremove.lnk=Uninstall Vendor App\r\n");
        File.SetAttributes(folder, File.GetAttributes(folder) | FileAttributes.ReadOnly);

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("App", app.Name);
    }

    [Fact]
    public void Scan_HidesShortcutWhoseFileNameSaysUninstall_EvenIfLocalizedOtherwise()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, @"Vendor\Uninstall.lnk", _fx.Target("helper.exe"));
        var folder = Path.GetDirectoryName(lnk)!;
        _fx.WriteFile(_fx.CommonRoot, @"Vendor\desktop.ini",
            "[.ShellClassInfo]\r\n[LocalizedFileNames]\r\nUninstall.lnk=Programm entfernen\r\n");
        File.SetAttributes(folder, File.GetAttributes(folder) | FileAttributes.ReadOnly);

        Assert.Empty(Scan().Apps);
    }

    [Fact]
    public void Scan_KeepsManualReadmeAndWebsiteShortcuts()
    {
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\App.lnk", _fx.Target("app.exe"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Uninstall App.lnk", _fx.Target("unins000.exe"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\App Manual.lnk", _fx.Target("Manual.pdf"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Readme.lnk", _fx.Target("readme.txt"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Help.lnk", _fx.Target("help.chm"));
        _fx.WriteFile(_fx.CommonRoot, @"Vendor\Store Page.url", "[InternetShortcut]\nURL=steam://store/1\n");

        var folder = Assert.Single(Scan().Folders);

        Assert.Equal(["App", "App Manual", "Help", "Readme", "Store Page"], folder.Apps.Select(a => a.Name));
    }

    [Fact]
    public void Scan_KeepsUninstallerApp_WhoseNameOnlyContainsUninstall()
    {
        _fx.CreateLink(_fx.CommonRoot, @"Foo Program Uninstaller\Foo Program Uninstaller.lnk",
            _fx.Target("FooProgramUninstaller.exe"));

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("Foo Program Uninstaller", app.Name);
    }

    [Fact]
    public void Scan_FolderWithOnlyAnUninstaller_IsHidden()
    {
        _fx.CreateLink(_fx.CommonRoot, @"Gone\Uninstall Gone.lnk", _fx.Target("unins000.exe"));
        _fx.CreateLink(_fx.CommonRoot, @"Kept\App.lnk", _fx.Target("app.exe"));

        var folder = Assert.Single(Scan().Folders);

        Assert.Equal("Kept", folder.Name);
    }

    [Fact]
    public void Scan_DoesNotTouchUninstallerShortcutFiles()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, @"Vendor\Uninstall App.lnk", _fx.Target("unins000.exe"));
        var before = File.ReadAllBytes(lnk);
        var written = File.GetLastWriteTimeUtc(lnk);

        Scan();

        Assert.True(File.Exists(lnk));
        Assert.Equal(before, File.ReadAllBytes(lnk));
        Assert.Equal(written, File.GetLastWriteTimeUtc(lnk));
    }
}
