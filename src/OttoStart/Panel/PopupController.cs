using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Threading;
using OttoStart.Host;
using OttoStart.ViewModels;
using static OttoStart.Interop.NativeMethods;
using Win32Point = OttoStart.Interop.NativeMethods.Point;

namespace OttoStart.Panel;

/// <summary>
/// Shows, places and hides the panel's popups (step 11) for <see cref="PopupViewModel"/>. UI thread.
/// <list type="bullet">
/// <item>Two windows, created once: <see cref="PopupWindow"/> (exactly the popup) and a click-through
/// <see cref="ShadowWindow"/> with the popup shadow behind it. Owner chain: panel → popup shadow → popup, so the popup
/// is always above the panel. Placed in physical pixels by <see cref="PopupPlacement"/>, inside the clear area of the
/// anchor's monitor, so a popup may extend past the panel.</item>
/// <item>The popup window is activated so it has the keyboard (rename box, arrow keys, Esc): focus is trapped in it.
/// That deactivates the panel, so the panel's Deactivated (and the popup's own) is not acted on at once:
/// <see cref="OnDeactivated"/> checks the foreground window once the activation change has settled. Our own windows →
/// nothing (a click inside the panel closes only the popup); anything else → the whole menu closes, reported to the
/// toggle-race guard like any deactivation.</item>
/// <item>Closing the popup (Esc, an item, a click in the panel) re-activates the panel and returns keyboard focus to the
/// element that opened the popup if it was opened from the keyboard, otherwise to where it was before (the search
/// field).</item>
/// </list>
/// </summary>
public sealed class PopupController : IDisposable
{
    private static readonly IntPtr HwndTopmost = new(-1);

    private readonly PanelWindow _panel;
    private readonly PopupWindow _popup;
    private readonly ShadowWindow _shadow;
    private readonly Logger _log;
    private readonly Action _closeMenu;
    private PixelRect _anchor;
    private int _gapDip;
    private bool _besideRight;
    private bool _focusFirstItem;
    private UIElement? _opener;
    private IInputElement? _focusBefore;
    private bool _panelClosing;
    private bool _checkPending;
    private bool _disposed;

    /// <param name="closeMenu">Closes the whole menu because the user went elsewhere (the panel's "deactivated" close).</param>
    public PopupController(PanelWindow panel, PopupViewModel viewModel, Logger log, Action closeMenu)
    {
        _panel = panel;
        _log = log;
        _closeMenu = closeMenu;
        ViewModel = viewModel;

        _shadow = new ShadowWindow();
        _shadow.UsePopupShadow();
        var shadowHelper = new WindowInteropHelper(_shadow) { Owner = panel.Handle };
        shadowHelper.EnsureHandle();
        _popup = new PopupWindow { DataContext = viewModel };
        _popup.SetOwner(_shadow.Handle);
        _ = new WindowInteropHelper(_popup).EnsureHandle();

        viewModel.Changed += OnChanged;
        viewModel.PropertyChanged += (_, e) =>
        {
            if (e.PropertyName == nameof(PopupViewModel.IsPowerOpen))
                _panel.SetPowerOpen(viewModel.IsPowerOpen);
        };
        _popup.EscapePressed += () => ViewModel.HandleEscape();
        _popup.CloseRequested += ViewModel.Close;
        _popup.TextRouted += text =>
        {
            // Typing while the power menu is open: the menu closes and the text goes to the search field.
            ViewModel.Close();
            _panel.TypeIntoSearch(text);
        };
        _popup.Deactivated += (_, _) => OnDeactivated();
    }

    public PopupViewModel ViewModel { get; }

    public bool IsOpen => ViewModel.IsOpen;

    /// <summary>A deactivation is being checked (the panel must not close on its own meanwhile).</summary>
    public bool IsCheckPending => _checkPending;

    /// <summary>The popup window's handle (for classifying the foreground window).</summary>
    public IntPtr Handle => _popup.Handle;

    /// <summary>
    /// Opens the right-click menu of an app or a pinned folder. From the mouse it opens at the cursor; from the keyboard
    /// (Menu key, Shift+F10) at the element, with the first item focused.
    /// </summary>
    public void OpenMenu(object target, UIElement element, bool fromKeyboard)
    {
        _anchor = fromKeyboard ? ElementRect(element) : CursorRect();
        _gapDip = 0;
        _besideRight = false;
        _focusFirstItem = fromKeyboard;
        Remember(element, fromKeyboard);
        switch (target)
        {
            case AppItemViewModel app:
                ViewModel.OpenForApp(app);
                break;
            case PinnedFolderViewModel folder:
                ViewModel.OpenForFolder(folder);
                break;
        }
    }

