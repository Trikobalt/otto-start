using System.Security.AccessControl;
using System.Security.Cryptography;
using System.Security.Principal;
using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

public sealed class StartMenuScannerTests : IDisposable
{
    private readonly StartMenuFixture _fx = new();

    public void Dispose() => _fx.Dispose();

    private AppInventory Scan() => new StartMenuScanner(_fx.Roots).Scan();

    [Fact]
    public void RootLevelShortcut_BecomesFolderlessApp()
    {
        var target = _fx.Target("App.exe");
        var icon = _fx.Target("app.ico");
        var lnk = _fx.CreateLink(_fx.CommonRoot, "My App.lnk", target, "--fast", icon, 2);

        var app = Assert.Single(Scan().FolderlessApps);

        Assert.Equal(target.ToLowerInvariant() + " --fast", app.AppId);
        Assert.Equal("My App", app.Name);
        Assert.Null(app.FolderName);
        Assert.Equal(lnk, app.ShortcutPath);
        Assert.Equal(target, app.TargetPath, ignoreCase: true);
        Assert.Equal("--fast", app.Arguments);
        Assert.Equal(icon, app.IconPath, ignoreCase: true);
        Assert.Equal(2, app.IconIndex);
        Assert.Null(app.Url);
        Assert.Null(app.AppUserModelId);
        Assert.False(app.IsPackaged);
    }

    [Fact]
    public void ShortcutAppUserModelId_IsCarriedIntoTheEntry()
    {
        _fx.CreateLink(_fx.CommonRoot, "Tools\\App.lnk", _fx.Target("app.exe"), appUserModelId: "Contoso.App");

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("Contoso.App", app.AppUserModelId);
        Assert.False(app.IsPackaged);
    }

    [Fact]
    public void InstallDate_IsTheShortcutCreationTime()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"));
        var created = new DateTime(2026, 10, 9, 8, 30, 0, DateTimeKind.Utc);
        File.SetCreationTimeUtc(lnk, created);

        var app = Assert.Single(Scan().Apps);

