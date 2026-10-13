using System.ComponentModel;
using System.Runtime.InteropServices;
using OttoStart.Actions;

namespace OttoStart.Tests.Actions;

/// <summary>Records calls; a call whose argument is in a Fail* set throws like the real one would.</summary>
public sealed class FakeShell : IShellLauncher
{
    public List<string> Calls { get; } = [];

    public HashSet<string> FailOpen { get; } = [];

    public HashSet<string> FailActivate { get; } = [];

    public bool FailExplorer { get; set; }

    public void Open(string path, string? verb = null)
    {
        lock (Calls)
            Calls.Add($"open {verb ?? "-"} {path}");
        if (FailOpen.Contains(path))
            throw new Win32Exception(1223); // ERROR_CANCELLED: UAC declined
    }

    public void Activate(string appUserModelId)
    {
        lock (Calls)
            Calls.Add($"activate {appUserModelId}");
        if (FailActivate.Contains(appUserModelId))
            throw new COMException("activation failed", unchecked((int)0x80270254));
    }

    public void Explorer(string arguments)
    {
        lock (Calls)
            Calls.Add($"explorer {arguments}");
        if (FailExplorer)
            throw new Win32Exception(2);
    }
}
