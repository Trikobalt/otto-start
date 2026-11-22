namespace OttoStart.Panel;

/// <summary>
/// Where a popup goes (handoff "Right-click menu", "Rename popup", "Power menu"). Pure math on physical pixels, so it
/// is unit-tested. Popups are windows of their own, so they may extend past the panel; they are kept inside the clear
/// area of their monitor (the work area, also clear of an auto-hide taskbar: <see cref="PanelPlacement.ClearArea"/>)
/// with an 8 DIP margin.
/// <list type="bullet">
/// <item>Right-click menu and rename popup: the top-left corner at the anchor's bottom-left (the cursor is a
/// zero-size anchor; from the keyboard, the item). If it doesn't fit below, it goes above the anchor (as the
/// prototype does); if it fits neither way, it is pushed inside. Horizontally it is moved inside.</item>
/// <item>Power menu (round 3): to the right of the power button, its left edge <c>gap</c> (8 DIP) from the button and its
/// bottom edge aligned with the button's bottom (<c>besideRight</c>); if it doesn't fit on the right it goes to the left of
/// the button. Kept inside the area like the others.</item>
/// <item>A popup larger than the area is put at the area's top-left margin.</item>
/// </list>
/// </summary>
public static class PopupPlacement
{
    /// <summary>Distance kept from the edges of the clear area, DIPs.</summary>
    public const double ScreenMargin = 8;

    /// <summary>The power menu's distance to the right of the strip's power button, DIPs.</summary>
    public const double PowerMenuGap = 8;

    // PopupShadowEffect (BlurRadius 40, ShadowDepth 16 downwards): the shadow reaches about 40 to the sides,
    // 40 − 16 above and 40 + 16 below the popup (DIPs).
    public const double ShadowSide = 40;
    public const double ShadowAbove = 24;
    public const double ShadowBelow = 56;

    /// <param name="anchor">The cursor (zero-size) or the element the popup belongs to, in pixels.</param>
    /// <param name="width">Popup width in pixels.</param>
    /// <param name="height">Popup height in pixels.</param>
    /// <param name="area">The clear area of the anchor's monitor.</param>
    /// <param name="margin">Margin from the area's edges, pixels.</param>
    /// <param name="gap">Distance between the anchor and the popup, pixels (0 for menus, 8 DIP for the power menu).</param>
    /// <param name="besideRight">Place the popup to the right of the anchor, bottom edges aligned (the power menu), instead of below it.</param>
    public static PixelRect Compute(PixelRect anchor, int width, int height, PixelRect area, int margin, int gap = 0,
        bool besideRight = false)
    {
        var minX = area.Left + margin;
        var maxX = area.Right - margin - width;
        var minY = area.Top + margin;
        var maxY = area.Bottom - margin - height;
        if (besideRight)
        {
            var right = anchor.Right + gap;
            if (right > maxX && anchor.Left - gap - width >= minX)
                right = anchor.Left - gap - width;
            var bottomAligned = anchor.Bottom - height;
            return PixelRect.FromSize(maxX < minX ? minX : Math.Clamp(right, minX, maxX),
                maxY < minY ? minY : Math.Clamp(bottomAligned, minY, maxY), width, height);
        }

        var x = anchor.Left;
        x = maxX < minX ? minX : Math.Clamp(x, minX, maxX);

        var below = anchor.Bottom + gap;
        var above = anchor.Top - gap - height;
        int y;
        if (maxY < minY)
            y = minY;
        else if (below <= maxY)
            y = Math.Max(below, minY);
        else if (above >= minY)
            y = above;
        else
            y = Math.Clamp(below, minY, maxY);

        return PixelRect.FromSize(x, y, width, height);
    }

    /// <summary>The click-through shadow window: the popup plus the shadow's reach, cut to the clear area.</summary>
    public static PixelRect ShadowRect(PixelRect popup, PixelRect area, double scale) =>
        popup.Inflate(Px(ShadowSide, scale), Px(ShadowAbove, scale), Px(ShadowSide, scale), Px(ShadowBelow, scale))
            .Intersect(area);

    public static int Px(double dip, double scale) => (int)Math.Round(dip * scale);
}
