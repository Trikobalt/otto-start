using System.Collections;

namespace OttoStart.Host;

/// <summary>
/// Keeps this process's environment current, so apps launched from Otto Start see PATH and other
/// changes made after login (REVIEW step 7, finding 1). <see cref="Refresh"/> runs on a WM_SETTINGCHANGE
/// "Environment" broadcast: it reads the registry, computes the changes with
/// <see cref="EnvironmentMerge"/>, and applies them to the process. The names the registry defined at
/// start-up are remembered (<see cref="Snapshot"/>) so that a variable deleted from the registry later
/// is removed from the process too; variables the registry never defined are never touched.
/// </summary>
public sealed class EnvironmentRefresher
{
    private readonly IEnvironmentSource _source;
    private readonly Logger _log;
    private readonly Func<IReadOnlyDictionary<string, string>> _getProcess;
    private readonly Action<string, string?> _setProcess;
    private IReadOnlySet<string> _registryNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    public EnvironmentRefresher(IEnvironmentSource source, Logger log)
        : this(source, log, ProcessEnvironment, Environment.SetEnvironmentVariable)
    {
    }

    /// <summary>Tests: a fake process environment.</summary>
    internal EnvironmentRefresher(IEnvironmentSource source, Logger log,
        Func<IReadOnlyDictionary<string, string>> getProcess, Action<string, string?> setProcess)
    {
        _source = source;
        _log = log;
        _getProcess = getProcess;
        _setProcess = setProcess;
    }

    /// <summary>Remembers which variables come from the registry. Call once at start-up; changes nothing.</summary>
    public void Snapshot()
    {
        if (_source.Read() is { } registry)
            _registryNames = registry.Names;
    }

    /// <summary>Re-reads the registry and applies the differences to the process environment. Never throws.</summary>
    public void Refresh()
    {
        try
        {
            if (_source.Read() is not { } registry)
            {
                _log.Warn("Environment refresh skipped: the registry environment could not be read");
                return;
            }

            var changes = EnvironmentMerge.Compute(_getProcess(), registry, _registryNames);
            foreach (var (name, value) in changes)
                _setProcess(name, value);
            _registryNames = registry.Names;

            var removed = changes.Where(c => c.Value is null).Select(c => c.Key).ToList();
            var set = changes.Where(c => c.Value is not null).Select(c => c.Key).ToList();
            var parts = new List<string>();
            if (set.Count > 0)
                parts.Add($"set {string.Join(", ", set)}");
            if (removed.Count > 0)
                parts.Add($"removed {string.Join(", ", removed)}");
            _log.Info($"Environment refreshed: {(parts.Count == 0 ? "no changes" : string.Join("; ", parts))}");
        }
        catch (Exception ex)
        {
            _log.Error("Environment refresh failed", ex);
        }
    }

    private static IReadOnlyDictionary<string, string> ProcessEnvironment()
    {
        var result = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (DictionaryEntry entry in Environment.GetEnvironmentVariables())
        {
            if (entry.Key is string name && entry.Value is string value)
                result[name] = value;
        }

        return result;
    }
}
