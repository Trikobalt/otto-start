namespace OttoStart.Panel;

/// <summary>
/// Where the panel goes on one monitor (result of <see cref="PanelPlacement.Compute"/>). Pixel values are
/// physical pixels of that monitor; <see cref="PanelWidth"/> and <see cref="MaxPanelHeight"/> are the same
/// sizes in DIPs at <see cref="Scale"/>, for the XAML. The panel's height follows its content, so the
/// rectangles are functions of the current height.
/// </summary>
public sealed record PanelGeometry(
    double Scale,
    TaskbarEdge Edge,
    PixelRect ClearArea,
    int Left,
    int Anchor,
    int WidthPx,
    int MaxHeightPx,
    int SlidePx,
    PixelRect ShadowExtentPx)
{
    /// <summary>Panel width in DIPs (exactly <see cref="WidthPx"/> at <see cref="Scale"/>).</summary>
    public double PanelWidth => WidthPx / Scale;

    /// <summary>Maximum panel height in DIPs; above it the body scrolls.</summary>
    public double MaxPanelHeight => MaxHeightPx / Scale;

    /// <summary>The panel grows downwards from a top taskbar; everywhere else it grows upwards.</summary>
    public bool AnchoredAtTop => Edge == TaskbarEdge.Top;

    /// <summary>
    /// The opening animation's start offset in DIPs: the panel rises 16 towards its final spot, away from
    /// the taskbar (from below normally, from above for a top taskbar).
    /// </summary>
    public double SlideFrom => AnchoredAtTop ? -PanelPlacement.Slide : PanelPlacement.Slide;

    public int ToPixels(double dip) => (int)Math.Round(dip * Scale);

    /// <summary>The visible panel for a content height in pixels (clamped to the maximum).</summary>
    public PixelRect PanelRect(int heightPx)
    {
        var height = Math.Clamp(heightPx, 0, MaxHeightPx);
        return AnchoredAtTop
            ? PixelRect.FromSize(Left, Anchor, WidthPx, height)
            : new PixelRect(Left, Anchor - height, Left + WidthPx, Anchor);
    }

    /// <summary>
    /// The panel window: exactly the panel, plus the slide distance on the side the opening animation starts
    /// from so the moving panel isn't cut off. That strip is fully transparent, so clicks go through it.
    /// </summary>
    public PixelRect PanelWindowRect(int heightPx)
    {
        var panel = PanelRect(heightPx);
        return AnchoredAtTop ? panel.Inflate(0, SlidePx, 0, 0) : panel.Inflate(0, 0, 0, SlidePx);
    }

    /// <summary>
    /// The click-through shadow window behind the panel: the panel plus the shadow's reach, cut to the
    /// clear area so the shadow never covers the taskbar or spills onto another monitor.
    /// </summary>
    public PixelRect ShadowWindowRect(int heightPx) =>
        PanelRect(heightPx)
            .Inflate(ShadowExtentPx.Left, ShadowExtentPx.Top, ShadowExtentPx.Right, ShadowExtentPx.Bottom)
            .Intersect(ClearArea);
}
