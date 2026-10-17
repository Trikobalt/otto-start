using System.Globalization;

namespace OttoStart.Host;

/// <summary>
/// The launcher-only command-line switch <c>--open-menu [x,y]</c> (DECISIONS 2026-10-17 "A pin click that starts Otto Start
/// also opens the menu"): the taskbar launcher found Otto Start not running and started it, so the menu opens once it is
/// ready, on the monitor of the click. <c>x,y</c> is the cursor position at the click in physical screen pixels; without it
/// the cursor position at the open is used. Every other start (the Run value at sign-in, a direct start) has no switch and
/// stays in the tray.
/// <para>This file is also compiled into <c>OttoStartLauncher</c> (linked, like <see cref="InstanceNames"/>), so both
/// programs write and read the switch with the same code. Keep it free of anything but the BCL.</para>
/// </summary>
internal static class OpenMenuSwitch
{
    public const string Name = "--open-menu";

    /// <summary>The arguments the launcher passes: the switch, and the click's position if known.</summary>
    public static string Arguments((int X, int Y)? point) =>
        point is { } p ? string.Create(CultureInfo.InvariantCulture, $"{Name} {p.X},{p.Y}") : Name;

    /// <summary>
    /// Whether <paramref name="args"/> holds the switch; <paramref name="point"/> is the position after it, or null if it
    /// is missing or malformed (the menu then opens on the cursor's monitor).
    /// </summary>
    public static bool TryParse(IReadOnlyList<string> args, out (int X, int Y)? point)
    {
        point = null;
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] != Name)
                continue;
            if (i + 1 < args.Count && args[i + 1].Split(',') is [var xs, var ys] &&
                int.TryParse(xs, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var x) &&
                int.TryParse(ys, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out var y))
                point = (x, y);
            return true;
        }

        return false;
    }
}
