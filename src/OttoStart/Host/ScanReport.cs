using System.Globalization;

namespace OttoStart.Host;

/// <summary>What a scan did, for the log. A null time means that part was reused from the previous scan.</summary>
public sealed record ScanReport(
    ScanKind Kind,
    int ShortcutApps, bool ShortcutsComplete, TimeSpan? ShortcutTime,
    int PackagedApps, bool PackagedComplete, TimeSpan? PackagedTime,
    TimeSpan Total)
{
    public override string ToString() => string.Create(CultureInfo.InvariantCulture,
        $"shortcuts {ShortcutApps} (complete {ShortcutsComplete}, {Ms(ShortcutTime)}), " +
        $"packaged {PackagedApps} (complete {PackagedComplete}, {Ms(PackagedTime)}), total {Total.TotalMilliseconds:F0} ms");

    private static string Ms(TimeSpan? time) =>
        time is { } t ? string.Create(CultureInfo.InvariantCulture, $"{t.TotalMilliseconds:F0} ms") : "reused";
}
