using System.Text;

namespace OttoStart.Host;

/// <summary>
/// Rebuilds a process environment from the registry the way Explorer does after a WM_SETTINGCHANGE
/// "Environment" broadcast. Pure: no registry or process access, so it is unit-tested.
/// <list type="number">
/// <item>Start from the current process environment, so variables Windows sets per process or session
/// (SystemRoot, COMPUTERNAME, USERNAME, ...) are kept and can be used in expansions.</item>
/// <item>Machine variables: REG_SZ first, then REG_EXPAND_SZ expanded against what is there so far.</item>
/// <item>Volatile variables, then user variables the same way; a user variable replaces a machine one,
/// except <c>Path</c>, which becomes machine Path + ";" + user Path.</item>
/// <item>A variable that the registry defined last time (<paramref name="previousRegistryNames"/>) but no
/// longer defines is removed. Anything else not in the registry is left alone.</item>
/// </list>
/// <c>%NAME%</c> with an unknown NAME stays as written, like <c>ExpandEnvironmentStrings</c>.
/// </summary>
public static class EnvironmentMerge
{
    /// <summary>
    /// The changes to apply: name → new value, or null to remove. Only variables whose value differs
    /// (ordinal) from <paramref name="current"/> are listed.
    /// </summary>
    public static IReadOnlyDictionary<string, string?> Compute(
        IReadOnlyDictionary<string, string> current,
        EnvironmentSnapshot registry,
        IReadOnlySet<string> previousRegistryNames)
    {
        var env = new Dictionary<string, string>(current, StringComparer.OrdinalIgnoreCase);
        var registryNames = registry.Names;

        foreach (var name in previousRegistryNames)
        {
            if (!registryNames.Contains(name))
                env.Remove(name);
        }

        Apply(env, registry.Machine, machinePath: null);
        var machinePath = registry.Machine.Any(IsPath) ? env.GetValueOrDefault("Path") : null;
        Apply(env, registry.Volatile, machinePath: null);
        Apply(env, registry.User, machinePath);

        var changes = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
        foreach (var (name, value) in env)
        {
            if (!current.TryGetValue(name, out var old) || !string.Equals(old, value, StringComparison.Ordinal))
                changes[name] = value;
        }

        foreach (var name in current.Keys)
        {
            if (!env.ContainsKey(name))
                changes[name] = null;
        }

        return changes;
    }

    /// <summary>Replaces each <c>%NAME%</c> that names a variable in <paramref name="env"/>; others stay as written.</summary>
    public static string Expand(string value, IReadOnlyDictionary<string, string> env)
    {
        if (!value.Contains('%'))
            return value;
        var result = new StringBuilder(value.Length);
        var i = 0;
        while (i < value.Length)
        {
            var start = value.IndexOf('%', i);
            var end = start < 0 ? -1 : value.IndexOf('%', start + 1);
            if (end < 0)
            {
                result.Append(value, i, value.Length - i);
                break;
            }

            result.Append(value, i, start - i);
            var name = value.Substring(start + 1, end - start - 1);
            if (name.Length > 0 && env.TryGetValue(name, out var replacement))
            {
                result.Append(replacement);
                i = end + 1;
            }
            else
            {
                // Not a variable: keep the first '%' and continue from the second, which may open one.
                result.Append('%').Append(name);
                i = end;
            }
        }

        return result.ToString();
    }

    private static bool IsPath(EnvironmentVariable v) => string.Equals(v.Name, "Path", StringComparison.OrdinalIgnoreCase);

    private static void Apply(Dictionary<string, string> env, IReadOnlyList<EnvironmentVariable> variables, string? machinePath)
    {
        foreach (var expand in new[] { false, true })
        {
            foreach (var v in variables.Where(v => v.Expand == expand))
            {
                var value = expand ? Expand(v.Value, env) : v.Value;
                if (machinePath is not null && IsPath(v))
                    value = machinePath.Length == 0 ? value : value.Length == 0 ? machinePath : machinePath.TrimEnd(';') + ";" + value;
                env[v.Name] = value; // an existing name keeps its spelling (the dictionary ignores case)
            }
        }
    }
}
