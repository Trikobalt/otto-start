using OttoStart.Interop;

namespace OttoStart.Actions;

/// <summary>Opens the Windows Start menu with a Ctrl+Esc injected through <see cref="InjectedInput"/> (tagged, so the takeover hooks ignore it).</summary>
public sealed class WindowsStartMenu : IWindowsStartMenu
{
    public bool Open() => InjectedInput.SendCtrlEsc();
}
