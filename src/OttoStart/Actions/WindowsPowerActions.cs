using System.ComponentModel;
using System.Runtime.InteropServices;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Actions;

/// <summary>
/// The real power commands (handoff "Power menu"): sign out = <c>ExitWindowsEx(EWX_LOGOFF)</c>; sleep =
/// <c>SetSuspendState(false, false, false)</c>; restart / shut down = <c>InitiateShutdown</c> with no
/// grace period (the handoff's <c>shutdown /r|/s /t 0</c>; a full shutdown, not hybrid). Sleep, restart
/// and shut down first enable SE_SHUTDOWN_NAME in the process token (present but disabled for standard
/// users). Verified by code review only — never run in tests.
/// </summary>
public sealed class WindowsPowerActions : IPowerActions
{
    public void SignOut()
    {
        if (!ExitWindowsEx(EwxLogoff, ShutdownReasonPlannedOther))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Sleep()
    {
        EnableShutdownPrivilege();
        if (!SetSuspendState(hibernate: false, force: false, wakeupEventsDisabled: false))
            throw new Win32Exception(Marshal.GetLastWin32Error());
    }

    public void Restart() => Shutdown(ShutdownRestart);

    public void ShutDown() => Shutdown(ShutdownPowerOff);

    private static void Shutdown(uint flags)
    {
        EnableShutdownPrivilege();
        var error = InitiateShutdownW(null, null, 0, flags, ShutdownReasonPlannedOther);
        if (error != 0)
            throw new Win32Exception((int)error);
    }

    private static void EnableShutdownPrivilege()
    {
        if (!OpenProcessToken(GetCurrentProcess(), TokenAdjustPrivileges | TokenQuery, out var token))
            throw new Win32Exception(Marshal.GetLastWin32Error());
        try
        {
            if (!LookupPrivilegeValueW(null, SeShutdownName, out var luid))
                throw new Win32Exception(Marshal.GetLastWin32Error());
            var privileges = new TokenPrivileges { PrivilegeCount = 1, Luid = luid, Attributes = SePrivilegeEnabled };
            // AdjustTokenPrivileges succeeds with ERROR_NOT_ALL_ASSIGNED when the token lacks the privilege.
            if (!AdjustTokenPrivileges(token, false, ref privileges, 0, IntPtr.Zero, IntPtr.Zero)
                || Marshal.GetLastWin32Error() == ErrorNotAllAssigned)
                throw new Win32Exception(Marshal.GetLastWin32Error());
        }
        finally
        {
            CloseHandle(token);
        }
    }
}
