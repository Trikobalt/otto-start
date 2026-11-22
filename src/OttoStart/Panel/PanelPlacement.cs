using OttoStart.Core.Settings;

namespace OttoStart.Panel;

/// <summary>
/// The panel's size and position on a monitor (handoff "Shell and window", round 3 README section 1 and overrides #3).
/// Pure math on physical pixels, so it is unit-tested; <see cref="ScreenQuery"/> supplies the real monitor data.
/// <list type="bullet">
/// <item>Width = columns × 106 + 36 (Pinned columns from the settings, 4 to 8; 8 columns = 884), capped at the clear
/// area's width − 16.</item>
/// <item>Height (fixed, DECISIONS 2026-10-14) = <c>round(clear height × menu height % / 100)</c> (the work area, no longer
/// the whole monitor; default 75 %), capped at clear height − 16 (8 above and below). It doesn't change with the content.</item>
/// <item>Bottom taskbar (and no taskbar): left edge 8 from the clear area's left, or centred in the clear area when the
/// position is Centered; bottom edge 8 above the taskbar. Top taskbar: same, top edge 8 below it. Left/right taskbar: 8
/// from the taskbar (or centred), bottom edge 8 above the bottom of the screen.</item>
/// <item>The clear area is the work area, also kept clear of the taskbar itself: with an auto-hide taskbar
/// the work area is the whole monitor, so the taskbar's thickness is taken off its edge.</item>
/// </list>
/// </summary>
public static class PanelPlacement
{
    /// <summary>Width of one Pinned column in DIPs (tiles never stretch).</summary>
    public const double ColumnWidth = 106;

    /// <summary>Body padding (18 each side) added to the columns' width.</summary>
    public const double BodyPadding = 36;

    /// <summary>Panel width in DIPs for a Pinned column count: columns × 106 + 36.</summary>
    public static double WidthFor(int columns) => columns * ColumnWidth + BodyPadding;

    /// <summary>Space between the panel and the taskbar (and the opposite screen edge), DIPs.</summary>
    public const double Gap = 8;

    /// <summary>The opening animation's slide distance, DIPs.</summary>
    public const double Slide = 16;

    // DropShadowEffect BlurRadius 90, ShadowDepth 30 downwards: the shadow reaches about 90 to the sides,
    // 90 − 30 above and 90 + 30 below the panel (DIPs).
    public const double ShadowSide = 90;
    public const double ShadowAbove = 60;
    public const double ShadowBelow = 120;

    public static PanelGeometry Compute(PixelRect monitor, PixelRect workArea, PixelRect? taskbar, double scale,
        Settings? settings = null)
    {
        settings = (settings ?? Settings.Default).Clamped();
        if (!(scale > 0))
            scale = 1;
        var edge = taskbar is { } bar ? EdgeOf(monitor, bar) : TaskbarEdge.Bottom;
        var clear = ClearArea(monitor, workArea, taskbar);
        var gap = Px(Gap, scale);
        var width = Math.Max(0, Math.Min(Px(WidthFor(settings.PinnedColumns), scale), clear.Width - 2 * gap));
        var height = Math.Max(0, Math.Min((int)Math.Round(clear.Height * settings.MenuHeightPercent / 100.0), clear.Height - 2 * gap));

        var left = settings.Position == MenuPosition.Center
            ? clear.Left + (clear.Width - width) / 2
            : edge == TaskbarEdge.Right ? clear.Right - gap - width : clear.Left + gap;
        var anchor = edge == TaskbarEdge.Top ? clear.Top + gap : clear.Bottom - gap;

        var shadow = new PixelRect(Px(ShadowSide, scale), Px(ShadowAbove, scale), Px(ShadowSide, scale), Px(ShadowBelow, scale));
        return new PanelGeometry(scale, edge, clear, left, anchor, width, height, Px(Slide, scale), shadow);
    }

    /// <summary>
    /// Which edge a taskbar is on, from its shape and position: wider than tall → top or bottom, whichever
    /// half of the monitor its centre is in; otherwise left or right. Works for an auto-hide taskbar
    /// that is slid mostly off the screen too.
    /// </summary>
    public static TaskbarEdge EdgeOf(PixelRect monitor, PixelRect taskbar)
    {
        if (taskbar.Width >= taskbar.Height)
            return taskbar.Top + taskbar.Bottom > monitor.Top + monitor.Bottom ? TaskbarEdge.Bottom : TaskbarEdge.Top;
        return taskbar.Left + taskbar.Right > monitor.Left + monitor.Right ? TaskbarEdge.Right : TaskbarEdge.Left;
    }

    /// <summary>
    /// The work area, additionally kept clear of the taskbar's full thickness on its edge. For a normal
    /// taskbar this changes nothing (the work area already excludes it); for an auto-hide taskbar (work
    /// area = monitor) it reserves the space the taskbar takes when shown. The thickness is capped at half
    /// the monitor.
    /// </summary>
    public static PixelRect ClearArea(PixelRect monitor, PixelRect workArea, PixelRect? taskbar)
    {
        var clear = workArea.Intersect(monitor);
        if (clear.IsEmpty)
            clear = monitor;
        if (taskbar is not { } bar)
            return clear;

        var edge = EdgeOf(monitor, bar);
        var horizontal = edge is TaskbarEdge.Bottom or TaskbarEdge.Top;
        var thickness = Math.Min(horizontal ? bar.Height : bar.Width, (horizontal ? monitor.Height : monitor.Width) / 2);
        return edge switch
        {
            TaskbarEdge.Bottom => clear with { Bottom = Math.Min(clear.Bottom, monitor.Bottom - thickness) },
            TaskbarEdge.Top => clear with { Top = Math.Max(clear.Top, monitor.Top + thickness) },
            TaskbarEdge.Left => clear with { Left = Math.Max(clear.Left, monitor.Left + thickness) },
            _ => clear with { Right = Math.Min(clear.Right, monitor.Right - thickness) },
        };
    }

    private static int Px(double dip, double scale) => (int)Math.Round(dip * scale);
}
