using System.IO;
using System.Security;

namespace OttoStart.Host;

/// <summary>
/// Start at login: the Run value <c>OttoStart</c> = the quoted exe path. Written only by the explicit
/// <c>--register-startup</c> / <c>--unregister-startup</c> commands, never on a normal launch
/// (DECISIONS 2026-10-13).
/// </summary>
public sealed class StartupRegistration
{
    public const string ValueName = "OttoStart";

    private readonly IRunKey _runKey;

    public StartupRegistration(IRunKey runKey, string exePath)
    {
        _runKey = runKey;
        ExePath = Path.GetFullPath(exePath);
    }

    public string ExePath { get; }

    /// <summary>The command line written to the Run value: the exe path in quotes (it may contain spaces).</summary>
    public string Command => $"\"{ExePath}\"";

    /// <summary>Whether the Run value points at this exe.</summary>
    public bool IsRegistered => string.Equals(_runKey.GetValue(ValueName), Command, StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Whether any Run value <c>OttoStart</c> exists (the settings toggle's state: Otto Start starts at sign-in, whichever
    /// copy the value points at; Task Manager's Startup tab can switch it off behind our back, so it is read from the
    /// registry each time).
    /// </summary>
    public bool IsEnabled => !string.IsNullOrEmpty(_runKey.GetValue(ValueName));

    /// <summary>Writes (or overwrites) the Run value. Returns false on a registry error.</summary>
    public bool Register(Logger log)
    {
        try
        {
            _runKey.SetValue(ValueName, Command);
            log.Info($"Startup registered: {Command}");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            log.Error("Startup registration failed", ex);
            return false;
        }
    }

    /// <summary>Removes the Run value, whatever it points at. Returns false on a registry error.</summary>
    public bool Unregister(Logger log)
    {
        try
        {
            _runKey.DeleteValue(ValueName);
            log.Info("Startup unregistered");
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or SecurityException)
        {
            log.Error("Startup unregistration failed", ex);
            return false;
        }
    }
}
