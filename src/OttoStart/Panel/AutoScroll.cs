using System.Windows;

namespace OttoStart.Panel;

/// <summary>
/// Edge auto-scroll while dragging (step 12, pure): with the cursor inside the body's width and near its top or bottom
/// edge (within <see cref="EdgeZone"/> inside, or up to the same distance outside), the body scrolls toward that edge.
/// The step grows linearly from 1 DIP at the inner end of the zone to <see cref="MaxStep"/> at the edge and beyond.
/// One step per <see cref="Interval"/>.
/// </summary>
public static class AutoScroll
{
    /// <summary>Depth of the hot zone at each edge, in DIPs.</summary>
    public const double EdgeZone = 40;

    /// <summary>Largest step per tick, in DIPs (≈ 500 DIP/s at 60 ticks/s).</summary>
    public const double MaxStep = 8;

    public static readonly TimeSpan Interval = TimeSpan.FromMilliseconds(16);

    /// <summary>
    /// The scroll step for the cursor at <paramref name="cursor"/> relative to the body's viewport of
    /// <paramref name="width"/> × <paramref name="height"/> DIPs: negative scrolls up, positive down, 0 none.
    /// </summary>
    public static double Step(Point cursor, double width, double height)
    {
        if (width <= 0 || height <= 0 || cursor.X < 0 || cursor.X > width)
            return 0;
        // A viewport shorter than both zones: split it in half so the zones don't overlap.
        var zone = Math.Min(EdgeZone, height / 2);
        if (cursor.Y < zone && cursor.Y >= -EdgeZone)
            return -StepFor(zone - cursor.Y, zone);
        if (cursor.Y > height - zone && cursor.Y <= height + EdgeZone)
            return StepFor(cursor.Y - (height - zone), zone);
        return 0;
    }

    /// <summary><paramref name="depth"/>: how far into the zone (0 = its inner end, zone = the edge, more = outside).</summary>
    private static double StepFor(double depth, double zone) =>
        Math.Round(Math.Clamp(depth / zone, 0, 1) * (MaxStep - 1) + 1, 1);
}
