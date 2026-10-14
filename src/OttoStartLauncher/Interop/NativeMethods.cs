using System.Runtime.InteropServices;

namespace OttoStartLauncher.Interop;

/// <summary>Win32 declarations for the launcher (blittable signatures only, so Native AOT needs no marshalling).</summary>
internal static class NativeMethods
{
    /// <summary>Returns non-zero on success.</summary>
    [DllImport("user32.dll", SetLastError = true)]
    public static extern int AllowSetForegroundWindow(uint processId);
}
