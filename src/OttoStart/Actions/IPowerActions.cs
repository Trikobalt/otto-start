namespace OttoStart.Actions;

/// <summary>
/// The power menu's commands. Each throws <see cref="System.ComponentModel.Win32Exception"/> if Windows
/// refuses. NEVER call the real implementation from tests or during development; tests use a fake.
/// </summary>
public interface IPowerActions
{
    void SignOut();

    void Sleep();

    void Restart();

    void ShutDown();
}
