using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Media;
using OttoStart.Core.Inventory;
using OttoStart.Core.Settings;
using OttoStart.Core.State;
using OttoStart.Icons;
using OttoStart.Panel;
using OttoStart.ViewModels;

namespace OttoStart.Tests.Panel;

/// <summary>
/// Round-3 R2 on a real <see cref="PanelWindow"/> that is built and laid out by hand but never shown (nothing takes focus
/// on the desktop): the strip, the All block's minimum height, the sticky stack, the search view's strip, and the automatic
/// row reduction on the real layout. Run from <c>SettingsWindowTests</c>, which owns the process's one Application.
/// </summary>
internal static class PanelWindowScenarios
{
    private const double PanelWidth = 884;

    private sealed record Scene(PanelWindow Window, PanelViewModel Panel, FrameworkElement Root)
    {
        public void Layout()
        {
            Root.Measure(new Size(PanelWidth + 100, 2000));
            Root.Arrange(new Rect(0, 0, PanelWidth + 100, 2000));
            Root.UpdateLayout();
        }
    }

    private static AppEntry App(int i, bool recent) => new()
    {
        AppId = $"app{i:000}",
        Name = $"App{i:000}",
        InstallDate = recent ? DateTimeOffset.Now : DateTimeOffset.Now.AddYears(-1),
    };

    /// <summary>
    /// A panel of the given height (DIPs): <paramref name="pins"/> pinned apps, <paramref name="newApps"/> recently installed
    /// ones that are not pinned (Newly installed), and 20 old ones.
    /// </summary>
    private static Scene Build(double height, int pins, int newApps, int rowsMax)
    {
        var apps = Enumerable.Range(1, pins + newApps + 20).Select(i => App(i, i <= pins + newApps)).ToList();
        var state = new StartState();
        foreach (var app in apps.Take(pins))
            state.Pin(app.AppId);
        AppIcon Icon(AppEntry app, double dip, double scale) => new(app.AppId, IconCache.PixelSize(dip, scale));
        Task Launch(AppEntry _) => Task.CompletedTask;
        var panel = new PanelViewModel(new PinnedViewModel(Icon, Launch), new NewlyInstalledViewModel(Icon, Launch),
            new AllAppsViewModel(Icon, Launch), new SearchViewModel(Icon, Launch), TimeProvider.System);
        panel.ApplySettings(Settings.Default with { PinnedRowsMax = rowsMax });
        panel.PanelWidth = PanelWidth;
        panel.PanelHeight = height;
        panel.Update(state, new AppInventory(apps, isComplete: true), isReady: true);
        var window = new PanelWindow { DataContext = panel };
        var scene = new Scene(window, panel, (FrameworkElement)window.Content);
        scene.Layout();
        return scene;
    }

    public static void Run()
    {
        Strip();
        BlockMinimumHeight();
        Sticky();
        SearchView();
        RowReductionOnTheRealLayout();
    }

    private static double TopOf(FrameworkElement element, FrameworkElement ancestor) =>
        element.TransformToAncestor(ancestor).Transform(new Point(0, 0)).Y;

    private static double Shift(MenuStripView strip) => ((TranslateTransform)strip.Stack.RenderTransform).Y;

    private static void Strip()
    {
        var s = Build(774, pins: 30, newApps: 0, rowsMax: 4);
        var strip = s.Window.BrowseStrip;
        var buttons = new[] { strip.Settings, strip.StartMenu, strip.Power };
        Assert.Equal(49, strip.ActualWidth); // 48 + the 1 px line
        Assert.Equal(["Settings", "Windows Start menu", "Power"], buttons.Select(b => AutomationProperties.GetName(b)));
        Assert.Equal(["Settings", "Windows Start menu", "Power"], buttons.Select(b => (string)b.ToolTip));
        Assert.All(buttons, b => Assert.Equal((40.0, 40.0), (b.ActualWidth, b.ActualHeight)));
        // Top to bottom, 6 apart, 8 below the stack's top.
        Assert.Equal([8.0, 54.0, 100.0], buttons.Select(b => TopOf(b, strip.Stack)));
        // The header no longer holds the power button: the field spans the whole header (padding 16 each side).
        Assert.Equal(PanelWidth - 32, s.Window.SearchBox.ActualWidth);

        // Power: ExpandCollapse that follows the menu, and Expand from UI Automation clicks it.
        var peer = UIElementAutomationPeer.CreatePeerForElement(strip.Power);
        var expand = Assert.IsAssignableFrom<IExpandCollapseProvider>(peer.GetPattern(PatternInterface.ExpandCollapse));
        Assert.Equal(ExpandCollapseState.Collapsed, expand.ExpandCollapseState);
        var clicks = 0;
        strip.Power.Click += (_, _) => clicks++;
        expand.Expand();
        Assert.Equal(1, clicks);
        s.Window.SetPowerOpen(true);
        Assert.Equal(ExpandCollapseState.Expanded, expand.ExpandCollapseState);
        Assert.Equal(true, strip.Power.Tag);
        Assert.Equal(true, s.Window.SearchStrip.Power.Tag);
        s.Window.SetPowerOpen(false);
        Assert.Equal(ExpandCollapseState.Collapsed, expand.ExpandCollapseState);
        Assert.Null(UIElementAutomationPeer.CreatePeerForElement(strip.Settings).GetPattern(PatternInterface.ExpandCollapse));
    }

