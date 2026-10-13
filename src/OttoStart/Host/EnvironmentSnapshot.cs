namespace OttoStart.Host;

/// <summary>
/// The registry's environment sources, in the order Windows applies them: machine
/// (<c>HKLM\System\CurrentControlSet\Control\Session Manager\Environment</c>), volatile
/// (<c>HKCU\Volatile Environment</c> and its per-session subkey), user (<c>HKCU\Environment</c>).
/// </summary>
public sealed record EnvironmentSnapshot(
    IReadOnlyList<EnvironmentVariable> Machine,
    IReadOnlyList<EnvironmentVariable> Volatile,
    IReadOnlyList<EnvironmentVariable> User)
{
    /// <summary>Every variable name the registry defines (case-insensitive).</summary>
    public IReadOnlySet<string> Names =>
        Machine.Concat(Volatile).Concat(User).Select(v => v.Name).ToHashSet(StringComparer.OrdinalIgnoreCase);
}
