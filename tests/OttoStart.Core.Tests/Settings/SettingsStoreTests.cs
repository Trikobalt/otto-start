using System.Text;
using OttoStart.Core.Settings;
using Model = OttoStart.Core.Settings.Settings;

namespace OttoStart.Core.Tests.Settings;

public sealed class SettingsStoreTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "ottostart-settings-" + Guid.NewGuid().ToString("N"));

    private string FilePath => Path.Combine(_dir, "settings.json");

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (DirectoryNotFoundException) { }
    }

    private static Model Parse(string json) => SettingsStore.Parse(Encoding.UTF8.GetBytes(json));

    [Fact]
    public void Defaults_MatchTheSchema()
    {
        var d = Model.Default;

        Assert.False(d.ReplaceStartButton);
        Assert.False(d.StartAtSignIn);
        Assert.Equal(8, d.PinnedColumns);
        Assert.Equal(4, d.PinnedRowsMax);
        Assert.Equal(75, d.MenuHeightPercent);
        Assert.Equal(MenuPosition.Left, d.Position);
    }

    [Fact]
    public void Load_MissingFile_GivesDefaults_AndCreatesNothing()
    {
        var store = new SettingsStore(FilePath);

        Assert.Equal(Model.Default, store.Load());
        Assert.False(Directory.Exists(_dir));
    }

    [Fact]
    public void SaveThenLoad_RoundTrips()
    {
        var store = new SettingsStore(FilePath);
        var settings = new Model
        {
            ReplaceStartButton = true,
            StartAtSignIn = true,
            PinnedColumns = 6,
            PinnedRowsMax = 2,
            MenuHeightPercent = 60,
            Position = MenuPosition.Center,
        };

        Assert.True(store.Save(settings));

        Assert.Equal(settings, new SettingsStore(FilePath).Load());
        var text = File.ReadAllText(FilePath);
        Assert.Contains("\"version\": 1", text);
        Assert.Contains("\"position\": \"center\"", text);
    }

    [Fact]
    public void Save_IsAtomic_LeavesNoTempFile_AndReplacesTheOldFile()
    {
        var store = new SettingsStore(FilePath);
        store.Save(new Model { PinnedColumns = 5 });
        store.Save(new Model { PinnedColumns = 7 });

        Assert.False(File.Exists(FilePath + ".tmp"));
        Assert.Equal(7, store.Load().PinnedColumns);
    }

    [Fact]
    public void Save_WhenTheFileIsLocked_ReturnsFalse_AndKeepsTheOldFile()
    {
        var store = new SettingsStore(FilePath);
        store.Save(new Model { PinnedColumns = 5 });

        // A reader holding the file without sharing blocks the rename over it.
        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.False(store.Save(new Model { PinnedColumns = 7 }));
        }

        Assert.Equal(5, store.Load().PinnedColumns);
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Fact]
    public void Load_WhenTheFileIsLocked_GivesDefaultsAndDisablesSavesForThisStore()
    {
        var store = new SettingsStore(FilePath);
        var saved = new Model { PinnedColumns = 5 };
        Assert.True(store.Save(saved));

        using (new FileStream(FilePath, FileMode.Open, FileAccess.Read, FileShare.None))
            Assert.Equal(Model.Default, store.Load());

        Assert.False(store.Save(new Model { PinnedColumns = 7 }));
        Assert.Equal(saved, new SettingsStore(FilePath).Load());
        Assert.False(File.Exists(FilePath + ".tmp"));
    }

    [Theory]
    [InlineData("")]
    [InlineData("not json")]
    [InlineData("{\"version\": 1,")]
    [InlineData("[1, 2]")]
    [InlineData("null")]
    public void Load_CorruptFile_GivesDefaults(string content)
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, content);

        Assert.Equal(Model.Default, new SettingsStore(FilePath).Load());
    }

    [Fact]
    public void Load_CorruptFile_IsReplacedByTheNextSave()
    {
        Directory.CreateDirectory(_dir);
        File.WriteAllText(FilePath, "garbage");
        var store = new SettingsStore(FilePath);
        store.Load();

        Assert.True(store.Save(new Model { PinnedColumns = 6 }));

        Assert.Equal(6, store.Load().PinnedColumns);
    }

    [Theory]
    [InlineData(2, 4)]
    [InlineData(4, 4)]
    [InlineData(9, 8)]
    [InlineData(-1, 4)]
    [InlineData(int.MaxValue, 8)]
    public void PinnedColumns_AreClamped(int value, int expected) =>
        Assert.Equal(expected, Parse($"{{\"pinnedColumns\": {value}}}").PinnedColumns);

    [Theory]
    [InlineData(0, 1)]
    [InlineData(3, 3)]
    [InlineData(6, 5)]
    public void PinnedRowsMax_IsClamped(int value, int expected) =>
        Assert.Equal(expected, Parse($"{{\"pinnedRowsMax\": {value}}}").PinnedRowsMax);

    [Theory]
    [InlineData(10, 50)]
    [InlineData(50, 50)]
    [InlineData(73, 75)]   // off the step: nearest step of 5
    [InlineData(90, 90)]
    [InlineData(100, 90)]
    public void MenuHeightPercent_IsClampedToTheStep(int value, int expected) =>
        Assert.Equal(expected, Parse($"{{\"menuHeightPercent\": {value}}}").MenuHeightPercent);

    [Fact]
    public void WrongTypes_FallBackFieldByField()
    {
        var s = Parse("""
            {"replaceStartButton": "yes", "startAtSignIn": true, "pinnedColumns": "7", "pinnedRowsMax": 2.4,
             "menuHeightPercent": null, "position": "middle"}
            """);

        Assert.False(s.ReplaceStartButton);
        Assert.True(s.StartAtSignIn);
        Assert.Equal(8, s.PinnedColumns);
        Assert.Equal(2, s.PinnedRowsMax);
        Assert.Equal(75, s.MenuHeightPercent);
        Assert.Equal(MenuPosition.Left, s.Position);
    }

    [Fact]
    public void MissingFields_AndUnknownFields_AreIgnored()
    {
        var s = Parse("{\"pinnedColumns\": 5, \"somethingNew\": [1]}");

        Assert.Equal(5, s.PinnedColumns);
        Assert.Equal(75, s.MenuHeightPercent);
    }

    [Fact]
    public void Position_IsCaseInsensitive() =>
        Assert.Equal(MenuPosition.Center, Parse("{\"position\": \"Center\"}").Position);

    [Theory]
    [InlineData(8, 4)]
    [InlineData(7, 3)]
    [InlineData(6, 3)]
    [InlineData(5, 2)]
    [InlineData(4, 2)]
    public void NewlyInstalledCells_IsHalfTheColumnsRoundedDown(int columns, int cells) =>
        Assert.Equal(cells, new Model { PinnedColumns = columns }.NewlyInstalledCells);

    [Fact]
    public void Save_ClampsOutOfRangeValues()
    {
        var store = new SettingsStore(FilePath);
        store.Save(new Model { PinnedColumns = 99, MenuHeightPercent = 5 });

        var loaded = store.Load();
        Assert.Equal(8, loaded.PinnedColumns);
        Assert.Equal(50, loaded.MenuHeightPercent);
    }
}
