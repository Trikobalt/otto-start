using System.Diagnostics;
using System.Globalization;
using Microsoft.Win32;

namespace OttoStart.Host;

/// <summary>
/// The real environment keys: <c>HKLM\System\CurrentControlSet\Control\Session Manager\Environment</c>,
/// <c>HKCU\Volatile Environment</c> (plus its subkey for this session, e.g. <c>1</c>), and
/// <c>HKCU\Environment</c>. Only REG_SZ and REG_EXPAND_SZ values count; values are read unexpanded.
/// If a key can't be read (or the machine key is missing) the result is null: a partial read would
/// look like deleted variables.
/// </summary>
public sealed class RegistryEnvironmentSource : IEnvironmentSource
{
    public EnvironmentSnapshot? Read()
    {
        try
        {
            var session = Process.GetCurrentProcess().SessionId.ToString(CultureInfo.InvariantCulture);
            var machine = ReadKey(Registry.LocalMachine, @"System\CurrentControlSet\Control\Session Manager\Environment");
            if (machine is null)
                return null;
            return new EnvironmentSnapshot(
                machine,
                [.. ReadKey(Registry.CurrentUser, "Volatile Environment") ?? [], .. ReadKey(Registry.CurrentUser, $@"Volatile Environment\{session}") ?? []],
                ReadKey(Registry.CurrentUser, "Environment") ?? []);
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return null;
        }
    }

    /// <summary>The key's string values, or null if the key doesn't exist. Throws if it can't be read.</summary>
    private static List<EnvironmentVariable>? ReadKey(RegistryKey hive, string path)
    {
        using var key = hive.OpenSubKey(path);
        if (key is null)
            return null;
        var result = new List<EnvironmentVariable>();
        foreach (var name in key.GetValueNames())
        {
            if (name.Length == 0)
                continue;
            var kind = key.GetValueKind(name);
            if (kind is not (RegistryValueKind.String or RegistryValueKind.ExpandString))
                continue;
            if (key.GetValue(name, null, RegistryValueOptions.DoNotExpandEnvironmentNames) is string value)
                result.Add(new EnvironmentVariable(name, value, kind == RegistryValueKind.ExpandString));
        }

        return result;
    }
}