    /// <summary>
    /// The strip's power button: opens the power menu to its right (8 away, bottoms aligned), or closes it. Opened from the keyboard (Enter or
    /// Space on the focused button) or not, the menu never opens with an item focused (<see cref="MenuInput.ShouldArmFirstItem"/>);
    /// from the keyboard, focus returns to the button when it closes.
    /// </summary>
    public void TogglePower(UIElement button, bool fromKeyboard)
    {
        if (!ViewModel.IsPowerOpen)
        {
            _anchor = ElementRect(button);
            _gapDip = (int)PopupPlacement.PowerMenuGap;
            _besideRight = true;
            _focusFirstItem = false;
            Remember(button, fromKeyboard);
        }

        ViewModel.TogglePower();
    }

    /// <summary>Esc in the panel: closes the popup if one is open (true); otherwise the panel closes (false).</summary>
    public bool HandleEscape() => ViewModel.HandleEscape();

    /// <summary>The panel is closing: close the popup without handing focus back.</summary>
    public void CloseForPanelHide()
    {
        _panelClosing = true;
        try
        {
            ViewModel.Close();
        }
        finally
        {
            _panelClosing = false;
        }
    }

    /// <summary>
    /// The panel or the popup lost activation while a popup is open. Decided once the activation change has settled
    /// (the next input-priority dispatcher turn), from the foreground window.
    /// </summary>
    public void OnDeactivated()
    {
        if (_checkPending || _disposed)
            return;
        _checkPending = true;
        _panel.Dispatcher.BeginInvoke(DispatcherPriority.Input, CheckActivation);
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _popup.AllowClose = true;
        _shadow.AllowClose = true;
        _popup.Close();
        _shadow.Close();
    }

    private void CheckActivation()
    {
        _checkPending = false;
        if (_disposed)
            return;
        var foreground = PopupActivation.Classify(GetForegroundWindow(), _popup.Handle, _panel.Handle);
        switch (PopupActivation.Decide(foreground, ViewModel.IsOpen))
        {
            case ActivationOutcome.ClosePopup:
                // A click inside the panel (the panel's mouse handling normally closed the popup already).
                ViewModel.Close();
                break;
            case ActivationOutcome.CloseMenu:
                _log.Info($"Popup: focus went elsewhere ({foreground}); closing the menu");
                _closeMenu();
                break;
        }
    }

    /// <summary>
    /// Where focus goes when the popup closes: back to the opener if it was opened from the keyboard (handoff "Focus"),
    /// otherwise to where it was before (the search field: a click never moves focus in the panel).
    /// </summary>
    private void Remember(UIElement opener, bool fromKeyboard)
    {
        if (!ViewModel.IsOpen)
            _focusBefore = Keyboard.FocusedElement;
        _opener = fromKeyboard ? opener : null;
    }

    private void OnChanged(PopupChange change)
    {
        if (_disposed)
            return;
        switch (change)
        {
            case PopupChange.Opened:
            case PopupChange.Replaced:
                ShowAndPlace(change == PopupChange.Replaced);
                break;
            case PopupChange.Closed:
                Hide();
                break;
        }
    }

    private void ShowAndPlace(bool replaced)
    {
        var monitor = ScreenQuery.Describe(MonitorAt(_anchor));
        var area = PanelPlacement.ClearArea(monitor.Bounds, monitor.WorkArea, monitor.Taskbar);
        Place(monitor.Scale, area);

        if (!_popup.IsVisible)
        {
            SetWindowPos(_shadow.Handle, HwndTopmost, 0, 0, 0, 0, SwpNoMove | SwpNoSize | SwpNoActivate);
            _shadow.Show();
            _popup.Show();
        }

        // A move to a monitor with another DPI is applied by Windows during placement; check that WPF agrees.
        if (Math.Abs(VisualTreeHelper.GetDpi(_popup).DpiScaleX - monitor.Scale) > 0.001)
            Place(monitor.Scale, area);

        var activated = _popup.Activate();
        _popup.FocusInitial(_focusFirstItem && !replaced);
        _log.Info($"Popup {ViewModel.Kind} {(replaced ? "replaced" : "opened")}; activated {activated}");
    }

