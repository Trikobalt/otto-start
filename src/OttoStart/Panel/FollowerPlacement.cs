namespace OttoStart.Panel;

/// <summary>
/// Pure math for the drag follower (<see cref="DragFollower"/>, DECISIONS 2026-10-14 "Drag feel in Pinned"): where the
/// copy of the dragged icon goes for a cursor position, its bitmap size on a monitor, and how see-through it is.
/// Positions and sizes are physical pixels; the grab offset is in DIPs, so the icon keeps the same spot under the cursor
/// on monitors with different scales.
/// </summary>
public static class FollowerPlacement
{
    /// <summary>Opacity while the cursor is over the Pinned section (letting go drops there): slightly translucent.</summary>
    public const double Opacity = 0.8;

    /// <summary>Opacity outside the Pinned section (letting go cancels the drag).</summary>
    public const double DimmedOpacity = 0.3;

    /// <summary>
    /// Top-left of the follower for the cursor at (<paramref name="cursorX"/>, <paramref name="cursorY"/>): the point
    /// that was grabbed (<paramref name="grabX"/>, <paramref name="grabY"/> DIPs from the icon's top-left) stays under
    /// the cursor.
    /// </summary>
    public static (int X, int Y) TopLeft(int cursorX, int cursorY, double grabX, double grabY, double scale)
    {
        if (!(scale > 0))
            scale = 1;
        return (cursorX - (int)Math.Round(grabX * scale), cursorY - (int)Math.Round(grabY * scale));
    }

    /// <summary>The bitmap size in physical pixels for an icon of <paramref name="width"/> × <paramref name="height"/> DIPs (at least 1×1).</summary>
    public static (int Width, int Height) PixelSize(double width, double height, double scale)
    {
        if (!(scale > 0))
            scale = 1;
        return (Math.Max(1, (int)Math.Ceiling(width * scale - 0.001)), Math.Max(1, (int)Math.Ceiling(height * scale - 0.001)));
    }

    /// <summary>The window's constant alpha (0–255): <see cref="Opacity"/> over Pinned, <see cref="DimmedOpacity"/> elsewhere.</summary>
    public static byte Alpha(bool overPinned) => (byte)Math.Round(255 * (overPinned ? Opacity : DimmedOpacity));
}
