using OttoStart.Core.Inventory;
using OttoStart.Host;

namespace OttoStart.Tests.Host;

public class InventoryDiffTests
{
    private static readonly DateTimeOffset Day1 = new(2026, 10, 1, 0, 0, 0, TimeSpan.Zero);

    private static AppEntry App(string id, string? folder = null, string? icon = null, DateTimeOffset? installed = null) => new()
    {
        AppId = id, Name = id, FolderName = folder, IconPath = icon, InstallDate = installed ?? Day1,
        ShortcutPath = $@"C:\sm\{id}.lnk",
    };

    private static AppInventory Inv(params AppEntry[] apps) => new(apps, isComplete: true);

    [Fact]
    public void FromNotScanned_EverythingIsAdded()
    {
        var diff = InventoryDiff.Compute(AppInventory.NotScanned, Inv(App("a"), App("b")));
        Assert.Equal(["a", "b"], diff.Added.Select(a => a.AppId));
        Assert.Empty(diff.Removed);
        Assert.Empty(diff.Changed);
    }

    [Fact]
    public void SameInventory_IsEmpty() =>
        Assert.True(InventoryDiff.Compute(Inv(App("a")), Inv(App("a"))).IsEmpty);

    [Fact]
    public void RenameOrFolderMove_IsNotAnIconChange()
    {
        var diff = InventoryDiff.Compute(Inv(App("a")), Inv(App("a", folder: "Tools") with { Name = "Other" }));
        Assert.True(diff.IsEmpty);
    }

    [Fact]
    public void IconOrDateChange_IsAChange_AndRemovalsAreListed()
    {
        var diff = InventoryDiff.Compute(
            Inv(App("a"), App("b"), App("c")),
            Inv(App("a", icon: @"C:\x.ico"), App("b", installed: Day1.AddDays(3)), App("d")));
        Assert.Equal(["a", "b"], diff.Changed.Select(a => a.AppId));
        Assert.Equal(["c"], diff.Removed);
        Assert.Equal(["d"], diff.Added.Select(a => a.AppId));
    }
}
