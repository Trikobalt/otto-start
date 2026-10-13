using System.IO;
using OttoStart.Actions;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;
using OttoStart.Host;
using OttoStart.Icons;
using OttoStart.Tests.Icons;
using OttoStart.ViewModels;

namespace OttoStart.Tests.Actions;

/// <summary>The popups wired to the real model and system actions (fake shell and power), as the app does.</summary>
public sealed class PopupActionsTests : IDisposable
{
    private static readonly AppEntry Shortcut = new()
    {
        AppId = @"c:\apps\tool.exe", Name = "Tool", InstallDate = DateTimeOffset.UtcNow.AddHours(-1),
        ShortcutPath = @"C:\Start Menu\Programs\Tool.lnk", TargetPath = @"C:\apps\tool.exe",
    };

    /// <summary>Records closes; <see cref="OpenCount"/> can be bumped to simulate a reopen during an action.</summary>
    private sealed class FakePanel : IPanelCloser
    {
        public List<string> Closes { get; } = [];

        public Action? OnClose { get; set; }

        public int OpenCount { get; set; } = 1;

        public void CloseAfterAction(string reason)
        {
            Closes.Add(reason);
            OnClose?.Invoke();
        }
    }

    private readonly TempFolder _dir = new();
    private readonly FakeShell _shell = new();
    private readonly FakePower _power = new();
    private readonly FakePanel _panel = new();
    private readonly StateStore _store;
    private readonly AppModel _model;
    private readonly PopupActions _actions;
    private readonly PopupViewModel _popups;
    private Func<Action, Task> _runShellCall = Synchronous;

    public PopupActionsTests()
    {
        var log = new Logger(Path.Combine(_dir.Path, "log.txt"));
        _store = new StateStore(Path.Combine(_dir.Path, "state.json"));
        _model = new AppModel(_store, TimeProvider.System, log);
        var system = new SystemActions(_shell, _power, _model, log) { RunShellCall = a => _runShellCall(a) };
        _actions = new PopupActions(_model, system, log) { Panel = _panel };
        _popups = new PopupViewModel(_actions);
    }

    public void Dispose() => _dir.Dispose();

    private static Task Synchronous(Action action)
    {
        action();
        return Task.CompletedTask;
    }

    private static AppIcon Icon(AppEntry app, double dip, double scale) => new(app.AppId, IconCache.PixelSize(dip, scale));

    private static AppItemViewModel Item(AppEntry app) => new ListAppViewModel(app, app.Name, false, 28, 1, Icon, _ => { });

    private StartState Saved() => new StateStore(_store.FilePath).Load().State;

    private void Load()
    {
        _model.AdoptLoad(_store.Load());
        _model.AdoptInventory(new AppInventory([Shortcut], isComplete: true));
    }

    private void Run(string label) =>
        Assert.IsType<PopupMenuViewModel>(_popups.Content).Find(label)!.Command.Execute(null);

    [Fact]
    public void Pin_IsSaved_AndRemovesTheAppFromNewlyInstalledAtOnce()
    {
        Load();
        var newly = new NewlyInstalledViewModel(Icon, _ => Task.CompletedTask);
        _model.Changed += () => newly.Update(_model.State, _model.Inventory, true, TimeProvider.System);
        newly.Update(_model.State, _model.Inventory, true, TimeProvider.System);
        var cell = Assert.Single(newly.Items);

        _popups.OpenForApp(cell);
        Run(PopupViewModel.PinLabel);

        Assert.Empty(newly.Items);
        Assert.False(newly.HasItems);
        Assert.True(Saved().IsPinned(Shortcut.AppId));
        Assert.Empty(_panel.Closes); // pinning keeps the menu open
    }

