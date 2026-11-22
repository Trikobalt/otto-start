using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using OttoStart.Actions;
using OttoStart.Core.Settings;
using OttoStart.Host;
using OttoStart.Interop;
using OttoStart.Theme;
using OttoStart.ViewModels;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Panel;

/// <summary>
/// Shows, hides and places the panel (step 8). Owns the two windows, created once at start-up and only ever
/// hidden: <see cref="PanelWindow"/> (exactly the panel) and <see cref="ShadowWindow"/> (its click-through
/// shadow, which owns the panel window so the panel always stays above it). UI thread.
/// <list type="bullet">
/// <item>Open: on the monitor under the cursor (overrides #6), or at the launcher's click after a start by the launcher
/// (<see cref="OpenAtStart"/>), placed by <see cref="PanelPlacement"/> in that
/// monitor's physical pixels, activated, search field focused, 200 ms opening animation (skipped when
/// <see cref="SystemParameters.ClientAreaAnimation"/> is off).</item>
/// <item>Close: on a toggle, Deactivated, Esc, Alt+F4, or <see cref="CloseAfterLaunch"/>. The rules are in
/// <see cref="PanelToggle"/>.</item>
/// <item>The time from the toggle signal to the first rendered frame is logged on every open.</item>
/// <item>Esc (step 13, <see cref="EscapeOrder"/>): an open popup first, then a non-empty search is cleared, then the panel
/// closes.</item>
/// <item>Popups (step 11, <see cref="PopupController"/>): closing the
/// panel closes its popup; a popup taking activation does not close the panel (decided once the activation has
/// settled).</item>
/// <item>Dragging in Pinned (step 12) runs DoDragDrop's modal loop: a drag start closes any popup; no menu opens and Esc
/// only cancels the drag (<see cref="PanelWindow.IsDragging"/>); a deactivation during the drag is decided when it ends
/// (the menu closes then if the foreground went elsewhere).</item>
/// </list>
/// </summary>
public sealed class PanelController : IDisposable, IPanelCloser
{
    private static readonly Duration OpenDuration = new(TimeSpan.FromMilliseconds(200));
    private static readonly IntPtr HwndTopmost = new(-1);

    private readonly Logger _log;
    private readonly Func<long> _lastSignal;
    private readonly PanelToggle _toggle;
    private readonly Func<Settings> _settings;
    private readonly PanelWindow _panel;
    private readonly ShadowWindow _shadow;
    private readonly PopupController _popups;
    private MonitorSnapshot? _monitor;
    private (int X, int Y)? _openAt;
    private PanelGeometry? _geometry;
    private Settings _applied = Settings.Default;
    private bool _placing;
    private bool _sliding;
    private int _opening;
    private int _hiding;
    private readonly DragActivation _drag = new();
    private readonly ForegroundWatch _foregroundWatch;
    private readonly uint _ownProcessId = (uint)Environment.ProcessId;
    /// <summary>The panel (or one of our windows) has been the foreground window since this open.</summary>
    private bool _hadForeground;
    private bool _disposed;

