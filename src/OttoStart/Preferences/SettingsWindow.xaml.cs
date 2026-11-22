using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using OttoStart.Panel;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Preferences;

/// <summary>
/// The settings window (view only; <see cref="SettingsViewModel"/> holds the state). Dark title bar through DWM
/// (<c>DWMWA_USE_IMMERSIVE_DARK_MODE</c>, skipped in high contrast, which has its own caption colours), centred on the
/// monitor under the cursor when it opens, Esc closes (an open drop-down handles Esc itself first).
/// </summary>
public partial class SettingsWindow : Window
{
    public SettingsWindow(SettingsViewModel viewModel)
    {
        DataContext = viewModel;
        InitializeComponent();
        VersionText.Text = $"Otto Start {AppVersion.Text}";
        SourceInitialized += (_, _) => UseDarkCaption();
        Loaded += (_, _) => CenterOnCursorMonitor();
        KeyDown += OnKeyDown;
        Closed += (_, _) => viewModel.Flush();
    }

    private void OnCloseClick(object sender, RoutedEventArgs e) => Close();

    private void OnKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key != Key.Escape || e.Handled)
            return;
        e.Handled = true;
        Close();
    }

    private void UseDarkCaption()
    {
        if (SystemParameters.HighContrast)
            return;
        var dark = 1;
        try
        {
            _ = DwmSetWindowAttribute(new WindowInteropHelper(this).Handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int));
        }
        catch (Exception ex) when (ex is DllNotFoundException or EntryPointNotFoundException or COMException)
        {
            // An older Windows without the attribute keeps the light caption.
        }
    }

    /// <summary>Moves the window to the middle of the work area of the monitor the cursor is on (physical pixels).</summary>
    private void CenterOnCursorMonitor()
    {
        var hwnd = new WindowInteropHelper(this).Handle;
        if (hwnd == IntPtr.Zero || !GetWindowRect(hwnd, out var rect))
            return;
        var work = ScreenQuery.AtCursor().WorkArea;
        var width = rect.Right - rect.Left;
        var height = rect.Bottom - rect.Top;
        var x = work.Left + (work.Width - width) / 2;
        var y = work.Top + (work.Height - height) / 2;
        SetWindowPos(hwnd, IntPtr.Zero, x, y, 0, 0, SwpNoSize | SwpNoZOrder);
    }
}
