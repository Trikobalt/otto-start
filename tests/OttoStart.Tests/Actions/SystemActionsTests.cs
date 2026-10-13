using System.IO;
using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Host;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Actions;

public sealed class SystemActionsTests : IDisposable
{
    private static readonly AppEntry Shortcut = new()
    {
        AppId = @"c:\apps\tool.exe", Name = "Tool", InstallDate = default,
        ShortcutPath = @"C:\ProgramData\Microsoft\Windows\Start Menu\Programs\Tool.lnk", TargetPath = @"C:\apps\tool.exe",
    };

    private static readonly AppEntry UrlApp = new()
    {
        AppId = "steam://rungameid/1", Name = "Game", InstallDate = default,
        ShortcutPath = @"C:\Users\x\Start Menu\Programs\Steam\Game.url", Url = "steam://rungameid/1",
    };

    private static readonly AppEntry Packaged = new()
    {
        AppId = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", Name = "Calculator", InstallDate = default,
        IsPackaged = true, AppUserModelId = "Microsoft.WindowsCalculator_8wekyb3d8bbwe!App",
        InstallFolder = @"C:\Program Files\WindowsApps\Microsoft.WindowsCalculator_11.0_x64__8wekyb3d8bbwe",
    };

    private readonly TempFolder _dir = new();
    private readonly FakeShell _shell = new();
    private readonly FakePower _power = new();
    private readonly Logger _log;
    private readonly StateStore _store;
    private readonly AppModel _model;
    private readonly SystemActions _actions;

    public SystemActionsTests()
    {
        _log = new Logger(Path.Combine(_dir.Path, "log.txt"));
        _store = new StateStore(Path.Combine(_dir.Path, "state.json"));
        _model = new AppModel(_store, TimeProvider.System, _log);
        _model.AdoptLoad(_store.Load());
        _actions = new SystemActions(_shell, _power, _model, _log) { RunShellCall = Synchronous };
    }

    public void Dispose() => _dir.Dispose();

    private static Task Synchronous(Action action)
    {
        action();
        return Task.CompletedTask;
    }

    private bool SavedAsLaunched(string appId) => new StateStore(_store.FilePath).Load().State.IsLaunched(appId);

    private string LogText => File.ReadAllText(_log.FilePath);

    [Fact]
    public async Task Launch_Shortcut_ShellExecutesTheLnk_RecordsAndSaves()
    {
        Assert.True(await _actions.LaunchAsync(Shortcut));
        Assert.Equal([$"open - {Shortcut.ShortcutPath}"], _shell.Calls);
        Assert.True(_model.State.IsLaunched(Shortcut.AppId));
        Assert.True(SavedAsLaunched(Shortcut.AppId));
    }

    [Fact]
    public async Task Launch_Url_ShellExecutesTheUrlFile()
    {
        Assert.True(await _actions.LaunchAsync(UrlApp));
        Assert.Equal([$"open - {UrlApp.ShortcutPath}"], _shell.Calls);
        Assert.True(SavedAsLaunched(UrlApp.AppId));
    }

    [Fact]
    public async Task Launch_Failure_IsLoggedNotThrown_AndNotRecorded()
    {
        _shell.FailOpen.Add(Shortcut.ShortcutPath!);
        Assert.False(await _actions.LaunchAsync(Shortcut));
        Assert.False(_model.State.IsLaunched(Shortcut.AppId));
        Assert.False(File.Exists(_store.FilePath)); // nothing changed, nothing saved
        Assert.Contains("ERROR Launch \"Tool\"", LogText);
    }

    [Fact]
    public async Task Launch_Packaged_Activates()
    {
        Assert.True(await _actions.LaunchAsync(Packaged));
        Assert.Equal([$"activate {Packaged.AppUserModelId}"], _shell.Calls);
        Assert.True(SavedAsLaunched(Packaged.AppId));
    }

    [Fact]
    public async Task Launch_Packaged_FallsBackToExplorerAppsFolder_WithoutRecording()
    {
        _shell.FailActivate.Add(Packaged.AppUserModelId!);
        Assert.True(await _actions.LaunchAsync(Packaged));
        Assert.Equal([$"activate {Packaged.AppUserModelId}", $@"explorer shell:AppsFolder\{Packaged.AppUserModelId}"], _shell.Calls);
        Assert.False(_model.State.IsLaunched(Packaged.AppId)); // explorer starting proves nothing
        Assert.False(File.Exists(_store.FilePath));
        Assert.Contains("via explorer (fallback, unverified)", LogText);
    }

