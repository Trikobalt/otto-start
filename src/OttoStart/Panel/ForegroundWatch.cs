using System.Runtime.InteropServices;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Panel;

/// <summary>
/// A second way to notice that the user went elsewhere: a WinEvent hook on EVENT_SYSTEM_FOREGROUND (out of context, so
/// the callback runs on this, the UI thread). The panel's Deactivated is not always raised: when the panel was activated by
/// the AttachThreadInput fallback (an open from the Start-button takeover), a click on another window often left the menu
/// open (Otto, 2026-11-22). The watch reports a foreground change; <see cref="ShouldClose"/> decides. Create and dispose on
/// the UI thread.
/// </summary>
internal sealed class ForegroundWatch : IDisposable
{
    private const uint EventSystemForeground = 0x0003;
    private const uint WinEventOutOfContext = 0x0000;
    private const uint WinEventSkipOwnProcess = 0x0002;

    private readonly WinEventProc _proc; // kept alive while the hook exists
    private readonly IntPtr _hook;

    /// <param name="changed">Called on the UI thread after the foreground moved to a window of another process.</param>
    public ForegroundWatch(Action changed)
    {
        _proc = (_, _, _, _, _, _, _) => changed();
        _hook = SetWinEventHook(EventSystemForeground, EventSystemForeground, IntPtr.Zero, _proc, 0, 0,
            WinEventOutOfContext | WinEventSkipOwnProcess);
    }

    public bool IsActive => _hook != IntPtr.Zero;

    /// <summary>
    /// True when the open menu should close because the foreground is now another process's window. Not while closed or
    /// during a drag (DragActivation decides then), not before the menu has been the foreground window since it opened
    /// (an open Windows refused stays until the next toggle, as before), and not while there is no foreground window
    /// (Windows passes through none during a switch; the next event decides).
    /// </summary>
    public static bool ShouldClose(bool isOpen, bool isDragging, bool hadForeground, IntPtr foreground, uint foregroundProcessId,
        uint ownProcessId) =>
        isOpen && !isDragging && hadForeground && foreground != IntPtr.Zero && foregroundProcessId != ownProcessId;

    /// <summary>The current foreground window and its process id (0 if none).</summary>
    public static (IntPtr Window, uint ProcessId) Current()
    {
        var window = GetForegroundWindow();
        if (window == IntPtr.Zero)
            return (IntPtr.Zero, 0);
        GetWindowThreadProcessId(window, out var pid);
        return (window, pid);
    }

    public void Dispose()
    {
        if (_hook != IntPtr.Zero)
            UnhookWinEvent(_hook);
    }

    private delegate void WinEventProc(IntPtr hook, uint eventType, IntPtr hwnd, int idObject, int idChild, uint thread, uint time);

    [DllImport("user32.dll")]
    private static extern IntPtr SetWinEventHook(uint eventMin, uint eventMax, IntPtr module, WinEventProc proc, uint processId,
        uint threadId, uint flags);

    [DllImport("user32.dll")]
    private static extern bool UnhookWinEvent(IntPtr hook);
}
