using OttoStart.Panel;
using OttoStart.Takeover;

namespace OttoStart.Tests.Takeover;

/// <summary>The mouse decisions and the Start-button hit-test (physical pixels). Pure: no hook is installed.</summary>
public class StartClickFilterTests
{
    // Two 2560x1440 monitors side by side (the second at 150 %: still physical pixels), taskbars 48 high at the bottom.
    private static readonly StartButtonMap Map = new(
        [new PixelRect(0, 1392, 2560, 1440), new PixelRect(2560, 1368, 5120, 1440)],
        [new PixelRect(0, 1392, 55, 1440), new PixelRect(3790, 1368, 3872, 1440)]);

    private readonly StartClickFilter _filter = new();

    [Theory]
    [InlineData(0, 1392, true)]
    [InlineData(54, 1439, true)]
    [InlineData(55, 1400, false)] // right edge exclusive
    [InlineData(10, 1391, false)]
    [InlineData(10, 1440, false)] // bottom edge exclusive
    [InlineData(3790, 1368, true)]
    [InlineData(3871, 1439, true)]
    [InlineData(3872, 1400, false)]
    [InlineData(2600, 1400, false)] // on the second taskbar, not its Start button
    [InlineData(-5, 1400, false)]
    public void HitTest_PhysicalPixels(int x, int y, bool expected) => Assert.Equal(expected, Map.IsOnStartButton(x, y));

    [Fact]
    public void LeftClickOnStart_SwallowsDownAndItsUp_TogglesWithTheDown()
    {
        var down = _filter.OnLeftDown(20, 1410, ours: false, Map);
        Assert.True(down.Swallow);
        Assert.Equal(TakeoverTrigger.StartButtonClick, down.Toggle);
        Assert.Equal(HookDecision.SwallowOnly, _filter.OnLeftUp(ours: false));

        // Only that one up: the next up passes.
        Assert.Equal(HookDecision.Pass, _filter.OnLeftUp(ours: false));
    }

    [Fact]
    public void LeftUpSwallowed_EvenIfReleasedElsewhere()
    {
        Assert.True(_filter.OnLeftDown(20, 1410, ours: false, Map).Swallow);
        // The up carries no point here: wherever the pointer went, the matching up is swallowed.
        Assert.True(_filter.OnLeftUp(ours: false).Swallow);
    }

    [Fact]
    public void LeftClickElsewhere_Passes()
    {
        Assert.Equal(HookDecision.Pass, _filter.OnLeftDown(500, 1410, ours: false, Map));
        Assert.Equal(HookDecision.Pass, _filter.OnLeftUp(ours: false));
        Assert.Equal(HookDecision.Pass, _filter.OnLeftDown(20, 500, ours: false, Map));
        Assert.Equal(HookDecision.Pass, _filter.OnLeftUp(ours: false));
    }

    [Fact]
    public void InjectedTaggedClick_Passes()
    {
        Assert.Equal(HookDecision.Pass, _filter.OnLeftDown(20, 1410, ours: true, Map));
        Assert.Equal(HookDecision.Pass, _filter.OnLeftUp(ours: true));
    }

    [Fact]
    public void StartButtonCoveredByAnotherWindow_ClickPasses()
    {
        // A full-screen Remote Desktop window over the taskbar: its own Start button is under the pointer.
        var covered = true;
        (int, int)? asked = null;
        var filter = new StartClickFilter((x, y) => { asked = (x, y); return !covered; });
        Assert.Equal(HookDecision.Pass, filter.OnLeftDown(20, 1410, ours: false, Map));
        Assert.Equal((20, 1410), asked);
        Assert.Equal(HookDecision.Pass, filter.OnLeftUp(ours: false));

        covered = false;
        Assert.True(filter.OnLeftDown(20, 1410, ours: false, Map).Swallow);
        Assert.True(filter.OnLeftUp(ours: false).Swallow);
    }

    [Fact]
    public void TaskbarCheck_AskedOnlyOnAStartButton()
    {
        var asks = 0;
        var filter = new StartClickFilter((_, _) => { asks++; return true; });
        filter.OnLeftDown(500, 1410, ours: false, Map);
        filter.OnLeftDown(20, 500, ours: false, Map);
        Assert.Equal(0, asks);
    }

    [Fact]
    public void NoRectanglesKnown_EverythingPasses()
    {
        Assert.Equal(HookDecision.Pass, _filter.OnLeftDown(20, 1410, ours: false, StartButtonMap.Empty));
        Assert.Equal(HookDecision.Pass, _filter.OnLeftUp(ours: false));
    }

    [Fact]
    public void Move_ReportsOnlyEnteringATaskbar()
    {
        Assert.False(_filter.OnMove(100, 100, Map));
        Assert.True(_filter.OnMove(100, 1400, Map));
        Assert.False(_filter.OnMove(200, 1400, Map));
        Assert.False(_filter.OnMove(3000, 1400, Map)); // still on a taskbar (the other one)
        Assert.False(_filter.OnMove(100, 100, Map));
        Assert.True(_filter.OnMove(3000, 1400, Map));
    }

    [Fact]
    public void SameAs_ComparesRectangles()
    {
        Assert.True(Map.SameAs(new StartButtonMap(Map.Taskbars.ToArray(), Map.StartButtons.ToArray())));
        Assert.False(Map.SameAs(new StartButtonMap(Map.Taskbars.ToArray(), [new PixelRect(0, 1392, 56, 1440)])));
        Assert.False(Map.SameAs(StartButtonMap.Empty));
    }
}