    [Fact]
    public void Rename_IsSaved_AndReset_IsSaved()
    {
        Load();
        _popups.OpenForApp(Item(Shortcut));
        Run(PopupViewModel.RenameLabel);
        var rename = Assert.IsType<RenameViewModel>(_popups.Content);
        rename.Text = "Hammer";
        rename.Save();
        Assert.Equal("Hammer", Saved().DisplayName(Shortcut));

        _popups.OpenForApp(Item(Shortcut));
        Run(PopupViewModel.RenameLabel);
        Assert.IsType<RenameViewModel>(_popups.Content).ResetCommand.Execute(null);
        Assert.False(Saved().HasRename(Shortcut.AppId));
    }

    [Fact]
    public void BeforeTheStateIsLoaded_NothingCanBeChanged()
    {
        Assert.False(_actions.CanEditState);
        _popups.OpenForApp(Item(Shortcut));
        Run(PopupViewModel.PinLabel);

        Assert.False(_model.State.IsPinned(Shortcut.AppId));
        Assert.False(File.Exists(_store.FilePath));
    }

    [Fact]
    public void RunAsAdministrator_Success_ClosesThePanel_AndRecordsTheLaunch()
    {
        Load();
        _popups.OpenForApp(Item(Shortcut));
        Run(PopupViewModel.RunAsAdministratorLabel);

        Assert.Equal([$"open runas {Shortcut.ShortcutPath}"], _shell.Calls);
        Assert.Equal(["run as administrator"], _panel.Closes);
        Assert.True(Saved().IsLaunched(Shortcut.AppId));
    }

    [Fact]
    public void RunAsAdministrator_Cancelled_KeepsThePanelOpen()
    {
        Load();
        _shell.FailOpen.Add(Shortcut.ShortcutPath!);
        _popups.OpenForApp(Item(Shortcut));
        Run(PopupViewModel.RunAsAdministratorLabel);

        Assert.Empty(_panel.Closes);
        Assert.False(_model.State.IsLaunched(Shortcut.AppId));
    }

    [Fact]
    public async Task OpenFileLocation_PanelReopenedMeanwhile_DoesNotCloseTheNewOpen()
    {
        Load();
        var release = new TaskCompletionSource();
        _runShellCall = async action =>
        {
            await release.Task;
            action();
        };
        _popups.OpenForApp(Item(Shortcut));
        Run(PopupViewModel.OpenFileLocationLabel);
        _panel.OpenCount++; // closed and opened again while Explorer was starting
        release.SetResult();
        await Task.Yield();

        Assert.Equal([$"explorer /select,\"{Shortcut.ShortcutPath}\""], _shell.Calls);
        Assert.Empty(_panel.Closes);
    }

    [Fact]
    public void OpenFileLocation_Success_ClosesThePanel()
    {
        Load();
        _popups.OpenForApp(Item(Shortcut));
        Run(PopupViewModel.OpenFileLocationLabel);
        Assert.Equal(["open file location"], _panel.Closes);
    }

    [Theory]
    [InlineData(PopupViewModel.SignOutLabel, "signout")]
    [InlineData(PopupViewModel.SleepLabel, "sleep")]
    [InlineData(PopupViewModel.RestartLabel, "restart")]
    [InlineData(PopupViewModel.ShutDownLabel, "shutdown")]
    public void Power_ClosesThePanelThenRunsTheCommand_WithoutConfirmation(string label, string call)
    {
        Load();
        var order = new List<string>();
        _panel.OnClose = () => order.Add($"close, power calls so far: {_power.Calls.Count}");

        _popups.TogglePower();
        Run(label);
        order.Add($"after: {string.Join(",", _power.Calls)}");

        Assert.Equal([call], _power.Calls);
        Assert.Equal(["close, power calls so far: 0", $"after: {call}"], order);
        Assert.False(_popups.IsOpen);
    }

    [Fact]
    public void Power_Failure_IsLogged_NotThrown()
    {
        Load();
        _power.Fail = true;
        _popups.TogglePower();
        Run(PopupViewModel.ShutDownLabel);
        Assert.Equal(["shutdown"], _power.Calls);
    }
}