    /// <summary>Measures the popup's content and moves both windows to the placement for the current anchor.</summary>
    private void Place(double scale, PixelRect area)
    {
        // The window is hidden between popups, so no layout pass has run since the content changed: the content's
        // invalidation hasn't reached the surface, and a Measure with the same (infinite) constraint would return the old
        // size. Dirty the whole (small) tree first.
        InvalidateMeasureDeep(_popup.Surface);
        _popup.Surface.Measure(new System.Windows.Size(double.PositiveInfinity, double.PositiveInfinity));
        var size = _popup.Surface.DesiredSize;
        var width = PopupPlacement.Px(size.Width, scale);
        var height = PopupPlacement.Px(size.Height, scale);
        var rect = PopupPlacement.Compute(_anchor, width, height, area, PopupPlacement.Px(PopupPlacement.ScreenMargin, scale),
            PopupPlacement.Px(_gapDip, scale), _besideRight);
        SetBounds(_popup.Handle, rect);

        var shadow = PopupPlacement.ShadowRect(rect, area, scale);
        if (!shadow.IsEmpty)
        {
            SetBounds(_shadow.Handle, shadow);
            _shadow.ShadowSource.Width = rect.Width / scale;
            _shadow.ShadowSource.Height = rect.Height / scale;
            Canvas.SetLeft(_shadow.ShadowSource, (rect.Left - shadow.Left) / scale);
            Canvas.SetTop(_shadow.ShadowSource, (rect.Top - shadow.Top) / scale);
        }
    }

    private static void InvalidateMeasureDeep(DependencyObject element)
    {
        if (element is UIElement ui)
            ui.InvalidateMeasure();
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(element); i++)
            InvalidateMeasureDeep(VisualTreeHelper.GetChild(element, i));
    }

    private void Hide()
    {
        if (!_panelClosing && _panel.IsVisible)
        {
            // Hand the keyboard back to the panel before the popup goes, so nothing else gets activated in between.
            _panel.Activate();
            RestoreFocus();
        }

        _popup.Visibility = Visibility.Collapsed;
        _shadow.Hide();
        _panel.SetPowerOpen(false);
        _opener = null;
        _focusBefore = null;
    }

    private void RestoreFocus()
    {
        if (_opener is { Focusable: true, IsVisible: true } opener && opener.Focus())
            return;
        if (_focusBefore is UIElement { IsVisible: true } before && before.Focus())
            return;
        _panel.FocusSearch();
    }

    private static PixelRect CursorRect()
    {
        GetCursorPos(out var cursor);
        return new PixelRect(cursor.X, cursor.Y, cursor.X, cursor.Y);
    }

    /// <summary>An element's bounds in screen pixels.</summary>
    private static PixelRect ElementRect(UIElement element)
    {
        if (PresentationSource.FromVisual(element) is null)
            return CursorRect();
        var size = element.RenderSize;
        var topLeft = element.PointToScreen(new System.Windows.Point(0, 0));
        var bottomRight = element.PointToScreen(new System.Windows.Point(size.Width, size.Height));
        return new PixelRect((int)Math.Round(topLeft.X), (int)Math.Round(topLeft.Y),
            (int)Math.Round(bottomRight.X), (int)Math.Round(bottomRight.Y));
    }

    private static IntPtr MonitorAt(PixelRect anchor) =>
        MonitorFromPoint(new Win32Point { X = anchor.Left + anchor.Width / 2, Y = anchor.Top + anchor.Height / 2 }, MonitorDefaultToNearest);

    private void SetBounds(IntPtr hwnd, PixelRect bounds)
    {
        for (var attempt = 0; attempt < 3; attempt++)
        {
            SetWindowPos(hwnd, IntPtr.Zero, bounds.Left, bounds.Top, bounds.Width, bounds.Height, SwpNoZOrder | SwpNoActivate);
            if (GetWindowRect(hwnd, out var actual) && actual.Left == bounds.Left && actual.Top == bounds.Top &&
                actual.Right == bounds.Right && actual.Bottom == bounds.Bottom)
                return;
        }

        _log.Warn($"Popup window could not be placed at {bounds}");
    }
}
