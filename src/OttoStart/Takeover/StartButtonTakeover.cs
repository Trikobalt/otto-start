using OttoStart.Host;

namespace OttoStart.Takeover;

/// <summary>
/// "Replace the Windows Start button" (handoff §8): keeps the low-level hooks installed exactly while the setting is on
/// (<see cref="Apply"/> on start-up and on every change; removed on <see cref="Dispose"/>). The hooks report toggles on
/// their own thread; they are posted to the UI thread and passed on only while still installed. If the hooks can't be
/// installed the failure is logged and the setting stays as it is. UI thread.
/// </summary>
public sealed class StartButtonTakeover : IDisposable
{
    private readonly Func<Action<TakeoverTrigger, (int X, int Y)?>, IStartButtonHooks?> _install;
    private readonly Action<Action> _post;
    private readonly Action<TakeoverTrigger, (int X, int Y)?> _toggle;
    private readonly Logger _log;
    private IStartButtonHooks? _hooks;
    private bool _disposed;

    /// <param name="install">Installs the hooks with a toggle callback (called on the hook thread); null on failure.</param>
    /// <param name="post">Runs an action on the UI thread later (the dispatcher's BeginInvoke).</param>
    /// <param name="toggle">Toggles the menu (UI thread): the trigger, and the click point for a Start-button click.</param>
    public StartButtonTakeover(Func<Action<TakeoverTrigger, (int X, int Y)?>, IStartButtonHooks?> install, Action<Action> post,
        Action<TakeoverTrigger, (int X, int Y)?> toggle, Logger log)
    {
        _install = install;
        _post = post;
        _toggle = toggle;
        _log = log;
    }

    public bool IsInstalled => _hooks is not null;

    /// <summary>The setting's value now: installs or removes the hooks as needed.</summary>
    public void Apply(bool enabled)
    {
        if (_disposed)
            return;
        if (enabled && _hooks is null)
        {
            var hooks = _install(OnHookToggle);
            if (hooks is null)
            {
                _log.Warn("Start-button takeover: hooks could not be installed (the setting stays on; Windows keeps its Start button)");
                return;
            }

            _hooks = hooks;
            _log.Info("Start-button takeover: hooks installed");
        }
        else if (!enabled && _hooks is not null)
        {
            Remove();
        }
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        if (_hooks is not null)
            Remove();
        _disposed = true;
    }

    private void Remove()
    {
        var hooks = _hooks!;
        _hooks = null;
        hooks.Dispose();
        _log.Info("Start-button takeover: hooks removed");
    }

    /// <summary>Hook thread: only posts. A toggle posted just before the hooks were removed is dropped.</summary>
    private void OnHookToggle(TakeoverTrigger trigger, (int X, int Y)? at) =>
        _post(() =>
        {
            if (!_disposed && _hooks is not null)
                _toggle(trigger, at);
        });
}
