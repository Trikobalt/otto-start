using System.Diagnostics;
using System.IO.MemoryMappedFiles;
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
/// <item>Otherwise start <c>OttoStart.exe</c> from the launcher's folder and exit. A process we start inherits our
/// right to take the foreground. It starts in the tray without opening the menu, as a direct start always has; the next
/// click toggles it.</item>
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
    /// <param name="start">Starts the app at the given path; false if that failed.</param>
    public static int Run(string prefix, string directory, Func<string, bool> start)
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
            return start(path) ? Started : StartFailed;
        }
        catch (Exception)
        {
            return Failed;
        }
    }

    /// <summary>Starts <paramref name="path"/> directly (no shell), in its own folder. False if that failed.</summary>
    public static bool StartProcess(string path)
    {
        try
        {
            using var process = Process.Start(new ProcessStartInfo(path)
            {
                UseShellExecute = false,
                WorkingDirectory = Path.GetDirectoryName(path) ?? "",
            });
            return process is not null;
        }
        catch (Exception)
        {
            return false;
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
