using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

public class AppInventoryTests
{
    private static AppEntry App(string id, string name, string? folder = null) => new()
    {
        AppId = id,
        Name = name,
        FolderName = folder,
        InstallDate = DateTimeOffset.UnixEpoch,
    };

    [Fact]
    public void DuplicateAppIds_KeepTheFirstEntry()
    {
        var inventory = new AppInventory([App("a", "First", "Tools"), App("A", "Second")], isComplete: true);

        var app = Assert.Single(inventory.Apps);
        Assert.Equal("First", app.Name);
        Assert.Equal("Tools", app.FolderName);
    }

    [Fact]
    public void FoldersMergeCaseInsensitively_FirstSpellingWins()
    {
        var inventory = new AppInventory([App("1", "B", "Tools"), App("2", "A", "TOOLS")], isComplete: true);

        var folder = Assert.Single(inventory.Folders);
        Assert.Equal("Tools", folder.Name);
        Assert.Equal(["A", "B"], folder.Apps.Select(a => a.Name));
        Assert.All(inventory.Apps, a => Assert.Equal("Tools", a.FolderName));
    }

    [Fact]
    public void SplitsFolderlessAppsAndSortsByName()
    {
        var inventory = new AppInventory([App("1", "zeta"), App("2", "Alpha"), App("3", "Mid", "Zed"), App("4", "x", "Ant")], isComplete: true);

        Assert.Equal(["Alpha", "zeta"], inventory.FolderlessApps.Select(a => a.Name));
        Assert.Equal(["Ant", "Zed"], inventory.Folders.Select(f => f.Name));
        Assert.Equal(["Alpha", "Mid", "x", "zeta"], inventory.Apps.Select(a => a.Name));
    }

    [Fact]
    public void SameNameDifferentApps_AreBothKept()
    {
        var inventory = new AppInventory([App("1", "Tool"), App("2", "Tool")], isComplete: true);

        Assert.Equal(2, inventory.Apps.Count);
    }

    [Fact]
    public void NotScanned_HasNothing_AndIsIncomplete()
    {
        Assert.Empty(AppInventory.NotScanned.Apps);
        Assert.Empty(AppInventory.NotScanned.Folders);
        Assert.False(AppInventory.NotScanned.IsComplete);
    }
}
