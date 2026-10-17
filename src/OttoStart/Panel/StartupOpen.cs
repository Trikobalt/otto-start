namespace OttoStart.Panel;

/// <summary>
/// Whether and when the menu opens after a start by the taskbar launcher (<see cref="Host.OpenMenuSwitch"/>, DECISIONS
/// 2026-10-17). Pure; the caller supplies the facts on every relevant event and acts on the answer.
/// <list type="bullet">
/// <item>It opens once the panel is warmed up and its content is ready (state loaded, first scan done), so the first frame
/// isn't an empty menu, or after <see cref="Timeout"/> at the latest, whatever is ready then.</item>
/// <item>A click that opened the menu meanwhile (the controller's open count is above zero) drops it.</item>
/// <item>If the foreground window at that moment is not the one at start-up (Otto clicked into another app while Otto
/// Start was starting), it is dropped too: the click used up the launcher's foreground grant, so the menu would open
/// inactive over that app (DECISIONS 2026-10-17 "Round 2 review fixes: orchestrator calls").</item>
/// <item>It decides once: after <see cref="StartupOpenAction.Open"/> or a skip, every call answers
/// <see cref="StartupOpenAction.Wait"/>.</item>
/// </list>
/// </summary>
/// <param name="foregroundAtStart">The foreground window when Otto Start started (zero if there was none).</param>
public sealed class StartupOpen(IntPtr foregroundAtStart)
{
    /// <summary>The longest the menu waits for its content before it opens anyway.</summary>
    public static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    /// <summary>Not decided yet.</summary>
    public bool IsPending { get; private set; } = true;

    /// <param name="warmedUp">The panel's warm-up render is done.</param>
    /// <param name="contentReady">The state is loaded and the first scan adopted.</param>
    /// <param name="timedOut"><see cref="Timeout"/> has passed since start-up.</param>
    /// <param name="opensSoFar">How often the menu has been opened (<c>PanelController.OpenCount</c>).</param>
    /// <param name="foregroundNow">The foreground window now.</param>
    public StartupOpenAction Decide(bool warmedUp, bool contentReady, bool timedOut, int opensSoFar, IntPtr foregroundNow)
    {
        if (!IsPending)
            return StartupOpenAction.Wait;
        if (opensSoFar > 0)
            return Finish(StartupOpenAction.SkipOpenedByClick);
        if (!timedOut && !(warmedUp && contentReady))
            return StartupOpenAction.Wait;
        return Finish(foregroundNow == foregroundAtStart ? StartupOpenAction.Open : StartupOpenAction.SkipForegroundChanged);
    }

    private StartupOpenAction Finish(StartupOpenAction action)
    {
        IsPending = false;
        return action;
    }
}
