using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using OttoStart.Interop;

namespace OttoStart.Actions;

/// <summary>The real <see cref="IShellLauncher"/>. Call on an STA thread (shell verbs and handlers expect one).</summary>
public sealed class ShellLauncher : IShellLauncher
{
    public void Open(string path, string? verb = null)
    {
        // No working directory: a .lnk then starts in its own "Start in" folder.
        var info = new ProcessStartInfo(path) { UseShellExecute = true };
        if (verb is not null)
            info.Verb = verb;
        Process.Start(info)?.Dispose();
    }

    public void Activate(string appUserModelId)
    {
        var manager = (IApplicationActivationManager)new ApplicationActivationManager();
        try
        {
            Marshal.ThrowExceptionForHR(manager.ActivateApplication(appUserModelId, null, 0, out _));
        }
        finally
        {
            Marshal.FinalReleaseComObject(manager);
        }
    }

    public void Explorer(string arguments)
    {
        var explorer = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "explorer.exe");
        Process.Start(new ProcessStartInfo(explorer, arguments) { UseShellExecute = false })?.Dispose();
    }
}
