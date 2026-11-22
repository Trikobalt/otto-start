namespace OttoStart.Core;

/// <summary>
/// Where Otto Start keeps its files (state.json, settings.json, log.txt): <c>%LOCALAPPDATA%\OttoStart</c>.
/// <para>Dev only: the environment variable <see cref="OverrideVariable"/> points it elsewhere, so an isolated test
/// instance (together with <c>OTTOSTART_INSTANCE_SUFFIX</c>, see <c>InstanceNames</c>) never touches the real state.</para>
/// </summary>
public static class DataFolder
{
    public const string OverrideVariable = "OTTOSTART_DATA_DIR";

    public static string Path =>
        Environment.GetEnvironmentVariable(OverrideVariable) is { Length: > 0 } dir
            ? System.IO.Path.GetFullPath(dir)
            : System.IO.Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OttoStart");
}
