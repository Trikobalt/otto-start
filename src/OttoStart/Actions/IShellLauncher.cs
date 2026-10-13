namespace OttoStart.Actions;

/// <summary>
/// The OS calls behind <see cref="SystemActions"/>. Every method throws on failure (e.g.
/// <see cref="System.ComponentModel.Win32Exception"/> when the user cancels UAC or the target is
/// missing); <see cref="SystemActions"/> logs it. Tests use a fake.
/// </summary>
public interface IShellLauncher
{
    /// <summary>ShellExecute a file (a .lnk or .url), optionally with a verb such as <c>runas</c>.</summary>
    void Open(string path, string? verb = null);

    /// <summary>Starts a packaged app via <c>IApplicationActivationManager.ActivateApplication</c>.</summary>
    void Activate(string appUserModelId);

    /// <summary>Starts <c>explorer.exe</c> with the given command line.</summary>
    void Explorer(string arguments);
}