        Assert.Equal(new DateTimeOffset(created), app.InstallDate);
    }

    [Fact]
    public void NestedShortcuts_AppearInTheirTopLevelFolder()
    {
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\App.lnk", _fx.Target("a.exe"));
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\Tools\Deep\Helper.lnk", _fx.Target("b.exe"));

        var folder = Assert.Single(Scan().Folders);

        Assert.Equal("Vendor", folder.Name);
        Assert.Equal(["App", "Helper"], folder.Apps.Select(a => a.Name));
        Assert.All(folder.Apps, a => Assert.Equal("Vendor", a.FolderName));
    }

    [Fact]
    public void SameNamedFoldersFromBothRoots_Merge()
    {
        _fx.CreateLink(_fx.CommonRoot, @"Tools\One.lnk", _fx.Target("one.exe"));
        _fx.CreateLink(_fx.UserRoot, @"tools\Two.lnk", _fx.Target("two.exe"));

        var folder = Assert.Single(Scan().Folders);

        Assert.Equal("Tools", folder.Name);
        Assert.Equal(["One", "Two"], folder.Apps.Select(a => a.Name));
    }

    [Fact]
    public void SameTargetInBothRoots_AppearsOnce_FirstRootWins()
    {
        var target = _fx.Target("app.exe");
        _fx.CreateLink(_fx.CommonRoot, @"Vendor\App.lnk", target);
        _fx.CreateLink(_fx.UserRoot, "App (user).lnk", target.ToUpperInvariant());

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("App", app.Name);
        Assert.Equal("Vendor", app.FolderName);
    }

    [Fact]
    public void SameTargetDifferentArguments_AreDistinctApps()
    {
        var target = _fx.Target("browser.exe");
        _fx.CreateLink(_fx.CommonRoot, "Browser.lnk", target);
        _fx.CreateLink(_fx.CommonRoot, "Browser (Work).lnk", target, "--profile Work");

        Assert.Equal(2, Scan().Apps.Count);
    }

    [Fact]
    public void DifferentAppsWithTheSameName_AreBothShown()
    {
        _fx.CreateLink(_fx.CommonRoot, @"Tools\Setup.lnk", _fx.Target("a.exe"));
        _fx.CreateLink(_fx.UserRoot, @"Tools\Setup.lnk", _fx.Target("b.exe"));

        var folder = Assert.Single(Scan().Folders);

        Assert.Equal(["Setup", "Setup"], folder.Apps.Select(a => a.Name));
    }

    [Fact]
    public void FoldersWithoutApps_AreDropped()
    {
        Directory.CreateDirectory(Path.Combine(_fx.CommonRoot, "Empty", "AlsoEmpty"));
        _fx.WriteFile(_fx.CommonRoot, @"JunkOnly\readme.txt", "hi");
        _fx.WriteFile(_fx.CommonRoot, @"JunkOnly\desktop.ini", "[.ShellClassInfo]");
        _fx.WriteBytes(_fx.UserRoot, @"BrokenOnly\Broken.lnk", ShortcutReaderTests.Garbage());
        _fx.CreateLink(_fx.CommonRoot, @"Real\App.lnk", _fx.Target("app.exe"));

        var folder = Assert.Single(Scan().Folders);

        Assert.Equal("Real", folder.Name);
    }

    [Fact]
    public void FolderWhoseOnlyAppIsADuplicate_IsDropped()
    {
        var target = _fx.Target("app.exe");
        _fx.CreateLink(_fx.CommonRoot, "App.lnk", target);
        _fx.CreateLink(_fx.UserRoot, @"Vendor\App.lnk", target);

        var inventory = Scan();

        Assert.Single(inventory.Apps);
        Assert.Empty(inventory.Folders);
    }

    [Fact]
    public void CorruptShortcuts_AreSkipped()
    {
        _fx.WriteBytes(_fx.CommonRoot, "Zero.lnk", []);
        _fx.WriteBytes(_fx.CommonRoot, "Garbage.lnk", ShortcutReaderTests.Garbage());
        _fx.WriteFile(_fx.CommonRoot, "Text.lnk", "not a shortcut");
        _fx.CreateLink(_fx.CommonRoot, "Good.lnk", _fx.Target("good.exe"));

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("Good", app.Name);
    }

    [Fact]
    public void ShortcutWithMissingTarget_IsKeptByTargetPath()
    {
        var missing = Path.Combine(_fx.Targets, "gone.exe");
        _fx.CreateLink(_fx.CommonRoot, "Gone.lnk", missing);

        var app = Assert.Single(Scan().Apps);

        Assert.Equal(missing.ToLowerInvariant(), app.AppId);
    }

    [Fact]
    public void JunkFiles_AreIgnored()
    {
        _fx.WriteFile(_fx.CommonRoot, "desktop.ini", "[.ShellClassInfo]");
        _fx.WriteFile(_fx.CommonRoot, "Readme.txt", "hi");
        _fx.WriteFile(_fx.CommonRoot, "Help.chm", "x");
        _fx.WriteFile(_fx.CommonRoot, "Tool.exe", "x");
        _fx.WriteFile(_fx.CommonRoot, "Store.appref-ms", "x");
        _fx.WriteFile(_fx.CommonRoot, "Docs.url", "[InternetShortcut]\nURL=https://example.com/docs\n");
        _fx.WriteFile(_fx.CommonRoot, "Site.url", "[InternetShortcut]\nURL=HTTP://example.com\n");
        _fx.WriteFile(_fx.CommonRoot, "Manual.url", "[InternetShortcut]\nURL=file:///C:/Program%20Files/App/manual.pdf\n");
        _fx.WriteFile(_fx.CommonRoot, "Mail.url", "[InternetShortcut]\nURL=mailto:support@example.com\n");
        _fx.WriteFile(_fx.CommonRoot, "Files.url", "[InternetShortcut]\nURL=ftp://ftp.example.com/\n");
        _fx.WriteFile(_fx.CommonRoot, "News.url", "[InternetShortcut]\nURL=news:comp.lang\n");
        _fx.WriteFile(_fx.CommonRoot, "Drive.url", "[InternetShortcut]\nURL=C:\\App\\manual.pdf\n");

        Assert.Empty(Scan().Apps);
    }

    [Fact]
    public void AppProtocolUrlShortcut_IsIncluded()
    {
        _fx.WriteFile(_fx.UserRoot, @"Steam\Captain of Industry.url",
            "[InternetShortcut]\nURL=steam://rungameid/1594320\nIconFile=C:\\Steam\\game.ico\nIconIndex=0\n");

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("steam://rungameid/1594320", app.AppId);
        Assert.Equal("steam://rungameid/1594320", app.Url);
        Assert.Equal("Captain of Industry", app.Name);
        Assert.Equal("Steam", app.FolderName);
        Assert.Null(app.TargetPath);
    }

    [Theory]
    [InlineData("steam://rungameid/1594320", true)]
    [InlineData("com.epicgames.launcher://apps/x?action=launch", true)]
    [InlineData("ms-settings:display", true)]
    [InlineData("http://example.com", false)]
    [InlineData("HTTPS://example.com", false)]
    [InlineData("file:///C:/x.pdf", false)]
    [InlineData("ftp://example.com", false)]
    [InlineData("mailto:a@example.com", false)]
    [InlineData("news:comp.lang", false)]
    [InlineData(@"C:\x.pdf", false)]
    [InlineData("no scheme here", false)]
    [InlineData(":nothing", false)]
    public void IsAppUrl_ExcludesWebAndDocumentSchemes(string url, bool expected)
    {
        Assert.Equal(expected, StartMenuScanner.IsAppUrl(url));
    }

    [Fact]
    public void FolderWithTrailingSpace_DoesNotAbortTheScan()
    {
        // The shell strips the trailing space, so it cannot name this folder; the scan must still
        // return the app (in the folder as named on disk) and the other apps.
        var folder = Path.Combine(_fx.UserRoot, "Vendor ");
        Directory.CreateDirectory(@"\\?\" + folder);
        File.WriteAllText(@"\\?\" + Path.Combine(folder, "Game.url"), "[InternetShortcut]\nURL=steam://run/1\n");
        _fx.CreateLink(_fx.CommonRoot, "Other.lnk", _fx.Target("other.exe"));

        var inventory = Scan();

        Assert.Equal(["Game", "Other"], inventory.Apps.Select(a => a.Name));
        Assert.Equal("steam://run/1", inventory.Apps[0].AppId);
        Assert.Equal("Vendor ", inventory.Apps[0].FolderName);
    }

    [Fact]
    public void AdvertisedShortcut_UsesItsPathRelativeToTheRoot()
    {
        _fx.CreateAdvertisedLink(_fx.CommonRoot, @"Office\Word.lnk");

        var app = Assert.Single(Scan().Apps);

        Assert.Equal(@"office\word.lnk", app.AppId);
        Assert.Null(app.TargetPath);
        Assert.Equal("Office", app.FolderName);
    }

    [Fact]
    public void AdvertisedShortcutAtTheSameRelativePathInBothRoots_AppearsOnce()
    {
        _fx.CreateAdvertisedLink(_fx.CommonRoot, @"Office\Word.lnk");
        _fx.CreateAdvertisedLink(_fx.UserRoot, @"Office\Word.lnk");
        _fx.CreateAdvertisedLink(_fx.UserRoot, @"Office\Excel.lnk");

        Assert.Equal(["Excel", "Word"], Scan().Apps.Select(a => a.Name));
    }

    [Fact]
    public void ShellItemShortcut_UsesItsRelativePath()
    {
        _fx.CreateLink(_fx.UserRoot, @"Odd\This PC.lnk", StartMenuFixture.ThisPc);
        _fx.CreateLink(_fx.UserRoot, @"Odd\Nothing.lnk", target: null);

        Assert.Equal(@"odd\this pc.lnk", Assert.Single(Scan().Apps).AppId);
    }

    [Fact]
    public void TargetWithEnvironmentVariable_IsExpanded()
    {
        const string variable = "OTTOSTART_TEST_TARGETS";
        var previous = Environment.GetEnvironmentVariable(variable);
        try
        {
            Environment.SetEnvironmentVariable(variable, _fx.Targets);
            _fx.Target("env.exe");
            _fx.CreateLink(_fx.CommonRoot, "Env.lnk", $@"%{variable}%\env.exe");

            var app = Assert.Single(Scan().Apps);

            Assert.Equal(Path.Combine(_fx.Targets, "env.exe").ToLowerInvariant(), app.AppId);
        }
        finally
        {
            Environment.SetEnvironmentVariable(variable, previous);
        }
    }

    [Fact]
    public void LocalizedNamesFromDesktopIni_AreUsed()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, @"Vendor\dfrgui.lnk", _fx.Target("dfrgui.exe"));
        var folder = Path.GetDirectoryName(lnk)!;
        _fx.WriteFile(_fx.CommonRoot, @"Vendor\desktop.ini",
            "[.ShellClassInfo]\r\nLocalizedResourceName=Vendor Tools\r\n[LocalizedFileNames]\r\ndfrgui.lnk=Defragment Drives\r\n");
        File.SetAttributes(folder, File.GetAttributes(folder) | FileAttributes.ReadOnly);

        var app = Assert.Single(Scan().Apps);

        Assert.Equal("Defragment Drives", app.Name);
        Assert.Equal("Vendor Tools", app.FolderName);
    }

    [Fact]
    public void MissingRoots_AreIgnored()
    {
        _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"));

        var inventory = new StartMenuScanner([Path.Combine(_fx.Base, "nope"), _fx.CommonRoot]).Scan();

        Assert.Single(inventory.Apps);
        // A root that does not exist (e.g. no per-user Programs folder) is complete and empty.
        Assert.True(inventory.IsComplete);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void BlankRoot_IsIncomplete_NotSkipped(string blank)
    {
        // A known folder Windows couldn't resolve must not look like "no apps there".
        _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"));

        var inventory = new StartMenuScanner([_fx.CommonRoot, blank]).Scan();

        Assert.Single(inventory.Apps);
        Assert.False(inventory.IsComplete);
    }

    [Fact]
    public void RootBecomingUnreadableDuringListing_IsIncomplete()
    {
        // The listing itself ignores an unreadable root, so the re-check afterwards must catch it.
        _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"));
        var root = new DirectoryInfo(_fx.CommonRoot);
        var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!,
            FileSystemRights.ListDirectory | FileSystemRights.ReadData, AccessControlType.Deny);
        var security = root.GetAccessControl();

        IEnumerable<string> ListThenLock(string r)
        {
            var files = Directory.EnumerateFiles(r).ToList();
            security.AddAccessRule(deny);
            root.SetAccessControl(security);
            return files;
        }

        try
        {
            var inventory = new StartMenuScanner([_fx.CommonRoot], ListThenLock).Scan();

            Assert.False(inventory.IsComplete);
        }
        finally
        {
            security.RemoveAccessRule(deny);
            root.SetAccessControl(security);
        }
    }

    [Fact]
    public void RootVanishingDuringListing_IsIncomplete()
    {
        _fx.CreateLink(_fx.UserRoot, "App.lnk", _fx.Target("app.exe"));

        IEnumerable<string> ListThenDelete(string r)
        {
            var files = Directory.EnumerateFiles(r).ToList();
            Directory.Delete(r, recursive: true);
            return files;
        }

        var inventory = new StartMenuScanner([_fx.UserRoot], ListThenDelete).Scan();

        Assert.False(inventory.IsComplete);
    }

    [Fact]
    public void MissingRootWithMissingParent_IsIncomplete()
    {
        // Not provably absent: e.g. the parent is on an offline share or an unmapped drive.
        _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"));

        var inventory = new StartMenuScanner([_fx.CommonRoot, Path.Combine(_fx.Base, "gone", "Programs")]).Scan();

        Assert.Single(inventory.Apps);
        Assert.False(inventory.IsComplete);
    }

    [Fact]
    public void RootThatIsAFile_IsIncomplete()
    {
        var file = _fx.WriteFile(_fx.Base, "Programs", "not a folder");

        var inventory = new StartMenuScanner([file]).Scan();

        Assert.Empty(inventory.Apps);
        Assert.False(inventory.IsComplete);
    }

    [Fact]
    public void UnreadableRoot_IsIncomplete()
    {
        // The review case: Directory.Exists returns false for an unreadable root, and the recursive
        // listing (IgnoreInaccessible) would silently list nothing. Neither may count as complete.
        _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"));
        _fx.CreateLink(_fx.UserRoot, "Mine.lnk", _fx.Target("mine.exe"));
        var user = new DirectoryInfo(_fx.UserRoot);
        var deny = new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!,
            FileSystemRights.ListDirectory | FileSystemRights.ReadData, AccessControlType.Deny);
        var security = user.GetAccessControl();
        security.AddAccessRule(deny);
        user.SetAccessControl(security);
        try
        {
            var inventory = Scan();

            Assert.Equal(["App"], inventory.Apps.Select(a => a.Name));
            Assert.False(inventory.IsComplete);
        }
        finally
        {
            security.RemoveAccessRule(deny);
            user.SetAccessControl(security);
        }
    }

    [Fact]
    public void RootExists_IsFalseOnlyForATrulyAbsentRoot()
    {
        Assert.True(StartMenuScanner.RootExists(_fx.CommonRoot));
        Assert.False(StartMenuScanner.RootExists(Path.Combine(_fx.Base, "nope")));
        Assert.Throws<DirectoryNotFoundException>(() => StartMenuScanner.RootExists(Path.Combine(_fx.Base, "a", "b")));
    }

    [Fact]
    public void NormalScan_IsComplete_EvenWithAnUnreadableShortcut()
    {
        _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"));
        _fx.WriteBytes(_fx.CommonRoot, "Corrupt.lnk", [1, 2, 3]);

        var inventory = Scan();

        Assert.Single(inventory.Apps);
        Assert.True(inventory.IsComplete);
    }

    [Theory]
    [InlineData(typeof(DirectoryNotFoundException))]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(IOException))]
    public void RootFailingMidListing_IsIncomplete_AndKeepsWhatWasListed(Type exceptionType)
    {
        var first = _fx.CreateLink(_fx.CommonRoot, "A.lnk", _fx.Target("a.exe"));
        _fx.CreateLink(_fx.CommonRoot, "B.lnk", _fx.Target("b.exe"));
        _fx.CreateLink(_fx.UserRoot, "C.lnk", _fx.Target("c.exe"));

        IEnumerable<string> List(string root)
        {
            if (root != _fx.CommonRoot)
            {
                foreach (var file in Directory.EnumerateFiles(root))
                    yield return file;
                yield break;
            }

            yield return first;
            throw (Exception)Activator.CreateInstance(exceptionType)!;
        }

        var inventory = new StartMenuScanner(_fx.Roots, List).Scan();

        Assert.False(inventory.IsComplete);
        Assert.Equal(["A", "C"], inventory.Apps.Select(a => a.Name));
    }

    [Fact]
    public void Scan_DoesNotModifyAnyFile()
    {
        _fx.CreateLink(_fx.CommonRoot, @"A\B\App.lnk", _fx.Target("app.exe"));
        _fx.CreateLink(_fx.CommonRoot, "Moved.lnk", Path.Combine(_fx.Targets, "moved-away.exe"));
        _fx.CreateAdvertisedLink(_fx.UserRoot, "Adv.lnk");
        _fx.WriteBytes(_fx.UserRoot, "Broken.lnk", ShortcutReaderTests.Garbage());
        _fx.WriteFile(_fx.UserRoot, "Game.url", "[InternetShortcut]\nURL=steam://run/1\n");
        var before = Snapshot();

        Scan();

        Assert.Equal(before, Snapshot());
    }

    [Fact]
    public void DefaultRoots_AreTheTwoStartMenuProgramsFolders()
    {
        var roots = StartMenuScanner.DefaultRoots();

        Assert.Equal(2, roots.Count);
        Assert.All(roots, r => Assert.EndsWith(@"Start Menu\Programs", r, StringComparison.OrdinalIgnoreCase));
    }

    private string Snapshot() => string.Join("\n",
        Directory.EnumerateFileSystemEntries(_fx.Base, "*", SearchOption.AllDirectories)
            .Order(StringComparer.Ordinal)
            .Select(p => File.Exists(p)
                ? $"{p}|{File.GetLastWriteTimeUtc(p):O}|{Convert.ToHexString(SHA256.HashData(File.ReadAllBytes(p)))}"
                : p));
}
