namespace OttoStart.Takeover;

/// <summary>
/// The mouse half of the Start-button takeover (handoff §8): pure, called from the low-level mouse hook. A left button
/// down on a Start button is swallowed and toggles; its matching up is swallowed too. Everything else passes (the right
/// button keeps the Win+X menu). Input Otto Start injected itself passes untouched. Not thread-safe: the hook thread only.
/// </summary>
public sealed class StartClickFilter
{
    private bool _swallowUp;
    private bool _onTaskbar;

    public HookDecision OnLeftDown(int x, int y, bool ours, StartButtonMap map)
    {
        if (ours || !map.IsOnStartButton(x, y))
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
