using System.Windows;
using OttoStart.Host;

namespace OttoStart.Preferences;

/// <summary>
/// Owns the one settings window: <see cref="Show"/> opens it, or activates it if it is already open (single instance).
/// The sign-in toggle is read from the registry each time the window is created. UI thread.
/// </summary>
public sealed class SettingsWindowController
{
    private readonly AppSettings _settings;
    private readonly StartupRegistration _startup;
    private readonly Logger _log;
    private SettingsWindow? _window;

    public SettingsWindowController(AppSettings settings, StartupRegistration startup, Logger log)
    {
        _settings = settings;
        _startup = startup;
        _log = log;
    }

    /// <summary>A window is open.</summary>
    public bool IsOpen => _window is not null;

    public void Show()
    {
        if (_window is { } open)
        {
            if (open.WindowState == WindowState.Minimized)
                open.WindowState = WindowState.Normal;
            open.Activate();
            return;
        }

        var window = new SettingsWindow(new SettingsViewModel(_settings, _startup, _log));
        window.Closed += (_, _) => _window = null;
        _window = window;
        window.Show();
        window.Activate();
    }

    /// <summary>The app is exiting: closes the window (a pending slider change is saved).</summary>
    public void Close() => _window?.Close();
}
