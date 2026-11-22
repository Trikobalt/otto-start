using System.Reflection;

namespace OttoStart;

/// <summary>The app's version, from <c>Directory.Build.props</c> (the single version source).</summary>
internal static class AppVersion
{
    public static string Text { get; } =
        typeof(AppVersion).Assembly.GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion
        ?? typeof(AppVersion).Assembly.GetName().Version?.ToString(3)
        ?? "?";
}
