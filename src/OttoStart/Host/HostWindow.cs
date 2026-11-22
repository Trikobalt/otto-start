using System.Runtime.InteropServices;
using System.Windows.Interop;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Host;

/// <summary>
/// An invisible top-level window (top-level so that it receives broadcasts) for the system messages the
/// host needs: WM_SETTINGCHANGE "Environment", WM_TIMECHANGE (clock or time zone changed), and the session-end pair WM_QUERYENDSESSION /
/// WM_ENDSESSION. WM_QUERYENDSESSION always answers TRUE: Otto Start never blocks or delays a sign-out
/// or shutdown. Create and use on the UI thread.
/// <para>The install scripts (<c>install/common.ps1</c>) find this window by its title and send it WM_ENDSESSION(TRUE) to
/// stop Otto Start the graceful way (save, then exit). Keep the title and that behaviour, or update the scripts.</para>
/// </summary>
public sealed class HostWindow : IDisposable
{
    private const int WmSysColorChange = 0x0015;

    private readonly HwndSource _source;

    public HostWindow()
    {
        _source = new HwndSource(new HwndSourceParameters("Otto Start host")
        {
            WindowStyle = 0, // WS_OVERLAPPED without WS_VISIBLE: never shown
            ExtendedWindowStyle = WsExToolWindow,
            Width = 0,
            Height = 0,
        });
        _source.AddHook(Hook);
    }

    public IntPtr Handle => _source.Handle;

    /// <summary>WM_SETTINGCHANGE with lParam "Environment".</summary>
    public event Action? EnvironmentChanged;

    /// <summary>
    /// WM_SETTINGCHANGE "ImmersiveColorSet" (light/dark theme), WM_SYSCOLORCHANGE (high contrast) or WM_DISPLAYCHANGE:
    /// the tray icon may need the other glyph colour or size.
    /// </summary>
    public event Action? TrayLookChanged;

    /// <summary>WM_TIMECHANGE: the system time or time zone changed.</summary>
    public event Action? TimeChanged;

    /// <summary>WM_QUERYENDSESSION: the session may end (save now; the answer is always "yes").</summary>
    public event Action? SessionEnding;

    /// <summary>WM_ENDSESSION: true = the session is ending now; false = the end was cancelled.</summary>
    public event Action<bool>? SessionEnded;

    public void Dispose()
    {
        _source.RemoveHook(Hook);
        _source.Dispose();
    }

    private IntPtr Hook(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam, ref bool handled)
    {
        switch (msg)
        {
            case WmSettingChange when lParam != IntPtr.Zero && Marshal.PtrToStringUni(lParam) == "Environment":
                EnvironmentChanged?.Invoke();
                break;
            case WmSettingChange when lParam != IntPtr.Zero && Marshal.PtrToStringUni(lParam) == "ImmersiveColorSet":
            case WmSysColorChange:
            case WmDisplayChange:
                TrayLookChanged?.Invoke();
                break;
            case WmTimeChange:
                TimeChanged?.Invoke();
                break;
            case WmQueryEndSession:
                SessionEnding?.Invoke();
                handled = true;
                return 1;
            case WmEndSession:
                SessionEnded?.Invoke(wParam != IntPtr.Zero);
                handled = true;
                return IntPtr.Zero;
        }

        return IntPtr.Zero;
    }
}
