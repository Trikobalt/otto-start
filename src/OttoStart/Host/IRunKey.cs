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

    /// <summary>
    /// The value of the same name under <c>Explorer\StartupApproved\Run</c>, where Task Manager's Startup tab records
    /// Enable/Disable (binary; first byte odd = disabled); null if there is none.
    /// </summary>
    byte[]? GetApproval(string name);

    /// <summary>Deletes the StartupApproved value (Windows then treats the Run value as enabled); no error if it doesn't exist.</summary>
    void DeleteApproval(string name);
}
