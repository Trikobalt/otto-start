namespace OttoStart.Host;

/// <summary>
/// The per-user Run key (<c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>): one string value
/// per program started at login. Tests use a fake.
/// </summary>
public interface IRunKey
{
    string? GetValue(string name);

    void SetValue(string name, string value);

    /// <summary>Deletes the value; no error if it doesn't exist.</summary>
    void DeleteValue(string name);
}