    /// <param name="guard">The host's toggle-race guard; deactivate-hides are reported to it.</param>
    /// <param name="lastSignal">Timestamp of the latest toggle signal (<see cref="ResidentHost.LastSignalTimestamp"/>).</param>
    /// <param name="viewModel">The panel's view model (its sections are wired to the app's model by the caller).</param>
    /// <param name="popups">The popups' view model (right-click menu, rename, power menu).</param>
    /// <param name="settings">The settings in force; read every time the menu opens (layout settings apply to that open).</param>
    public PanelController(ToggleGuard guard, Logger log, Func<long> lastSignal, PanelViewModel viewModel, PopupViewModel popups,
        Func<Settings> settings)
    {
        _log = log;
        _settings = settings;
        _lastSignal = lastSignal;
        _toggle = new PanelToggle(guard);
        ViewModel = viewModel;

        _shadow = new ShadowWindow();
        _ = new System.Windows.Interop.WindowInteropHelper(_shadow).EnsureHandle();
        _panel = new PanelWindow { DataContext = ViewModel };
        _panel.SetOwner(_shadow.Handle);
        _ = new System.Windows.Interop.WindowInteropHelper(_panel).EnsureHandle();

        _popups = new PopupController(_panel, popups, log, () => Apply(_toggle.OnDeactivated(), "deactivated"));
        _panel.Deactivated += (_, _) =>
        {
            // During a drag: decided at its end (DragActivation). With a popup open, activation may just have moved to the
            // popup: decided once it has settled (PopupActivation).
            switch (_drag.OnDeactivated(_popups.IsOpen, _popups.IsCheckPending))
            {
                case DeactivationHandling.DeferToPopups:
                    _popups.OnDeactivated();
                    break;
                case DeactivationHandling.Close:
                    Apply(_toggle.OnDeactivated(), "deactivated");
                    break;
            }
        };
        _foregroundWatch = new ForegroundWatch(OnForegroundChanged);
        if (!_foregroundWatch.IsActive)
            log.Warn("Foreground watch: SetWinEventHook failed; the menu closes on Deactivated only");
        _panel.Activated += (_, _) => _hadForeground = true;
        _panel.DragStarted += () =>
        {
            if (_drag.OnDragStarted(_popups.IsOpen))
                popups.Close();
        };
        _panel.DragEnded += () =>
        {
            if (!_drag.OnDragEnded())
                return;
            _panel.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
            {
                var foreground = PopupActivation.Classify(GetForegroundWindow(), _popups.Handle, _panel.Handle);
                if (DragActivation.ShouldCloseAfterDrag(_toggle.IsOpen, foreground))
                    Apply(_toggle.OnDeactivated(), "deactivated during a drag");
            });
        };
        _panel.EscapePressed += () =>
        {
            switch (EscapeOrder.Decide(_popups.IsOpen, ViewModel.SearchText))
            {
                case EscapeAction.ClosePopup:
                    _popups.HandleEscape();
                    break;
                case EscapeAction.ClearSearch:
                    ViewModel.SearchText = "";
                    _panel.FocusSearch();
                    break;
                default:
                    Apply(_toggle.OnEscape(), "Esc");
                    break;
            }
        };
        _panel.DismissPopup = () =>
        {
            if (!_popups.IsOpen)
                return false;
            popups.Close();
            return true;
        };
        _panel.IsPopupOpen = () => _popups.IsOpen;
        _panel.ItemMenuRequested += (target, element, fromKeyboard) =>
        {
            if (_drag.AllowsMenus(_toggle.IsOpen))
                _popups.OpenMenu(target, element, fromKeyboard);
        };
        _panel.PowerClicked += fromKeyboard =>
        {
            if (_drag.AllowsMenus(_toggle.IsOpen))
                _popups.TogglePower(_panel.PowerButton, fromKeyboard);
        };
        _panel.SettingsRequested += () =>
        {
            // The menu closes, then the settings window opens (the menu is closed while that window is active).
            Apply(_toggle.OnLaunched(), "settings");
            OpenSettings?.Invoke();
        };
        _panel.WindowsStartRequested += () =>
        {
            Apply(_toggle.OnLaunched(), "Windows Start menu");
            // After the close has started: the real Start menu takes the foreground from the fading panel.
            _panel.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Background, () =>
            {
                if (!_disposed && StartMenu is { } startMenu && !startMenu.Open())
                    _log.Warn("Windows Start menu: Ctrl+Esc could not be sent");
            });
        };
        _panel.CloseRequested += () => Apply(_toggle.OnEscape(), "close request");
        _panel.DpiChanged += (_, e) =>
        {
            if (!PanelToggle.IsDpiChange(e.OldDpi.DpiScaleX, e.NewDpi.DpiScaleX))
                return;
            if (!_placing && _toggle.IsOpen && _monitor is { } monitor)
            {
                Place(ScreenQuery.Describe(monitor.Handle));
                _panel.FitPinnedRows();
                _log.Info($"Panel re-placed after a DPI change: {_monitor}");
            }
        };
    }

    public PanelViewModel ViewModel { get; }

    /// <summary>Opens the settings window (the strip's Settings button); set by the app.</summary>
    public Action? OpenSettings { get; set; }

    /// <summary>Opens the real Windows Start menu (the strip's "Windows Start menu" button); set by the app.</summary>
    public IWindowsStartMenu? StartMenu { get; set; }

    public bool IsOpen => _toggle.IsOpen;

    /// <summary>
    /// Counts the opens. A launch takes a moment; the caller compares this before and after, so a launch that
    /// finishes after the menu was closed and opened again doesn't close the new open.
    /// </summary>
    public int OpenCount { get; private set; }

    /// <summary>The warm-up render is done (<see cref="WarmUp"/>).</summary>
    public bool IsWarmedUp { get; private set; }

    /// <summary>Raised once, when the warm-up render is done.</summary>
    public event Action? WarmedUp;

    /// <summary>
    /// Renders the panel once, invisibly (opacity 0, not activated, then hidden again), so the first real
    /// open doesn't pay for creating the render target, loading fonts and building the visual tree.
    /// </summary>
    public void WarmUp()
    {
        _applied = _settings();
        Place(ScreenQuery.AtCursor());
        _panel.PanelRoot.Opacity = 0;
        _shadow.ShadowSource.Opacity = 0;
        _panel.ShowActivated = false;
        var watch = Stopwatch.StartNew();
        _panel.ContentRendered += OnWarmUpRendered;
        _shadow.Show();
        _panel.Show();

        void OnWarmUpRendered(object? sender, EventArgs e)
        {
            _panel.ContentRendered -= OnWarmUpRendered;
            _panel.ShowActivated = true;
            if (!_toggle.IsOpen)
            {
                _panel.Hide();
                _shadow.Hide();
                _panel.PanelRoot.Opacity = 1;
                _shadow.ShadowSource.Opacity = 1;
            }

            _log.Info($"Panel created and warmed up in {watch.ElapsedMilliseconds} ms");
            IsWarmedUp = true;
            WarmedUp?.Invoke();
        }
    }

    /// <summary>
    /// The taskbar pin was clicked, or the Start-button takeover fired (host's ToggleRequested, already past the toggle-race
    /// guard). An open happens on the monitor at <paramref name="at"/> (physical pixels; null: under the cursor).
    /// </summary>
    public void Toggle((int X, int Y)? at = null)
    {
        if (_disposed)
            return;
        var command = _toggle.OnToggle();
        if (command == PanelCommand.Show)
            _openAt = at;
        Apply(command, "toggle");
    }

    /// <summary>
    /// The taskbar launcher started Otto Start to open the menu (DECISIONS 2026-10-17): open it on the monitor at
    /// <paramref name="point"/> (the click, physical pixels; null: under the cursor), unless it is open or was opened
    /// meanwhile. Returns whether it opened.
    /// </summary>
    public bool OpenAtStart((int X, int Y)? point)
    {
        if (_disposed || !PanelToggle.ShouldOpenAtStart(OpenCount, _toggle.IsOpen))
            return false;
        _openAt = point;
        Apply(_toggle.OnToggle(), "launcher start");
        return true;
    }

    /// <summary>An app was launched from the panel: close it (steps 9–10 call this after a successful launch).</summary>
    public void CloseAfterLaunch() => Apply(_toggle.OnLaunched(), "launch");

    /// <summary>A popup action (run as administrator, open file location, power) wants the panel closed.</summary>
    public void CloseAfterAction(string reason) => Apply(_toggle.OnLaunched(), reason);

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _foregroundWatch.Dispose();
        _popups.Dispose();
        _panel.AllowClose = true;
        _shadow.AllowClose = true;
        _panel.Close();
        _shadow.Close();
    }

    private void Apply(PanelCommand command, string reason)
    {
        if (_disposed)
            return;
        switch (command)
        {
            case PanelCommand.Show:
                Show();
                break;
            case PanelCommand.Hide:
                Hide(reason);
                break;
        }
    }

    private void Show()
    {
        var signal = _lastSignal();
        var started = Stopwatch.GetTimestamp();
        OpenCount++;
        // A hide still waiting for its clear frame (HideAfterClearFrame) is cancelled; the windows may still be up.
        _hiding++;
        // Date-dependent parts (Newly installed, New tags) catch up if the day changed while closed.
        ViewModel.PrepareToOpen();
        // The layout settings are read on every open: the settings window changes them while the menu is closed.
        _applied = _settings();
        var monitor = _openAt is { } at ? ScreenQuery.AtPoint(at.X, at.Y) : ScreenQuery.AtCursor();
        _openAt = null;
        var animate = SystemParameters.ClientAreaAnimation;
        _sliding = animate;
        Place(monitor);
        StartOpening(animate);
        _panel.ShowActivated = true;
        var placed = Stopwatch.GetTimestamp();

        // Shadow to the top of the topmost band first; the panel (owned by it) then comes up above it.
        SetWindowPos(_shadow.Handle, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
        _shadow.Show();
        _panel.Show();
        var visible = Stopwatch.GetTimestamp();
        var activated = _panel.Activate();
        var active = Stopwatch.GetTimestamp();

        // A move to a monitor with another DPI is applied by Windows during placement; check that WPF agrees.
        var dpi = VisualTreeHelper.GetDpi(_panel).DpiScaleX;
        if (Math.Abs(dpi - monitor.Scale) > 0.001)
        {
            _log.Warn($"Panel DPI {dpi:0.##} after show, expected {monitor.Scale:0.##}; re-placing");
            Place(monitor);
        }

        // Row reduction (handoff §6) on the real layout, before the first frame is drawn.
        _panel.FitPinnedRows();
        var foreground = GetForegroundWindow() == _panel.Handle;
        _hadForeground = foreground;
        if (!foreground)
        {
            var step = ForceForeground();
            foreground = step is not null;
            _hadForeground = foreground;
            if (step is not null)
                _log.Info($"Panel activated by the fallback: {step} (no foreground rights reached us)");
        }

        var focused = _panel.FocusSearch();
        var shown = Stopwatch.GetTimestamp();
        if (!foreground)
        {
            // Windows refused the activation (no foreground rights reached us). The panel is visible but inactive,
            // so Deactivated and Esc can't close it; the next click on the pin (a toggle) does.
            _log.Warn("Panel shown without foreground activation");
        }

        var phases = $"place {Ms(started, placed)}, show {Ms(placed, visible)}, activate {Ms(visible, active)}, focus {Ms(active, shown)}";
        TrackFirstFrame(signal, started, shown, phases, monitor, activated, foreground, focused, animate);
    }

    /// <summary>
    /// Second try at activating the panel when Windows refused it: an open from the Start-button takeover comes through a
    /// low-level hook, so the key or click went to another process and no foreground rights reached us (the launcher
    /// passes its rights on; the hook can't). Steps, each only if the one before didn't do it: SetForegroundWindow;
    /// the same with our input queue attached to the foreground window's thread (fails for an elevated foreground
    /// window); a tagged Alt tap (<see cref="InjectedInput.SendAltTap"/>: our own input makes us the last-input process),
    /// then SetForegroundWindow again, only while no Win key is down. The foreground lock timeout is never changed.
    /// Returns the step that worked (for the log), or null if the panel is still not the foreground window.
    /// </summary>
    private string? ForceForeground()
    {
        if (SetForegroundWindow(_panel.Handle) && IsForeground())
            return "SetForegroundWindow";

        var foregroundThread = GetWindowThreadProcessId(GetForegroundWindow(), out _);
        var ownThread = GetCurrentThreadId();
        var attached = foregroundThread != 0 && foregroundThread != ownThread && AttachThreadInput(ownThread, foregroundThread, true);
        try
        {
            BringWindowToTop(_panel.Handle);
            SetForegroundWindow(_panel.Handle);
            _panel.Activate();
        }
        finally
        {
            if (attached)
                AttachThreadInput(ownThread, foregroundThread, false);
        }

        if (IsForeground())
            return "AttachThreadInput";
        if (IsKeyDown(0x5B) || IsKeyDown(0x5C))
        {
            _log.Info($"Activation fallback: AttachThreadInput {(attached ? "attached" : "could not attach")} but failed; " +
                      "no Alt tap while a Win key is down");
            return null;
        }

        if (!InjectedInput.SendAltTap())
            _log.Warn($"Activation fallback: the Alt tap could not be sent (error {Marshal.GetLastWin32Error()})");
        SetForegroundWindow(_panel.Handle);
        _panel.Activate();
        return IsForeground() ? $"Alt tap (AttachThreadInput {(attached ? "attached but failed" : "could not attach")})" : null;

        bool IsForeground() => GetForegroundWindow() == _panel.Handle;
        static bool IsKeyDown(int vk) => (GetAsyncKeyState(vk) & 0x8000) != 0;
    }

    /// <summary>
    /// The foreground moved to another process's window (<see cref="ForegroundWatch"/>). Re-checked at Input priority, so a
    /// stale event (one from before this open, or a passing switch) acts on the foreground as it is now. Closes like a
    /// Deactivated, so the toggle guard also hears of it.
    /// </summary>
    private void OnForegroundChanged()
    {
        if (!_toggle.IsOpen)
            return;
        _panel.Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Input, () =>
        {
            var (window, pid) = ForegroundWatch.Current();
            if (pid == _ownProcessId)
            {
                _hadForeground = true;
                return;
            }

            if (ForegroundWatch.ShouldClose(_toggle.IsOpen, _drag.IsDragging, _hadForeground, window, pid, _ownProcessId))
                Apply(_toggle.OnDeactivated(), "foreground moved to another app");
        });
    }

    private void Hide(string reason)
    {
        _popups.CloseForPanelHide();
        _panel.ResetPointerState();
        StopOpening();
        ViewModel.ResetTransientState();
        _panel.ScrollBodyToTop();
        HideAfterClearFrame();
        _log.Info($"Panel closed ({reason})");
    }

    /// <summary>
    /// Hides both windows once a fully transparent frame of each has been drawn. Both are layered windows, and Windows
    /// shows a layered window's last frame again the moment it is next shown, before WPF draws a new one. Hiding at once
    /// left the closing menu as that frame, so every open flashed the old menu for one frame, then the fade-in started
    /// from nothing. Opacity 0 also makes the windows click-through for the two or three frames until they are hidden.
    /// A <see cref="Show"/> in between cancels the hide. The timer is a fallback in case no frame is rendered.
    /// </summary>
    private void HideAfterClearFrame()
    {
        var hiding = ++_hiding;
        _panel.PanelRoot.Opacity = 0;
        _shadow.ShadowSource.Opacity = 0;
        var frames = 0;
        var fallback = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        fallback.Tick += (_, _) => Finish();
        fallback.Start();
        CompositionTarget.Rendering += OnRendering;

        // Rendering fires before each frame: the first frame draws the clear look; by the third it has been presented.
        void OnRendering(object? sender, EventArgs e)
        {
            if (++frames >= 3)
                Finish();
        }

        void Finish()
        {
            CompositionTarget.Rendering -= OnRendering;
            fallback.Stop();
            if (hiding != _hiding || _disposed)
                return;
            _panel.Hide();
            _shadow.Hide();
        }
    }

    /// <summary>Computes the geometry for <paramref name="monitor"/> and moves both windows there (the size is fixed for this open: columns, height % and position come from the settings).</summary>
    private void Place(MonitorSnapshot monitor)
    {
        ViewModel.ApplySettings(_applied);
        var geometry = monitor.Place(_applied);
        _monitor = monitor;
        _geometry = geometry;
        ViewModel.PanelWidth = geometry.PanelWidth;
        ViewModel.PanelHeight = geometry.PanelHeight;
        ViewModel.IconScale = geometry.Scale;
        Reanchor();
    }

    /// <summary>Sizes and moves both windows to the panel's rectangle, anchored to the taskbar (plus the slide strip while sliding).</summary>
    private void Reanchor()
    {
        if (_geometry is not { } g)
            return;
        _placing = true;
        try
        {
            var panel = g.PanelRect;
            // While the opening slide runs, the window also covers the strip the panel slides in from; the
            // strip is transparent, but is removed again as soon as the animation ends, so the panel window
            // is exactly the panel at rest.
            SetBounds(_panel.Handle, _sliding ? g.PanelWindowRect : panel);
            Canvas.SetTop(_panel.PanelRoot, _sliding && g.AnchoredAtTop ? g.SlidePx / g.Scale : 0);

            var shadow = g.ShadowWindowRect;
            if (!shadow.IsEmpty)
            {
                SetBounds(_shadow.Handle, shadow);
                _shadow.ShadowSource.Width = panel.Width / g.Scale;
                _shadow.ShadowSource.Height = panel.Height / g.Scale;
                Canvas.SetLeft(_shadow.ShadowSource, (panel.Left - shadow.Left) / g.Scale);
                Canvas.SetTop(_shadow.ShadowSource, (panel.Top - shadow.Top) / g.Scale);
            }
        }
        finally
        {
            _placing = false;
        }
    }

    /// <summary>
    /// Moves a window to exact physical-pixel bounds. Moving to a monitor with another DPI makes Windows send
    /// WM_DPICHANGED, and WPF then applies Windows' suggested (rescaled) size; the second pass corrects that.
    /// </summary>
    private void SetBounds(IntPtr hwnd, PixelRect bounds)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            SetWindowPos(hwnd, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SwpNoZOrder | SwpNoActivate);
            if (GetWindowRect(hwnd, out var actual) && actual.Left == bounds.Left && actual.Top == bounds.Top &&
                actual.Right == bounds.Right && actual.Bottom == bounds.Bottom)
                return;
        }

        _log.Warn($"Panel window could not be placed at {bounds}");
    }

    /// <summary>The opening animation (handoff): opacity 0→1, TranslateY 16→0, scale 0.99→1, 200 ms, cubic-bezier(0.2, 0.7, 0.3, 1).</summary>
    private void StartOpening(bool animate)
    {
        StopOpening();
        _sliding = animate;
        if (!animate)
            return;
        var slideFrom = _geometry?.SlideFrom ?? PanelPlacement.Slide;
        var opening = ++_opening;
        foreach (var (element, scale, slide) in AnimatedParts())
        {
            var fade = new DoubleAnimation(0, 1, OpenDuration) { EasingFunction = CubicBezierEase.PanelOpen };
            if (element == _panel.PanelRoot)
                fade.Completed += (_, _) => OnOpened(opening);
            element.BeginAnimation(UIElement.OpacityProperty, fade);
            slide.BeginAnimation(TranslateTransform.YProperty, Animation(slideFrom, 0));
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, Animation(0.99, 1));
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, Animation(0.99, 1));
        }
    }

    /// <summary>The opening animation finished: shrink the panel window to the panel itself.</summary>
    private void OnOpened(int opening)
    {
        if (opening != _opening || !_sliding || !_toggle.IsOpen)
            return;
        _sliding = false;
        Reanchor();
    }

    private void StopOpening()
    {
        _opening++;
        _sliding = false;
        foreach (var (element, scale, slide) in AnimatedParts())
        {
            element.BeginAnimation(UIElement.OpacityProperty, null);
            slide.BeginAnimation(TranslateTransform.YProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleXProperty, null);
            scale.BeginAnimation(ScaleTransform.ScaleYProperty, null);
            element.Opacity = 1;
        }
    }

    private (UIElement Element, ScaleTransform Scale, TranslateTransform Slide)[] AnimatedParts() =>
    [
        (_panel.PanelRoot, _panel.OpenScale, _panel.OpenSlide),
        (_shadow.ShadowSource, _shadow.OpenScale, _shadow.OpenSlide),
    ];

    private static DoubleAnimation Animation(double from, double to)
    {
        var animation = new DoubleAnimation(from, to, OpenDuration) { EasingFunction = CubicBezierEase.PanelOpen };
        animation.Freeze();
        return animation;
    }

    /// <summary>
    /// Logs the open latency once the first frame is out: CompositionTarget.Rendering fires just before WPF
    /// renders a frame, so its first call after Show is the frame that contains the panel, and the second
    /// call means that frame has been handed to the compositor.
    /// </summary>
    private void TrackFirstFrame(long signal, long started, long shown, string phases, MonitorSnapshot monitor, bool activated,
        bool foreground, bool focused, bool animate)
    {
        long firstFrame = 0;
        var frames = 0;
        CompositionTarget.Rendering += OnRendering;

        void OnRendering(object? sender, EventArgs e)
        {
            frames++;
            var now = Stopwatch.GetTimestamp();
            if (frames == 1)
            {
                firstFrame = now;
                return;
            }

            CompositionTarget.Rendering -= OnRendering;
            // The signal belongs to this open only if it is recent (a toggle always follows a signal today).
            var fromSignal = signal != 0 && Stopwatch.GetElapsedTime(signal, started) < TimeSpan.FromSeconds(2)
                ? $"{Ms(signal, firstFrame)} ms after the signal (signal → handler {Ms(signal, started)} ms), "
                : "";
            _log.Info($"Panel opened: first frame {fromSignal}{Ms(started, firstFrame)} ms after the handler started " +
                      $"(open call {Ms(started, shown)} ms: {phases}; frame presented by {Ms(started, now)} ms); " +
                      $"activated {activated}, foreground {foreground}, search focused {focused}, animation {animate}; {monitor}");
        }
    }

    private static string Ms(long from, long to) => Stopwatch.GetElapsedTime(from, to).TotalMilliseconds.ToString("0.0");
}
