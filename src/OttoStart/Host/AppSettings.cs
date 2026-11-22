using OttoStart.Core.Settings;

namespace OttoStart.Host;

/// <summary>
/// The running app's settings: loaded once at start, kept in memory, saved on every change (settings.json, written
/// only by this process). The panel reads <see cref="Current"/> each time it opens; the settings window calls
/// <see cref="Update"/>. UI thread.
/// <para>Seam for round 3's Start-button takeover: <see cref="ReplaceStartButtonChanged"/> is raised whenever that
/// setting's value changes (the hooks install or remove themselves from it); <see cref="Changed"/> for any change.</para>
/// </summary>
public sealed class AppSettings
{
    private readonly SettingsStore _store;
    private readonly Logger _log;

    public AppSettings(SettingsStore store, Logger log)
    {
        _store = store;
        _log = log;
        Current = store.Load();
    }

    /// <summary>The settings now in force (always in range).</summary>
    public Settings Current { get; private set; }

    /// <summary>Any setting changed (new value). Raised after the change is applied and saved.</summary>
    public event Action<Settings>? Changed;

    /// <summary>"Replace the Windows Start button" changed (new value).</summary>
    public event Action<bool>? ReplaceStartButtonChanged;

    /// <summary>Applies and saves <paramref name="next"/> (clamped). A failed save is logged; the change still applies for this run.</summary>
    public void Update(Settings next)
    {
        next = next.Clamped();
        if (next == Current)
            return;
        var previous = Current;
        Current = next;
        if (!_store.Save(next))
            _log.Warn("Settings could not be saved");
        Changed?.Invoke(next);
        if (previous.ReplaceStartButton != next.ReplaceStartButton)
            ReplaceStartButtonChanged?.Invoke(next.ReplaceStartButton);
    }

    /// <summary>Restores every setting to its default (the Start-at-sign-in mirror is kept; the registry owns it).</summary>
    public void RestoreDefaults() => Update(Settings.Default with { StartAtSignIn = Current.StartAtSignIn });
}
