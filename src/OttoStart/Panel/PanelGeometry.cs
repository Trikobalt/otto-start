namespace OttoStart.Panel;

/// <summary>
/// Where the panel goes on one monitor (result of <see cref="PanelPlacement.Compute"/>). Pixel values are
/// physical pixels of that monitor; <see cref="PanelWidth"/> and <see cref="PanelHeight"/> are the same
/// sizes in DIPs at <see cref="Scale"/>, for the XAML. The panel's height is fixed (DECISIONS 2026-10-14
/// "Fixed panel height"): it does not follow its content, the body scrolls.
/// </summary>
public sealed record PanelGeometry(
    double Scale,
    TaskbarEdge Edge,
    PixelRect ClearArea,
    int Left,
    int Anchor,
    int WidthPx,
    int HeightPx,
    int SlidePx,
    PixelRect ShadowExtentPx)
{
    /// <summary>Panel width in DIPs (exactly <see cref="WidthPx"/> at <see cref="Scale"/>).</summary>
    public double PanelWidth => WidthPx / Scale;

    /// <summary>Panel height in DIPs (exactly <see cref="HeightPx"/> at <see cref="Scale"/>).</summary>
    public double PanelHeight => HeightPx / Scale;

    /// <summary>The panel hangs down from a top taskbar; everywhere else it stands on its bottom edge.</summary>
    public bool AnchoredAtTop => Edge == TaskbarEdge.Top;

    /// <summary>
    /// The opening animation's start offset in DIPs: the panel rises 16 towards its final spot, away from
    /// the taskbar (from below normally, from above for a top taskbar).
    /// </summary>
    public double SlideFrom => AnchoredAtTop ? -PanelPlacement.Slide : PanelPlacement.Slide;

    public int ToPixels(double dip) => (int)Math.Round(dip * Scale);

    /// <summary>The visible panel.</summary>
    public PixelRect PanelRect => AnchoredAtTop
        ? PixelRect.FromSize(Left, Anchor, WidthPx, HeightPx)
        : new PixelRect(Left, Anchor - HeightPx, Left + WidthPx, Anchor);

    /// <summary>
    /// The panel window while the opening slide runs: the panel plus the slide distance on the side the animation
    /// starts from so the moving panel isn't cut off. That strip is fully transparent, so clicks go through it.
    /// </summary>
    public PixelRect PanelWindowRect => AnchoredAtTop ? PanelRect.Inflate(0, SlidePx, 0, 0) : PanelRect.Inflate(0, 0, 0, SlidePx);

    /// <summary>
    /// The click-through shadow window behind the panel: the panel plus the shadow's reach, cut to the
    /// clear area so the shadow never covers the taskbar or spills onto another monitor.
    /// </summary>
    public PixelRect ShadowWindowRect =>
        PanelRect
            .Inflate(ShadowExtentPx.Left, ShadowExtentPx.Top, ShadowExtentPx.Right, ShadowExtentPx.Bottom)
            .Intersect(ClearArea);
}
