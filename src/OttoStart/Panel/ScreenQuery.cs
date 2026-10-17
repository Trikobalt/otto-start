using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Panel;

/// <summary>
/// Reads monitors and taskbars from Windows (physical pixels; the process is per-monitor DPI aware, see
/// app.manifest). UI thread or any thread; never throws.
/// </summary>
internal static class ScreenQuery
{
    private const string PrimaryTaskbarClass = "Shell_TrayWnd";
    private const string SecondaryTaskbarClass = "Shell_SecondaryTrayWnd";

    /// <summary>The monitor under the mouse cursor: the one whose taskbar was just clicked (overrides #6).</summary>
    public static MonitorSnapshot AtCursor()
    {
        GetCursorPos(out var cursor);
        return Describe(MonitorFromPoint(cursor, MonitorDefaultToNearest));
    }

    /// <summary>The monitor at (or nearest to) a point in physical screen pixels, e.g. where the launcher was clicked.</summary>
    public static MonitorSnapshot AtPoint(int x, int y) =>
        Describe(MonitorFromPoint(new Point { X = x, Y = y }, MonitorDefaultToNearest));

    public static MonitorSnapshot Describe(IntPtr monitor)
    {
        var info = new MonitorInfo { CbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<MonitorInfo>() };
        if (!GetMonitorInfo(monitor, ref info))
        {
            // Should not happen for a handle from MonitorFrom*; fall back to something usable.
            var fallback = new PixelRect(0, 0, 1280, 720);
            return new MonitorSnapshot(monitor, fallback, fallback, null, 1);
        }

        var scale = 1.0;
        try
        {
            if (GetDpiForMonitor(monitor, MdtEffectiveDpi, out var dpiX, out _) == 0 && dpiX > 0)
                scale = dpiX / 96.0;
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }

        return new MonitorSnapshot(monitor, ToPixelRect(info.Monitor), ToPixelRect(info.Work), FindTaskbar(monitor), scale);
    }

    /// <summary>
    /// The taskbar on <paramref name="monitor"/>: the primary taskbar (position from
    /// <c>SHAppBarMessage(ABM_GETTASKBARPOS)</c>) or one of the secondary taskbars (window rectangle). An
    /// auto-hide taskbar counts too, wherever it is slid to. Null if the monitor has none.
    /// </summary>
    public static PixelRect? FindTaskbar(IntPtr monitor)
    {
        var primary = FindWindowEx(IntPtr.Zero, IntPtr.Zero, PrimaryTaskbarClass, null);
        if (primary != IntPtr.Zero)
        {
            var data = new AppBarData { CbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<AppBarData>(), Hwnd = primary };
            var rect = SHAppBarMessage(AbmGetTaskbarPos, ref data) != UIntPtr.Zero
                ? data.Rc
                : GetWindowRect(primary, out var r) ? r : default;
            if (OnMonitor(rect, monitor))
                return ToPixelRect(rect);
        }

        var secondary = IntPtr.Zero;
        while ((secondary = FindWindowEx(IntPtr.Zero, secondary, SecondaryTaskbarClass, null)) != IntPtr.Zero)
        {
            if (GetWindowRect(secondary, out var rect) && OnMonitor(rect, monitor))
                return ToPixelRect(rect);
        }

        return null;
    }

    /// <summary>Whether Windows reports the (primary) taskbar as auto-hide. For the log only.</summary>
    public static bool IsTaskbarAutoHide()
    {
        var data = new AppBarData { CbSize = (uint)System.Runtime.InteropServices.Marshal.SizeOf<AppBarData>() };
        return ((int)SHAppBarMessage(AbmGetState, ref data).ToUInt32() & AbsAutoHide) != 0;
    }

    private static bool OnMonitor(Rect rect, IntPtr monitor) =>
        rect.Right > rect.Left && rect.Bottom > rect.Top && MonitorFromRect(ref rect, MonitorDefaultToNearest) == monitor;

    private static PixelRect ToPixelRect(Rect r) => new(r.Left, r.Top, r.Right, r.Bottom);
}
