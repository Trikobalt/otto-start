using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

public class PanelPlacementTests
{
    // This machine's primary monitor: 2560x1440, 48 px taskbar at the bottom.
    private static readonly PixelRect Monitor = new(0, 0, 2560, 1440);
    private static readonly PixelRect Work = new(0, 0, 2560, 1392);
    private static readonly PixelRect BottomBar = new(0, 1392, 2560, 1440);

    [Fact]
    public void BottomTaskbar_100Percent_CentredWidth680_8AboveTheTaskbar()
    {
        var g = PanelPlacement.Compute(Monitor, Work, BottomBar, 1.0);

        Assert.Equal(TaskbarEdge.Bottom, g.Edge);
        Assert.Equal(680, g.WidthPx);
        Assert.Equal(680, g.PanelWidth);
        Assert.Equal(940, g.Left); // (2560 − 680) / 2
        Assert.Equal(1384, g.Anchor); // 1392 − 8
        Assert.Equal(1376, g.MaxHeightPx); // 1392 − 16
        Assert.Equal(1376, g.MaxPanelHeight);
        Assert.False(g.AnchoredAtTop);
        Assert.Equal(16, g.SlideFrom);

        Assert.Equal(new PixelRect(940, 1298, 1620, 1384), g.PanelRect(86));
    }

    [Theory]
    [InlineData(1.5, 3840, 2160, 72, 1020, 12)]
    [InlineData(2.0, 3840, 2160, 96, 1360, 16)]
    [InlineData(1.25, 2560, 1440, 60, 850, 10)]
    public void HighDpi_ScalesEverySizeByTheMonitorScale(double scale, int width, int height, int bar, int panelPx, int gapPx)
    {
        var monitor = new PixelRect(0, 0, width, height);
        var work = new PixelRect(0, 0, width, height - bar);
        var g = PanelPlacement.Compute(monitor, work, new PixelRect(0, height - bar, width, height), scale);

        Assert.Equal(panelPx, g.WidthPx);
        Assert.Equal(680, g.PanelWidth, 3);
        Assert.Equal(height - bar - gapPx, g.Anchor);
        Assert.Equal(height - bar - 2 * gapPx, g.MaxHeightPx);
        Assert.Equal(g.MaxHeightPx / scale, g.MaxPanelHeight, 6);
        Assert.Equal((width - panelPx) / 2, g.Left);
        Assert.Equal((int)Math.Round(16 * scale), g.SlidePx);
    }

    [Fact]
    public void NarrowWorkArea_UsesNinetyFourPercent()
    {
        // 1280 px at 200 % is 640 DIPs wide: 94 % = 601.6 DIPs (1203 px) < 680.
        var monitor = new PixelRect(0, 0, 1280, 800);
        var g = PanelPlacement.Compute(monitor, new PixelRect(0, 0, 1280, 704), new PixelRect(0, 704, 1280, 800), 2.0);

        Assert.Equal(1203, g.WidthPx);
        Assert.Equal(601.5, g.PanelWidth);
        Assert.Equal(38, g.Left); // (1280 − 1203) / 2
    }

    [Fact]
    public void SecondaryMonitor_UsesItsOwnCoordinates()
    {
        var monitor = new PixelRect(2560, 0, 5120, 1440);
        var g = PanelPlacement.Compute(monitor, new PixelRect(2560, 0, 5120, 1392), new PixelRect(2560, 1392, 5120, 1440), 1.0);

        Assert.Equal(2560 + 940, g.Left);
        Assert.Equal(1384, g.Anchor);
    }

    [Fact]
    public void MonitorLeftOfPrimary_NegativeCoordinates()
    {
        var monitor = new PixelRect(-1920, -200, 0, 880);
        var g = PanelPlacement.Compute(monitor, new PixelRect(-1920, -200, 0, 832), new PixelRect(-1920, 832, 0, 880), 1.0);

        Assert.Equal(-1920 + (1920 - 680) / 2, g.Left);
        Assert.Equal(824, g.Anchor);
        Assert.Equal(1032 - 16, g.MaxHeightPx); // work area 1032 high
    }

    [Theory]
    [InlineData(1392, 1440)] // auto-hide taskbar while shown
    [InlineData(1438, 1486)] // auto-hide taskbar slid away (2 px left on screen)
    public void AutoHideTaskbar_WorkAreaIsTheMonitor_PanelStaysClearOfTheTaskbar(int top, int bottom)
    {
        var g = PanelPlacement.Compute(Monitor, Monitor, new PixelRect(0, top, 2560, bottom), 1.0);

        Assert.Equal(TaskbarEdge.Bottom, g.Edge);
        Assert.Equal(new PixelRect(0, 0, 2560, 1392), g.ClearArea);
        Assert.Equal(1384, g.Anchor);
        Assert.Equal(1376, g.MaxHeightPx);
    }

    [Fact]
    public void NoTaskbarOnTheMonitor_WorkAreaBottom()
    {
        var g = PanelPlacement.Compute(Monitor, Monitor, null, 1.0);

        Assert.Equal(TaskbarEdge.Bottom, g.Edge);
        Assert.Equal(1432, g.Anchor);
        Assert.Equal(1424, g.MaxHeightPx);
    }

