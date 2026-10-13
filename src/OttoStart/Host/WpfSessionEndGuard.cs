using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Host;

/// <summary>
/// Keeps WPF from quitting the app on WM_QUERYENDSESSION (REVIEW step 7, finding 4).
/// <para>
/// WPF's <c>Application</c> owns a hidden top-level window (an internal <c>HwndWrapper</c>, not an
/// <c>HwndSource</c>, so it has no public hook). On WM_QUERYENDSESSION it raises <c>SessionEnding</c>
/// and, unless that is cancelled, calls <c>Shutdown()</c> at once. Cancelling would block the user's
/// sign-out, which we never do; not cancelling means a sign-out or restart that is later cancelled
/// (an app with unsaved work, Otto clicks Cancel) leaves Otto Start gone.
/// </para>
/// <para>
/// So this subclasses the thread's existing top-level <c>HwndWrapper[...]</c> windows (WPF's own hidden
/// windows; at start-up no other exist) and answers WM_QUERYENDSESSION with TRUE itself, without passing
/// it on. Every other message goes to the original window procedure. The host then saves on
/// WM_QUERYENDSESSION and exits only on WM_ENDSESSION(TRUE) (<see cref="HostWindow"/>). Install on the
/// UI thread after <c>Application.Run</c> has started (e.g. in <c>OnStartup</c>).
/// </para>
/// </summary>
public sealed class WpfSessionEndGuard : IDisposable
{
    // The delegates must outlive the subclassing; kept here and the guard lives as long as the host.
    private readonly List<(IntPtr Hwnd, IntPtr Original, WndProc Proc, IntPtr ProcPtr)> _subclassed = [];

    /// <param name="exclude">A window to leave alone (the host's own window).</param>
    public WpfSessionEndGuard(IntPtr exclude)
    {
        var windows = new List<IntPtr>();
        EnumThreadWindows(GetCurrentThreadId(), (hwnd, _) =>
        {
            if (hwnd != exclude && ClassName(hwnd).StartsWith("HwndWrapper[", StringComparison.Ordinal))
                windows.Add(hwnd);
            return true;
        }, IntPtr.Zero);

        foreach (var hwnd in windows)
            Subclass(hwnd);
    }

    /// <summary>The windows that were subclassed (diagnostics and tests).</summary>
    public IReadOnlyList<IntPtr> Windows => _subclassed.Select(s => s.Hwnd).ToList();

    /// <summary>Subclasses one window (tests use this on a window of their own).</summary>
    internal void Subclass(IntPtr hwnd)
    {
        IntPtr original = IntPtr.Zero;
        WndProc proc = (h, msg, wParam, lParam) =>
            msg == WmQueryEndSession ? 1 : CallWindowProc(original, h, msg, wParam, lParam);
        var procPtr = System.Runtime.InteropServices.Marshal.GetFunctionPointerForDelegate(proc);
        original = SetWindowLongPtr(hwnd, GwlpWndProc, procPtr);
        if (original != IntPtr.Zero)
            _subclassed.Add((hwnd, original, proc, procPtr));
    }

    /// <summary>Restores the original window procedures where ours is still the current one.</summary>
    public void Dispose()
    {
        foreach (var (hwnd, original, _, procPtr) in _subclassed)
        {
            if (GetWindowLongPtr(hwnd, GwlpWndProc) == procPtr)
                SetWindowLongPtr(hwnd, GwlpWndProc, original);
        }

        // The delegates stay referenced (in _subclassed) in case a window still calls through them.
    }

    private static string ClassName(IntPtr hwnd)
    {
        var buffer = new char[256];
        var length = GetClassNameW(hwnd, buffer, buffer.Length);
        return length > 0 ? new string(buffer, 0, length) : "";
    }
}
