using System.Security.Principal;

namespace OttoStart.Host;

/// <summary>
/// The names of the single-instance objects (<see cref="SingleInstance"/>): a mutex, the toggle event and the
/// memory block with the owner's process id. They live in the session's <c>Local\</c> namespace and include the
/// user's SID, so they are per user and per session.
/// <para>This file is also compiled into <c>OttoStartLauncher</c> (linked, not referenced: the launcher has no
/// WPF), so both programs build the names with the same code. Keep it free of anything but the BCL.</para>
/// </summary>
internal static class InstanceNames
{
    /// <summary>Dev only: a suffix for the names, so an isolated test instance runs beside the real one.</summary>
    public const string SuffixVariable = "OTTOSTART_INSTANCE_SUFFIX";

    /// <summary>The default name prefix: <c>Local\OttoStart.&lt;user SID&gt;</c> (plus <see cref="SuffixVariable"/>'s value, if set).</summary>
    public static string DefaultPrefix =>
        $@"Local\OttoStart.{WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName}" +
        (Environment.GetEnvironmentVariable(SuffixVariable) is { Length: > 0 } suffix ? "." + suffix : "");

    /// <summary>The mutex the running instance owns.</summary>
    public static string Mutex(string prefix) => prefix + ".Instance";

    /// <summary>The auto-reset event a second start (or the launcher) sets to toggle the menu.</summary>
    public static string ToggleEvent(string prefix) => prefix + ".Show";

    /// <summary>The memory block holding the running instance's process id (an Int32 at offset 0).</summary>
    public static string ProcessId(string prefix) => prefix + ".Pid";
}