    [Fact]
    public void TopTaskbar_PanelHangs8BelowIt_AndGrowsDownwards()
    {
        var g = PanelPlacement.Compute(Monitor, new PixelRect(0, 48, 2560, 1440), new PixelRect(0, 0, 2560, 48), 1.0);

        Assert.Equal(TaskbarEdge.Top, g.Edge);
        Assert.True(g.AnchoredAtTop);
        Assert.Equal(-16, g.SlideFrom);
        Assert.Equal(940, g.Left);
        Assert.Equal(56, g.Anchor);
        Assert.Equal(new PixelRect(940, 56, 1620, 156), g.PanelRect(100));
        Assert.Equal(new PixelRect(940, 40, 1620, 156), g.PanelWindowRect(100)); // slide strip above
    }

    [Fact]
    public void LeftTaskbar_PanelNextToIt_BottomAligned()
    {
        var g = PanelPlacement.Compute(Monitor, new PixelRect(62, 0, 2560, 1440), new PixelRect(0, 0, 62, 1440), 1.0);

        Assert.Equal(TaskbarEdge.Left, g.Edge);
        Assert.Equal(70, g.Left);
        Assert.Equal(1432, g.Anchor);
        Assert.Equal(1424, g.MaxHeightPx);
    }

    [Fact]
    public void RightTaskbar_PanelNextToIt_BottomAligned()
    {
        var g = PanelPlacement.Compute(Monitor, new PixelRect(0, 0, 2498, 1440), new PixelRect(2498, 0, 2560, 1440), 1.0);

        Assert.Equal(TaskbarEdge.Right, g.Edge);
        Assert.Equal(2498 - 8 - 680, g.Left);
        Assert.Equal(1432, g.Anchor);
    }

    [Theory]
    [InlineData(0, 1392, 2560, 1440, TaskbarEdge.Bottom)]
    [InlineData(0, 0, 2560, 48, TaskbarEdge.Top)]
    [InlineData(0, -46, 2560, 2, TaskbarEdge.Top)] // auto-hide, slid away upwards
    [InlineData(0, 0, 62, 1440, TaskbarEdge.Left)]
    [InlineData(2498, 0, 2560, 1440, TaskbarEdge.Right)]
    [InlineData(2558, 0, 2620, 1440, TaskbarEdge.Right)] // auto-hide, slid away to the right
    public void EdgeOf_FromShapeAndPosition(int left, int top, int right, int bottom, TaskbarEdge expected) =>
        Assert.Equal(expected, PanelPlacement.EdgeOf(Monitor, new PixelRect(left, top, right, bottom)));

    [Fact]
    public void PanelRect_ClampsToMaxHeight_AndGrowsUpwards()
    {
        var g = PanelPlacement.Compute(Monitor, Work, BottomBar, 1.0);

        Assert.Equal(new PixelRect(940, 8, 1620, 1384), g.PanelRect(5000));
        Assert.Equal(new PixelRect(940, 1384, 1620, 1384), g.PanelRect(-3));
    }

    [Fact]
    public void PanelWindowRect_AddsTheSlideStripBelow()
    {
        var g = PanelPlacement.Compute(Monitor, Work, BottomBar, 1.5);

        Assert.Equal(g.PanelRect(129).Inflate(0, 0, 0, 24), g.PanelWindowRect(129));
    }

    [Fact]
    public void ShadowWindow_CoversTheShadowsReach_CutAtTheTaskbar()
    {
        var g = PanelPlacement.Compute(Monitor, Work, BottomBar, 1.0);

        // Panel (940,1298)-(1620,1384): 90 to the sides, 60 above, 120 below but only down to the work area.
        Assert.Equal(new PixelRect(850, 1238, 1710, 1392), g.ShadowWindowRect(86));
    }

    [Fact]
    public void ShadowWindow_CutAtTheMonitorEdges()
    {
        var g = PanelPlacement.Compute(Monitor, new PixelRect(62, 0, 2560, 1440), new PixelRect(0, 0, 62, 1440), 1.0);
        var shadow = g.ShadowWindowRect(g.MaxHeightPx);

        Assert.Equal(62, shadow.Left); // not over the left taskbar
        Assert.Equal(0, shadow.Top);
        Assert.Equal(1440, shadow.Bottom);
    }

    [Fact]
    public void ClearArea_NormalTaskbar_IsTheWorkArea() =>
        Assert.Equal(Work, PanelPlacement.ClearArea(Monitor, Work, BottomBar));

    [Fact]
    public void ClearArea_TaskbarThicknessCappedAtHalfTheMonitor() =>
        Assert.Equal(new PixelRect(0, 0, 2560, 720), PanelPlacement.ClearArea(Monitor, Monitor, new PixelRect(0, 100, 2560, 1440)));

    [Fact]
    public void InvalidScale_TreatedAs100Percent()
    {
        var g = PanelPlacement.Compute(Monitor, Work, BottomBar, 0);

        Assert.Equal(1, g.Scale);
        Assert.Equal(680, g.WidthPx);
    }

    [Fact]
    public void PixelRect_IntersectAndInflate()
    {
        var r = new PixelRect(10, 10, 20, 20);
        Assert.Equal(new PixelRect(15, 15, 20, 20), r.Intersect(new PixelRect(15, 15, 30, 30)));
        Assert.True(r.Intersect(new PixelRect(30, 30, 40, 40)).IsEmpty);
        Assert.Equal(new PixelRect(9, 8, 23, 24), r.Inflate(1, 2, 3, 4));
        Assert.Equal(new PixelRect(5, 6, 12, 14), PixelRect.FromSize(5, 6, 7, 8));
    }
}
