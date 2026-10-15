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
        Assert.Equal(720, g.HeightPx); // half of the 1440 monitor
        Assert.Equal(720, g.PanelHeight);
        Assert.False(g.AnchoredAtTop);
        Assert.Equal(16, g.SlideFrom);

        Assert.Equal(new PixelRect(940, 664, 1620, 1384), g.PanelRect);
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
        Assert.Equal(height / 2, g.HeightPx); // the fixed height is half the monitor in physical pixels at any scale
        Assert.Equal(height / 2 / scale, g.PanelHeight, 6);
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
        Assert.Equal(540, g.HeightPx); // half the 1080 monitor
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
        Assert.Equal(720, g.HeightPx);
    }

    [Fact]
    public void NoTaskbarOnTheMonitor_WorkAreaBottom()
    {
        var g = PanelPlacement.Compute(Monitor, Monitor, null, 1.0);

        Assert.Equal(TaskbarEdge.Bottom, g.Edge);
        Assert.Equal(1432, g.Anchor);
        Assert.Equal(720, g.HeightPx);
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
        Assert.Equal(new PixelRect(940, 56, 1620, 776), g.PanelRect);
        Assert.Equal(new PixelRect(940, 40, 1620, 776), g.PanelWindowRect); // slide strip above
    }

    [Fact]
    public void LeftTaskbar_PanelNextToIt_BottomAligned()
    {
        var g = PanelPlacement.Compute(Monitor, new PixelRect(62, 0, 2560, 1440), new PixelRect(0, 0, 62, 1440), 1.0);

        Assert.Equal(TaskbarEdge.Left, g.Edge);
        Assert.Equal(70, g.Left);
        Assert.Equal(1432, g.Anchor);
        Assert.Equal(new PixelRect(70, 712, 750, 1432), g.PanelRect);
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

    [Theory]
    [InlineData(1440, 1392, 720)]  // this machine: half the monitor
    [InlineData(2160, 2112, 1080)] // tall 4K monitor
    [InlineData(1441, 1393, 720)]  // odd height: rounded down
    [InlineData(768, 720, 384)]    // small laptop: still half
    [InlineData(600, 300, 284)]    // tall taskbar / short work area: capped at work area − 16
    [InlineData(400, 10, 0)]       // degenerate work area: never negative
    public void FixedHeight_HalfTheMonitor_CappedAtTheWorkAreaMinus16(int monitorHeight, int workHeight, int expected)
    {
        var monitor = new PixelRect(0, 0, 1920, monitorHeight);
        var g = PanelPlacement.Compute(monitor, new PixelRect(0, 0, 1920, workHeight),
            new PixelRect(0, workHeight, 1920, monitorHeight), 1.0);

        Assert.Equal(expected, g.HeightPx);
        Assert.Equal(expected, g.PanelRect.Height);
        Assert.Equal(workHeight - 8, g.PanelRect.Bottom);
    }

    [Theory]
    [InlineData(1.0)]
    [InlineData(1.25)]
    [InlineData(1.5)]
    [InlineData(2.0)]
    public void FixedHeight_IsTheSameShareOfTheMonitorAtEveryScale(double scale)
    {
        // 1920x1080 with a 48 DIP taskbar: the panel is 540 physical pixels at any scale; only the DIP value changes.
        var bar = (int)Math.Round(48 * scale);
        var monitor = new PixelRect(0, 0, 1920, 1080);
        var g = PanelPlacement.Compute(monitor, new PixelRect(0, 0, 1920, 1080 - bar), new PixelRect(0, 1080 - bar, 1920, 1080), scale);

        Assert.Equal(540, g.HeightPx);
        Assert.Equal(540 / scale, g.PanelHeight, 6);
        Assert.Equal(1080 - bar - (int)Math.Round(8 * scale), g.PanelRect.Bottom);
    }

    [Fact]
    public void FixedHeight_SmallMonitorAtHighScale_CappedInPixels()
    {
        // 1366x768 at 200 % with a 400 px taskbar: half = 384 px, but the work area leaves 368 − 2 × 16 px = 336.
        var monitor = new PixelRect(0, 0, 1366, 768);
        var g = PanelPlacement.Compute(monitor, new PixelRect(0, 0, 1366, 368), new PixelRect(0, 368, 1366, 768), 2.0);

        Assert.Equal(336, g.HeightPx);
        Assert.Equal(168, g.PanelHeight);
    }

    [Fact]
    public void FixedHeight_IndependentOfTheWorkAreaWhenItFits()
    {
        // Same monitor, taskbar 48 vs 96 high: the height stays half the monitor, only the anchor moves.
        var thin = PanelPlacement.Compute(Monitor, Work, BottomBar, 1.0);
        var thick = PanelPlacement.Compute(Monitor, new PixelRect(0, 0, 2560, 1344), new PixelRect(0, 1344, 2560, 1440), 1.0);

        Assert.Equal(thin.HeightPx, thick.HeightPx);
        Assert.Equal(thin.Anchor - 48, thick.Anchor);
    }

    [Fact]
    public void PanelWindowRect_AddsTheSlideStripBelow()
    {
        var g = PanelPlacement.Compute(Monitor, Work, BottomBar, 1.5);

        Assert.Equal(g.PanelRect.Inflate(0, 0, 0, 24), g.PanelWindowRect);
    }

    [Fact]
    public void ShadowWindow_CoversTheShadowsReach_CutAtTheTaskbar()
    {
        var g = PanelPlacement.Compute(Monitor, Work, BottomBar, 1.0);

        // Panel (940,664)-(1620,1384): 90 to the sides, 60 above, 120 below but only down to the work area.
        Assert.Equal(new PixelRect(850, 604, 1710, 1392), g.ShadowWindowRect);
    }

    [Fact]
    public void ShadowWindow_CutAtTheMonitorEdges()
    {
        var g = PanelPlacement.Compute(Monitor, new PixelRect(62, 0, 2560, 1440), new PixelRect(0, 0, 62, 1440), 1.0);
        var shadow = g.ShadowWindowRect;

        Assert.Equal(62, shadow.Left); // not over the left taskbar
        Assert.Equal(1440, shadow.Bottom);

        // A panel almost as tall as the clear area: the shadow is cut at the monitor's top too.
        var tall = PanelPlacement.Compute(Monitor, new PixelRect(62, 0, 2560, 736), new PixelRect(0, 0, 62, 1440), 1.0);
        Assert.Equal(0, tall.ShadowWindowRect.Top);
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
