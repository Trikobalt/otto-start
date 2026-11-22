namespace OttoStart.Actions;

/// <summary>Opens the real Windows Start menu (the strip's "Windows Start menu" button). Faked in tests: they never inject input.</summary>
public interface IWindowsStartMenu
{
    /// <summary>Asks Windows to open its Start menu. Returns whether the request was sent.</summary>
    bool Open();
}
