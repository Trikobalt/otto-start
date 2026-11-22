using System.IO;
using OttoStart.Core.Settings;
using OttoStart.Host;
using OttoStart.Preferences;
using OttoStart.Tests.Host;
using OttoStart.Tests.Icons;
using Model = OttoStart.Core.Settings.Settings;

namespace OttoStart.Tests.Preferences;

/// <summary>AppSettings and the settings window's view model. Never touches the real settings.json or the real Run key.</summary>
public sealed class SettingsViewModelTests : IDisposable
{
    private const string Exe = @"C:\Test\OttoStart.exe";

    private readonly TempFolder _dir = new();
    private readonly FakeRunKey _run = new();

    public void Dispose() => _dir.Dispose();

    private string SettingsPath => Path.Combine(_dir.Path, "settings.json");

    private Logger Log => new(Path.Combine(_dir.Path, "log.txt"));

    private AppSettings NewSettings() => new(new SettingsStore(SettingsPath), Log);

    private SettingsViewModel NewViewModel(AppSettings settings) => new(settings, new StartupRegistration(_run, Exe), Log);

    [Fact]
    public void AppSettings_StartsWithDefaults_WhenThereIsNoFile()
    {
        Assert.Equal(Model.Default, NewSettings().Current);
        Assert.False(File.Exists(SettingsPath));
    }

    [Fact]
    public void AppSettings_Update_SavesAtOnce_RaisesChanged_AndIsReadBackNextTime()
    {
        var settings = NewSettings();
        var seen = new List<Model>();
        settings.Changed += seen.Add;

        settings.Update(settings.Current with { PinnedColumns = 6 });

        Assert.Equal(6, settings.Current.PinnedColumns);
        Assert.Single(seen);
        Assert.Equal(6, NewSettings().Current.PinnedColumns);
    }

    [Fact]
    public void AppSettings_Update_ClampsAndIgnoresNoChange()
    {
        var settings = NewSettings();
        var changes = 0;
        settings.Changed += _ => changes++;

        settings.Update(settings.Current with { PinnedColumns = 99 });
        settings.Update(settings.Current);

        Assert.Equal(8, settings.Current.PinnedColumns);
        Assert.Equal(0, changes); // 99 clamps to the default 8: nothing changed
    }

    [Fact]
    public void AppSettings_ReplaceStartButtonChanged_FiresOnlyWhenThatValueChanges()
    {
        var settings = NewSettings();
        var values = new List<bool>();
        settings.ReplaceStartButtonChanged += values.Add;

        settings.Update(settings.Current with { PinnedColumns = 5 });
        settings.Update(settings.Current with { ReplaceStartButton = true });
        settings.Update(settings.Current with { ReplaceStartButton = true, PinnedRowsMax = 2 });
        settings.Update(settings.Current with { ReplaceStartButton = false });

        Assert.Equal([true, false], values);
    }

    [Fact]
    public void AppSettings_SaveFailure_StillAppliesForThisRun()
    {
        var settings = NewSettings();
        Directory.CreateDirectory(SettingsPath); // a directory where the file should go: every save fails

        settings.Update(settings.Current with { PinnedColumns = 5 });

        Assert.Equal(5, settings.Current.PinnedColumns);
    }

    [Fact]
    public void ViewModel_ChangesApplyAndSaveAtOnce() => UiThread.Run(() =>
    {
        var settings = NewSettings();
        var vm = NewViewModel(settings);

        vm.PinnedColumns = 6;
        vm.PinnedRowsMax = 2;
        vm.PositionIndex = 1;
        vm.ReplaceStartButton = true;

        var saved = new SettingsStore(SettingsPath).Load();
        Assert.Equal(6, saved.PinnedColumns);
        Assert.Equal(2, saved.PinnedRowsMax);
        Assert.Equal(MenuPosition.Center, saved.Position);
        Assert.True(saved.ReplaceStartButton);
        Assert.Equal(saved, settings.Current);
    });

    [Fact]
    public void ViewModel_ValuesAreClampedToTheRanges() => UiThread.Run(() =>
    {
        var vm = NewViewModel(NewSettings());

        vm.PinnedColumns = 99;
        vm.PinnedRowsMax = 0;
        vm.MenuHeightPercent = 5;

        Assert.Equal(8, vm.PinnedColumns);
        Assert.Equal(1, vm.PinnedRowsMax);
        Assert.Equal(50, vm.MenuHeightPercent);
    });

