using System.Security;
using System.Windows.Input;
using System.Windows.Threading;
using OttoStart.Core.Settings;
using OttoStart.Host;
using OttoStart.ViewModels;

namespace OttoStart.Preferences;

/// <summary>
/// The settings window's state (README round 3 section 7). Every change is applied and saved at once through
/// <see cref="AppSettings"/> (the menu reads it when it next opens); the height slider's save is debounced by 300 ms.
/// "Start Otto Start when I sign in" reads and writes the real Run value (<see cref="StartupRegistration"/>, overrides
/// round 3 #2), never settings.json. UI thread.
/// </summary>
public sealed class SettingsViewModel : ObservableObject
{
    /// <summary>How long the height slider waits for the value to settle before saving.</summary>
    public static readonly TimeSpan SliderDelay = TimeSpan.FromMilliseconds(300);

    private readonly AppSettings _settings;
    private readonly StartupRegistration _startup;
    private readonly Logger _log;
    private DispatcherTimer? _timer;
    private bool _loading;
    private bool _replaceStartButton;
    private bool _startAtSignIn;
    private int _pinnedColumns;
    private int _pinnedRowsMax;
    private int _menuHeightPercent;
    private MenuPosition _position;

    public SettingsViewModel(AppSettings settings, StartupRegistration startup, Logger log)
    {
        _settings = settings;
        _startup = startup;
        _log = log;
        RestoreDefaultsCommand = new RelayCommand(RestoreDefaults);
        Reload();
    }

    public ICommand RestoreDefaultsCommand { get; }

    public bool ReplaceStartButton
    {
        get => _replaceStartButton;
        set
        {
            if (Set(ref _replaceStartButton, value))
                Commit();
        }
    }

    public bool StartAtSignIn
    {
        get => _startAtSignIn;
        set
        {
            if (_startAtSignIn == value)
                return;
            if (!_loading && !ApplyStartup(value))
            {
                // The registry write failed: show the real state again (also re-binds the toggle).
                _startAtSignIn = ReadStartup();
                OnPropertyChanged();
                return;
            }

            _startAtSignIn = value;
            OnPropertyChanged();
            Commit();
        }
    }

    public int PinnedColumns
    {
        get => _pinnedColumns;
        set
        {
            if (Set(ref _pinnedColumns, Math.Clamp(value, Settings.MinColumns, Settings.MaxColumns)))
                Commit();
        }
    }

    public int PinnedRowsMax
    {
        get => _pinnedRowsMax;
        set
        {
            if (Set(ref _pinnedRowsMax, Math.Clamp(value, Settings.MinRows, Settings.MaxRows)))
                Commit();
        }
    }

    /// <summary>Menu height in % of the work area; the slider's value (saved 300 ms after the last change).</summary>
    public int MenuHeightPercent
    {
        get => _menuHeightPercent;
        set
        {
            if (!Set(ref _menuHeightPercent, Math.Clamp(value, Settings.MinHeightPercent, Settings.MaxHeightPercent)) || _loading)
                return;
            Timer.Stop();
            Timer.Start();
        }
    }

    /// <summary>Selected index of the Position drop-down: 0 = Left, 1 = Centered.</summary>
    public int PositionIndex
    {
        get => _position == MenuPosition.Center ? 1 : 0;
        set
        {
            var next = value == 1 ? MenuPosition.Center : MenuPosition.Left;
            if (!Set(ref _position, next, nameof(PositionIndex)))
                return;
            Commit();
        }
    }

    /// <summary>The Position drop-down's items, in <see cref="PositionIndex"/> order.</summary>
    public IReadOnlyList<string> Positions { get; } = ["Left", "Centered"];

    /// <summary>
    /// Loads every value: the settings in force, and the sign-in toggle from the registry (the user may have switched it off
    /// in Task Manager). The window calls this when it opens.
    /// </summary>
    public void Reload()
    {
        _loading = true;
        try
        {
            var s = _settings.Current;
            ReplaceStartButton = s.ReplaceStartButton;
            StartAtSignIn = ReadStartup();
            PinnedColumns = s.PinnedColumns;
            PinnedRowsMax = s.PinnedRowsMax;
            MenuHeightPercent = s.MenuHeightPercent;
            PositionIndex = s.Position == MenuPosition.Center ? 1 : 0;
        }
        finally
        {
            _loading = false;
        }

        // The mirror in settings.json follows the registry.
        if (_settings.Current.StartAtSignIn != _startAtSignIn)
            _settings.Update(_settings.Current with { StartAtSignIn = _startAtSignIn });
    }

    /// <summary>Saves a pending slider change now (the window closes).</summary>
    public void Flush()
    {
        if (_timer is not { IsEnabled: true })
            return;
        _timer.Stop();
        Commit();
    }

    private DispatcherTimer Timer
    {
        get
        {
            if (_timer is not null)
                return _timer;
            _timer = new DispatcherTimer { Interval = SliderDelay };
            _timer.Tick += (_, _) =>
            {
                _timer.Stop();
                Commit();
            };
            return _timer;
        }
    }

    private void Commit()
    {
        if (_loading)
            return;
        _settings.Update(new Settings
        {
            ReplaceStartButton = _replaceStartButton,
            StartAtSignIn = _startAtSignIn,
            PinnedColumns = _pinnedColumns,
            PinnedRowsMax = _pinnedRowsMax,
            MenuHeightPercent = _menuHeightPercent,
            Position = _position,
        });
    }

    /// <summary>Every setting back to its default, applied at once. The sign-in toggle is the registry's: it stays as it is.</summary>
    private void RestoreDefaults()
    {
        _timer?.Stop();
        var d = Settings.Default;
        _loading = true;
        try
        {
            ReplaceStartButton = d.ReplaceStartButton;
            PinnedColumns = d.PinnedColumns;
            PinnedRowsMax = d.PinnedRowsMax;
            MenuHeightPercent = d.MenuHeightPercent;
            PositionIndex = d.Position == MenuPosition.Center ? 1 : 0;
        }
        finally
        {
            _loading = false;
        }

        Commit();
    }

    private bool ReadStartup()
    {
        try
        {
            return _startup.IsEnabled;
        }
        catch (Exception ex) when (ex is System.IO.IOException or UnauthorizedAccessException or SecurityException)
        {
            _log.Error("Could not read the startup registration", ex);
            return false;
        }
    }

    private bool ApplyStartup(bool enable) => enable ? _startup.Register(_log) : _startup.Unregister(_log);
}