    [Fact]
    public async Task Launch_Packaged_BothFail_ReturnsFalse()
    {
        _shell.FailActivate.Add(Packaged.AppUserModelId!);
        _shell.FailExplorer = true;
        Assert.False(await _actions.LaunchAsync(Packaged));
        Assert.False(_model.State.IsLaunched(Packaged.AppId));
    }

    [Fact]
    public async Task Launch_NothingToLaunch_ReturnsFalse()
    {
        var app = new AppEntry { AppId = "x", Name = "X", InstallDate = default };
        Assert.False(await _actions.LaunchAsync(app));
        Assert.Empty(_shell.Calls);
    }

    [Fact]
    public async Task RunAsAdministrator_UsesRunasVerb_AndRecords()
    {
        Assert.True(await _actions.RunAsAdministratorAsync(Shortcut));
        Assert.Equal([$"open runas {Shortcut.ShortcutPath}"], _shell.Calls);
        Assert.True(SavedAsLaunched(Shortcut.AppId));
    }

    [Fact]
    public async Task RunAsAdministrator_UacCancelled_IsLoggedAndNotRecorded()
    {
        _shell.FailOpen.Add(Shortcut.ShortcutPath!);
        Assert.False(await _actions.RunAsAdministratorAsync(Shortcut));
        Assert.False(_model.State.IsLaunched(Shortcut.AppId));
        Assert.Contains("Run as administrator \"Tool\"", LogText);
    }

    [Fact]
    public async Task RunAsAdministrator_NotForPackagedOrUrl()
    {
        Assert.False(SystemActions.CanRunAsAdministrator(Packaged));
        Assert.False(SystemActions.CanRunAsAdministrator(UrlApp));
        Assert.True(SystemActions.CanRunAsAdministrator(Shortcut));
        Assert.False(await _actions.RunAsAdministratorAsync(Packaged));
        Assert.Empty(_shell.Calls);
    }

    [Fact]
    public async Task OpenFileLocation_Shortcut_SelectsTheFile()
    {
        Assert.True(await _actions.OpenFileLocationAsync(Shortcut));
        Assert.Equal([$"explorer /select,\"{Shortcut.ShortcutPath}\""], _shell.Calls);
        Assert.False(_model.State.IsLaunched(Shortcut.AppId));
    }

    [Fact]
    public async Task OpenFileLocation_Packaged_OpensInstallFolder()
    {
        Assert.True(await _actions.OpenFileLocationAsync(Packaged));
        Assert.Equal([$"explorer \"{Packaged.InstallFolder}\""], _shell.Calls);
    }

    [Fact]
    public async Task OpenFileLocation_PackagedWithoutFolder_NotAvailable()
    {
        var app = Packaged with { InstallFolder = null };
        Assert.False(SystemActions.CanOpenFileLocation(app));
        Assert.False(await _actions.OpenFileLocationAsync(app));
        Assert.Empty(_shell.Calls);
    }

    [Theory]
    [InlineData(PowerAction.SignOut, "signout")]
    [InlineData(PowerAction.Sleep, "sleep")]
    [InlineData(PowerAction.Restart, "restart")]
    [InlineData(PowerAction.ShutDown, "shutdown")]
    public void Power_RunsTheCommand_AfterSaving(PowerAction action, string call)
    {
        Assert.True(_actions.Power(action));
        Assert.Equal([call], _power.Calls);
        Assert.True(File.Exists(_store.FilePath));
    }

    [Fact]
    public void Power_Failure_ReturnsFalseAndLogs()
    {
        _power.Fail = true;
        Assert.False(_actions.Power(PowerAction.Restart));
        Assert.Contains("Power Restart failed", LogText);
    }

    [Fact]
    public async Task DefaultRunner_RunsOnAnStaThread_AndReportsFailures()
    {
        var shell = new ApartmentShell();
        var actions = new SystemActions(shell, _power, _model, _log);
        Assert.True(await actions.LaunchAsync(Shortcut));
        Assert.Equal(ApartmentState.STA, shell.Apartment);

        shell.Throw = true;
        Assert.False(await actions.LaunchAsync(UrlApp));
        Assert.False(_model.State.IsLaunched(UrlApp.AppId));
    }

    private sealed class ApartmentShell : IShellLauncher
    {
        public ApartmentState? Apartment { get; private set; }

        public bool Throw { get; set; }

        public void Open(string path, string? verb = null)
        {
            Apartment = Thread.CurrentThread.GetApartmentState();
            if (Throw)
                throw new System.ComponentModel.Win32Exception(2);
        }

        public void Activate(string appUserModelId) => throw new NotSupportedException();

        public void Explorer(string arguments) => throw new NotSupportedException();
    }
}