    [Fact]
    public void ViewModel_HeightSlider_SavesAfterTheDebounce_OrOnFlush() => UiThread.Run(() =>
    {
        var settings = NewSettings();
        var vm = NewViewModel(settings);

        vm.MenuHeightPercent = 60;
        vm.MenuHeightPercent = 65;
        Assert.Equal(75, settings.Current.MenuHeightPercent); // not yet: the slider is still moving
        Assert.False(File.Exists(SettingsPath));

        Assert.True(UiThread.PumpUntil(() => settings.Current.MenuHeightPercent == 65, TimeSpan.FromSeconds(3)));
        Assert.Equal(65, new SettingsStore(SettingsPath).Load().MenuHeightPercent);

        vm.MenuHeightPercent = 80;
        vm.Flush();
        Assert.Equal(80, settings.Current.MenuHeightPercent);
    });

    [Fact]
    public void ViewModel_RestoreDefaults_AppliesEverythingAtOnce_AndKeepsTheSignInToggle() => UiThread.Run(() =>
    {
        var settings = NewSettings();
        _run.Values["OttoStart"] = "\"C:\\x\\OttoStart.exe\"";
        var vm = NewViewModel(settings);
        vm.PinnedColumns = 5;
        vm.PinnedRowsMax = 2;
        vm.MenuHeightPercent = 55;
        vm.Flush();
        vm.PositionIndex = 1;
        vm.ReplaceStartButton = true;

        vm.RestoreDefaultsCommand.Execute(null);

        Assert.Equal(settings.Current, new SettingsStore(SettingsPath).Load());
        Assert.Equal(8, vm.PinnedColumns);
        Assert.Equal(4, vm.PinnedRowsMax);
        Assert.Equal(75, vm.MenuHeightPercent);
        Assert.Equal(0, vm.PositionIndex);
        Assert.False(vm.ReplaceStartButton);
        Assert.Equal(75, settings.Current.MenuHeightPercent);
        Assert.True(vm.StartAtSignIn); // the registry owns this one
        Assert.True(_run.Values.ContainsKey("OttoStart"));
    });

    // ---- Start at sign-in: the real Run value, not settings.json ----------------------------------

    [Fact]
    public void SignIn_ReflectsTheRegistryWhenTheWindowOpens() => UiThread.Run(() =>
    {
        var settings = NewSettings();
        settings.Update(settings.Current with { StartAtSignIn = true }); // the mirror says on, the registry has nothing

        var vm = NewViewModel(settings);

        Assert.False(vm.StartAtSignIn);
        Assert.False(settings.Current.StartAtSignIn); // the mirror follows the registry
    });

    [Fact]
    public void SignIn_On_WritesTheRunValue_Off_RemovesIt() => UiThread.Run(() =>
    {
        var settings = NewSettings();
        var vm = NewViewModel(settings);

        vm.StartAtSignIn = true;

        Assert.Equal($"\"{Exe}\"", _run.Values["OttoStart"]);
        Assert.True(settings.Current.StartAtSignIn);

        vm.StartAtSignIn = false;

        Assert.Empty(_run.Values);
        Assert.False(settings.Current.StartAtSignIn);
    });

    [Fact]
    public void SignIn_WhenTheRegistryWriteFails_TheToggleShowsTheRealState() => UiThread.Run(() =>
    {
        var settings = NewSettings();
        var vm = NewViewModel(settings);
        _run.FailWith = new UnauthorizedAccessException();
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        vm.StartAtSignIn = true;

        Assert.False(vm.StartAtSignIn);
        Assert.Empty(_run.Values);
        Assert.False(settings.Current.StartAtSignIn);
        Assert.Contains(nameof(SettingsViewModel.StartAtSignIn), changed); // the toggle binds back to false
    });

    [Fact]
    public void SignIn_ValueOfAnotherCopy_CountsAsOn() => UiThread.Run(() =>
    {
        _run.Values["OttoStart"] = "\"C:\\other\\OttoStart.exe\"";

        Assert.True(NewViewModel(NewSettings()).StartAtSignIn);
    });

    [Fact]
    public void Positions_AreLeftAndCentered() => UiThread.Run(() =>
    {
        var vm = NewViewModel(NewSettings());

        Assert.Equal(["Left", "Centered"], vm.Positions);
        Assert.Equal(0, vm.PositionIndex);
    });
}
