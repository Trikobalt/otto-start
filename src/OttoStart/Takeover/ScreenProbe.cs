using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Takeover;

/// <summary>
/// Quick window checks for the hook callbacks (user32 calls only, no messages sent to other processes), so the takeover
/// leaves input alone when the taskbar is not really there:
/// <list type="bullet">
/// <item><see cref="TaskbarIsAt"/>: a click on the Start button's rectangle only counts when the taskbar is the window
/// under the pointer. A full-screen window (Remote Desktop, a game, a video) covers the taskbar; its own Start button or
/// whatever else it shows there gets the click.</item>
/// <item><see cref="RemoteDesktopHasKeyboard"/>: Remote Desktop Connection in full screen sends the Windows keys to the
/// remote computer (its default "only when using the full screen"), so the Win key and Ctrl+Esc are the remote's.</item>
/// </list>
/// </summary>
internal static class ScreenProbe
{
    private const string PrimaryTaskbarClass = "Shell_TrayWnd";
    private const string SecondaryTaskbarClass = "Shell_SecondaryTrayWnd";

    /// <summary>Remote Desktop Connection's (mstsc.exe) top-level window.</summary>
    private const string RemoteDesktopClass = "TscShellContainerClass";

    private const uint GaRoot = 2;

    [ThreadStatic]
    private static char[]? _buffer;

    /// <summary>The window under this point (physical pixels) belongs to a taskbar. True if it can't be told.</summary>
    public static bool TaskbarIsAt(int x, int y)
    {
        var hwnd = WindowFromPoint(new Point { X = x, Y = y });
        if (hwnd == IntPtr.Zero)
            return true;
        var root = GetAncestor(hwnd, GaRoot);
        var cls = ClassName(root == IntPtr.Zero ? hwnd : root);
        return cls is PrimaryTaskbarClass or SecondaryTaskbarClass;
    }

    /// <summary>The foreground window is Remote Desktop Connection filling its whole monitor.</summary>
    public static bool RemoteDesktopHasKeyboard()
    {
        var hwnd = GetForegroundWindow();
        if (hwnd == IntPtr.Zero || ClassName(hwnd) != RemoteDesktopClass || !GetWindowRect(hwnd, out var r))
            return false;
        var monitor = MonitorFromRect(ref r, MonitorDefaultToNearest);
        var info = new MonitorInfo { CbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MonitorInfo>() };
        if (monitor == IntPtr.Zero || !GetMonitorInfo(monitor, ref info))
            return false;
        var m = info.Monitor;
        return r.Left <= m.Left && r.Top <= m.Top && r.Right >= m.Right && r.Bottom >= m.Bottom;
    }

    private static string ClassName(IntPtr hwnd)
    {
        var buffer = _buffer ??= new char[64];
        var length = GetClassNameW(hwnd, buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : "";
    }
}
