using System.Runtime.InteropServices;

namespace OttoStartLauncher.Interop;

/// <summary>Win32 declarations for the launcher (blittable signatures only, so Native AOT needs no marshalling).</summary>
internal static class NativeMethods
{
    /// <summary>Returns non-zero on success.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern int AllowSetForegroundWindow(uint processId);

    /// <summary>DPI_AWARENESS_CONTEXT_PER_MONITOR_AWARE_V2.</summary>
    public static readonly IntPtr DpiAwarenessContextPerMonitorAwareV2 = new(-4);

    /// <summary>Returns the previous context, or zero on failure.</summary>
    [DllImport("user32.dll")]
    public static extern IntPtr SetThreadDpiAwarenessContext(IntPtr context);

    /// <summary>Returns non-zero on success.</summary>
    [DllImport("user32.dll")]
    public static extern int GetCursorPos(out Point point);

    [StructLayout(LayoutKind.Sequential)]
    public struct Point
    {
        public int X;
        public int Y;
    }
}