    private static void BlockMinimumHeight()
    {
        // A short All list (one old app): the block is still 154 tall below its 1 px rule, and so is the strip.
        var s = Build(774, pins: 0, newApps: 0, rowsMax: 4);
        s.Panel.Update(new StartState(), new AppInventory([App(1, recent: false)], isComplete: true), isReady: true);
        s.Layout();
        Assert.Equal(154, s.Window.BrowseStrip.ActualHeight);
    }

    private static void Sticky()
    {
        var s = Build(774, pins: 30, newApps: 0, rowsMax: 4);
        var w = s.Window;
        var scroller = w.BodyScroller;
        Assert.True(scroller.ScrollableHeight > 0);
        var stripHeight = w.BrowseStrip.ActualHeight;

        foreach (var offset in new[] { 0.0, 150.0, 600.0, scroller.ScrollableHeight })
        {
            scroller.ScrollToVerticalOffset(offset);
            s.Layout();
            w.UpdateStrips();
            var top = TopOf(w.BrowseStrip, scroller) + scroller.VerticalOffset;
            var expected = StickyStack.Offset(top, stripHeight, 154, scroller.VerticalOffset + scroller.ViewportHeight);
            Assert.Equal(expected, Shift(w.BrowseStrip));
            Assert.InRange(expected, 0, stripHeight - 154);
            // While any of the block is on screen the stack is at the viewport's bottom or the strip's natural bottom.
            var stackBottom = TopOf(w.BrowseStrip.Stack, scroller) + 154;
            if (TopOf(w.BrowseStrip, scroller) + 154 < scroller.ViewportHeight)
                continue;
            Assert.True(stackBottom <= scroller.ViewportHeight + 0.5 || expected == stripHeight - 154, $"offset {offset}: stack bottom {stackBottom}");
        }

        // At the very bottom the stack rests at the natural place: the bottom of the strip.
        Assert.Equal(stripHeight - 154, Shift(w.BrowseStrip), 0.5);
    }

    private static void SearchView()
    {
        var s = Build(774, pins: 5, newApps: 0, rowsMax: 4);
        s.Panel.SearchText = "app001"; // one result
        s.Layout();
        s.Window.FitSearchBlock();
        s.Layout();
        s.Window.UpdateStrips();
        var scroller = s.Window.SearchScroller;
        Assert.True(scroller.ViewportHeight > 300);
        Assert.Equal(scroller.ViewportHeight, s.Window.SearchBlock.ActualHeight + 18, 0.5); // the strip is as tall as the viewport
        Assert.Equal(s.Window.SearchBlock.ActualHeight, s.Window.SearchStrip.ActualHeight, 0.5);
        // Buttons at the bottom-left: the stack is at the strip's natural bottom position while the results are short.
        Assert.Equal(s.Window.SearchStrip.ActualHeight - 154, Shift(s.Window.SearchStrip), 0.5);
        Assert.Same(s.Window.SearchStrip.Power, s.Window.PowerButton); // the visible strip's button anchors the power menu
        s.Panel.SearchText = "";
        Assert.Same(s.Window.BrowseStrip.Power, s.Window.PowerButton);
    }

    /// <summary>The decision follows the measured layout: the most rows (up to the setting) with the whole stack visible, never below 1.</summary>
    private static void RowReductionOnTheRealLayout()
    {
        foreach (var (height, newApps) in new[] { (774.0, 6), (774.0, 0), (1044.0, 6), (500.0, 6), (300.0, 0) })
        {
            var s = Build(height, pins: 40, newApps, rowsMax: 5);
            Assert.Equal(newApps > 0, s.Panel.NewlyInstalled.HasItems);
            s.Window.FitPinnedRows(s.Layout);
            var rows = s.Panel.Pinned.VisibleRows;
            var scroller = s.Window.BodyScroller;
            Assert.InRange(rows, 1, 5);

            bool Fits()
            {
                s.Layout();
                return RowReduction.Fits(TopOf(s.Window.BrowseStrip, scroller) + scroller.VerticalOffset, scroller.ViewportHeight);
            }

            if (rows > 1)
                Assert.True(Fits(), $"{height}/{newApps}: {rows} rows should show the buttons");
            if (rows < 5)
            {
                s.Panel.Pinned.SetVisibleRows(rows + 1);
                Assert.False(Fits(), $"{height}/{newApps}: {rows + 1} rows should not have fit");
            }
        }

        // 1080p, 75 %, 8 columns, max 5: fewer rows with Newly installed visible than without (handoff screenshots 07 and 08).
        var withNew = Build(774, 40, 6, 5);
        withNew.Window.FitPinnedRows(withNew.Layout);
        var without = Build(774, 40, 0, 5);
        without.Window.FitPinnedRows(without.Layout);
        Assert.True(withNew.Panel.Pinned.VisibleRows < without.Panel.Pinned.VisibleRows);

        // Held back while expanded ("Show all" is the user's choice).
        var held = Build(300, 45, 6, 5);
        held.Panel.Pinned.SetVisibleRows(5);
        held.Panel.Pinned.ShowAll = true;
        held.Window.FitPinnedRows(held.Layout);
        Assert.Equal(5, held.Panel.Pinned.VisibleRows);
    }
}
