namespace OttoStart.Host;

/// <summary>
/// The toggle race (PLAN Risks): clicking the taskbar pin while the panel is open first deactivates
/// the panel, which hides it, and then the second process's signal arrives and would reopen it. The
/// panel calls <see cref="NoteDeactivateHide"/> when it hides because it lost activation; a toggle
/// signal within <see cref="Window"/> after that is swallowed ("stay closed"). UI thread.
/// </summary>
public sealed class ToggleGuard
{
    /// <summary>About 300 ms (PLAN Risks).</summary>
    public static readonly TimeSpan DefaultWindow = TimeSpan.FromMilliseconds(300);

    private readonly TimeProvider _clock;
    private long? _hiddenAt;

    public ToggleGuard(TimeProvider? clock = null, TimeSpan? window = null)
    {
        _clock = clock ?? TimeProvider.System;
        Window = window ?? DefaultWindow;
    }

    public TimeSpan Window { get; }

    /// <summary>The panel was just hidden because it was deactivated (not by Esc, a launch, or a toggle).</summary>
    public void NoteDeactivateHide() => _hiddenAt = _clock.GetTimestamp();

    /// <summary>
    /// Whether a toggle signal arriving now should toggle the panel. False (stay closed) if the panel was
    /// hidden by deactivation within <see cref="Window"/>. The mark is used up either way, so the next
    /// click toggles normally.
    /// </summary>
    public bool ShouldToggle()
    {
        var hiddenAt = _hiddenAt;
        _hiddenAt = null;
        return hiddenAt is not { } at || _clock.GetElapsedTime(at) > Window;
    }
}
