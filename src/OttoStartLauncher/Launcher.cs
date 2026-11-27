using System.Diagnostics;
using System.IO.MemoryMappedFiles;
using System.Security;
using OttoStart.Host;
using OttoStartLauncher.Interop;

namespace OttoStartLauncher;

/// <summary>
/// What a click on the taskbar pin does. It mirrors the second-process path of <c>SingleInstance.TryAcquire</c> in the
/// app, with the same object names (<see cref="InstanceNames"/>, a linked source file):
/// <list type="number">
/// <item>If the instance mutex exists, Otto Start is running: read the owner's process id from the shared memory block,
/// pass our foreground rights to exactly that process with <c>AllowSetForegroundWindow(pid)</c> (never ASFW_ANY; if the id
/// can't be read nothing is granted), then set the toggle event (create-or-open, as the app does).</item>
/// <item>Otherwise start <c>OttoStart.exe</c> from the launcher's folder with <see cref="OpenMenuSwitch"/> and the click's
/// cursor position, and exit: Otto Start opens the menu as soon as it is ready, on the click's monitor (DECISIONS 2026-10-17
/// "A pin click that starts Otto Start also opens the menu"). A process we start inherits our right to take the
/// foreground, and <see cref="StartProcess"/> also grants it to exactly that process.</item>
/// </list>
/// Never throws; the result is the exit code.
/// </summary>
internal static class Launcher
{
    /// <summary>Exit code: the running instance was signalled.</summary>
    public const int Signalled = 0;

    /// <summary>Exit code: Otto Start was not running and has been started.</summary>
    public const int Started = 1;

    /// <summary>Exit code: Otto Start was not running and <see cref="AppFileName"/> is not next to the launcher.</summary>
    public const int AppMissing = 2;

    /// <summary>Exit code: Otto Start was not running and starting it failed.</summary>
    public const int StartFailed = 3;

    /// <summary>Exit code: anything else went wrong (e.g. the objects exist but can't be opened).</summary>
    public const int Failed = 4;

    /// <summary>The app's file name, expected in the launcher's own folder.</summary>
    public const string AppFileName = "OttoStart.exe";

    /// <param name="prefix">Object name prefix, <see cref="InstanceNames.DefaultPrefix"/> (tests use their own).</param>
    /// <param name="directory">The folder holding <see cref="AppFileName"/> (the launcher's own folder).</param>
    /// <param name="start">Starts the app at the given path with the given arguments; false if that failed.</param>
    /// <param name="cursor">The cursor position at the click (physical pixels), or null if unknown. Read only when the
    /// app is started.</param>
    /// <param name="log">The shared Otto Start log.</param>
    public static int Run(string prefix, string directory, Func<string, string, bool> start, Func<(int X, int Y)?>? cursor = null,
        Logger? log = null)
    {
        try
        {
            if (Mutex.TryOpenExisting(InstanceNames.Mutex(prefix), out var mutex))
            {
                mutex.Dispose();
                using var signal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceNames.ToggleEvent(prefix));
                if (ReadOwnerProcessId(prefix) is { } id)
                    NativeMethods.AllowSetForegroundWindow((uint)id);
                signal.Set();
                return Signalled;
            }

            var path = Path.Combine(directory, AppFileName);
            if (!File.Exists(path))
                return AppMissing;
            return start(path, OpenMenuSwitch.Arguments(cursor?.Invoke())) ? Started : StartFailed;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
        {
            log?.Error("Access denied to Otto Start's single-instance objects in the launcher", ex);
            return Failed;
        }
        catch (Exception)
        {
            return Failed;
        }
    }

    /// <summary>
    /// Starts <paramref name="path"/> directly (no shell) with <paramref name="arguments"/>, in its own folder, and passes
    /// our foreground rights to exactly that process (so the menu it opens can take the foreground). False if that failed.
    /// </summary>
    public static bool StartProcess(string path, string arguments)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(path, arguments)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(path) ?? "",
            });
            if (process is null)
                return false;
            NativeMethods.AllowSetForegroundWindow((uint)process.Id);
            return true;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>
    /// The cursor position in physical screen pixels (the launcher has no DPI-aware manifest, so the thread is made
    /// per-monitor aware first, matching the app's coordinates), or null if it can't be read.
    /// </summary>
    public static (int X, int Y)? CursorPosition()
    {
        try
        {
            NativeMethods.SetThreadDpiAwarenessContext(NativeMethods.DpiAwarenessContextPerMonitorAwareV2);
            return NativeMethods.GetCursorPos(out var point) != 0 ? (point.X, point.Y) : null;
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>The owner's process id from the shared memory block, or null if there is none (as in the app).</summary>
    internal static int? ReadOwnerProcessId(string prefix)
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting(InstanceNames.ProcessId(prefix), MemoryMappedFileRights.Read);
            using var view = map.CreateViewAccessor(0, sizeof(int), MemoryMappedFileAccess.Read);
            var pid = view.ReadInt32(0);
            return pid > 0 ? pid : null;
        }
        catch (Exception)
        {
            return null;
        }
    }
}
