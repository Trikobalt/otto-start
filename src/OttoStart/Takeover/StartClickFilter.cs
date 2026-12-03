namespace OttoStart.Takeover;

/// <summary>
/// The mouse half of the Start-button takeover (handoff §8): pure, called from the low-level mouse hook. A left button
/// down on a Start button is swallowed and toggles; its matching up is swallowed too. Everything else passes (the right
/// button keeps the Win+X menu). Input Otto Start injected itself passes untouched. A click on the Start button's
/// rectangle while another window covers the taskbar there (a full-screen Remote Desktop, game or video) passes too.
/// Not thread-safe: the hook thread only.
/// </summary>
public sealed class StartClickFilter
{
    private readonly Func<int, int, bool> _taskbarIsAt;
    private bool _swallowUp;
    private bool _onTaskbar;

    /// <param name="taskbarIsAt">Is the taskbar the window under this point? Asked only for a down on a Start button.
    /// Default: always.</param>
    public StartClickFilter(Func<int, int, bool>? taskbarIsAt = null) => _taskbarIsAt = taskbarIsAt ?? ((_, _) => true);

    public HookDecision OnLeftDown(int x, int y, bool ours, StartButtonMap map)
    {
        if (ours || !map.IsOnStartButton(x, y) || !_taskbarIsAt(x, y))
            return HookDecision.Pass;
        _swallowUp = true;
        return new HookDecision(true, Toggle: TakeoverTrigger.StartButtonClick);
    }

    public HookDecision OnLeftUp(bool ours)
    {
        if (ours || !_swallowUp)
            return HookDecision.Pass;
        _swallowUp = false;
        return HookDecision.SwallowOnly;
    }

    /// <summary>
    /// A mouse move (always passes). Returns true when the pointer has just come onto a taskbar: the caller asks the
    /// locator for fresh Start-button rectangles (a centred taskbar moves its Start button as app buttons come and go).
    /// </summary>
    public bool OnMove(int x, int y, StartButtonMap map)
    {
        var on = map.IsOnTaskbar(x, y);
        var entered = on && !_onTaskbar;
        _onTaskbar = on;
        return entered;
    }
}
