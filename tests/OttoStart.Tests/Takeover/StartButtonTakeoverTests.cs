using System.IO;
using OttoStart.Host;
using OttoStart.Takeover;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Takeover;

/// <summary>Hooks follow the setting. A fake stands in for the real hooks: nothing is installed or injected.</summary>
public sealed class StartButtonTakeoverTests : IDisposable
{
    private readonly TempFolder _dir = new();
    private readonly Logger _log;
    private readonly List<FakeHooks> _installed = [];
    private readonly List<Action> _posted = [];
    private readonly List<(TakeoverTrigger, (int X, int Y)?)> _toggles = [];
    private bool _failInstall;
    private Action<TakeoverTrigger, (int X, int Y)?>? _callback;

    public StartButtonTakeoverTests() => _log = new Logger(Path.Combine(_dir.Path, "log.txt"));

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Off_InstallsNothing()
    {
        var takeover = Create();
        takeover.Apply(false);
        Assert.Empty(_installed);
        Assert.False(takeover.IsInstalled);
    }

    [Fact]
    public void On_Installs_Once_Off_Removes_On_Again_Reinstalls()
    {
        var takeover = Create();
        takeover.Apply(true);
        takeover.Apply(true);
        Assert.Single(_installed);
        Assert.True(takeover.IsInstalled);

        takeover.Apply(false);
        Assert.True(_installed[0].Disposed);
        Assert.False(takeover.IsInstalled);

        takeover.Apply(true);
        Assert.Equal(2, _installed.Count);
        Assert.False(_installed[1].Disposed);

        var log = File.ReadAllText(_log.FilePath);
        Assert.Contains("hooks installed", log);
        Assert.Contains("hooks removed", log);
    }

    [Fact]
    public void Dispose_RemovesHooks_AndLaterApplyDoesNothing()
    {
        var takeover = Create();
        takeover.Apply(true);
        takeover.Dispose();
        Assert.True(_installed[0].Disposed);
        takeover.Apply(true);
        Assert.Single(_installed);
        takeover.Dispose();
    }

    [Fact]
    public void InstallFailure_IsLogged_AndRetriedOnTheNextChange()
    {
        _failInstall = true;
        var takeover = Create();
        takeover.Apply(true);
        Assert.False(takeover.IsInstalled);
        Assert.Contains("could not be installed", File.ReadAllText(_log.FilePath));

        _failInstall = false;
        takeover.Apply(false);
        takeover.Apply(true);
        Assert.True(takeover.IsInstalled);
    }

    [Fact]
    public void HookToggle_IsPostedToTheUiThread_WithItsPoint()
    {
        var takeover = Create();
        takeover.Apply(true);
        _callback!(TakeoverTrigger.StartButtonClick, (20, 1410));
        _callback!(TakeoverTrigger.LoneWin, null);
        Assert.Empty(_toggles); // only posted so far
        RunPosted();
        Assert.Equal([(TakeoverTrigger.StartButtonClick, (20, 1410)), (TakeoverTrigger.LoneWin, ((int, int)?)null)], _toggles);
    }

    [Fact]
    public void ToggleArrivingAfterRemoval_IsDropped()
    {
        var takeover = Create();
        takeover.Apply(true);
        _callback!(TakeoverTrigger.CtrlEsc, null);
        takeover.Apply(false);
        RunPosted();
        Assert.Empty(_toggles);
    }

    private StartButtonTakeover Create() => new(
        toggle =>
        {
            if (_failInstall)
                return null;
            _callback = toggle;
            var hooks = new FakeHooks();
            _installed.Add(hooks);
            return hooks;
        },
        _posted.Add,
        (trigger, at) => _toggles.Add((trigger, at)),
        _log);

    private void RunPosted()
    {
        foreach (var action in _posted.ToArray())
            action();
        _posted.Clear();
    }

    private sealed class FakeHooks : IStartButtonHooks
    {
        public bool Disposed { get; private set; }

        public void Dispose() => Disposed = true;
    }
}
