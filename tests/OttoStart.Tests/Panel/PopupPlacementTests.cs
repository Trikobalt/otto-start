using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

public class PopupPlacementTests
{
    // A 2560×1440 monitor with a 48 px bottom taskbar: the clear area is the work area.
    private static readonly PixelRect Area = new(0, 0, 2560, 1392);
    private const int Margin = 8;

    private static PixelRect At(int x, int y) => new(x, y, x, y);

    [Fact]
    public void Menu_OpensAtTheCursor_BelowRight()
    {
        var r = PopupPlacement.Compute(At(1000, 500), 224, 150, Area, Margin);
        Assert.Equal(PixelRect.FromSize(1000, 500, 224, 150), r);
    }

    [Fact]
    public void Menu_NearTheRightEdge_IsMovedInside_WithTheMargin()
    {
        var r = PopupPlacement.Compute(At(2500, 500), 224, 150, Area, Margin);
        Assert.Equal(2560 - 8 - 224, r.Left);
        Assert.Equal(500, r.Top);
    }

    [Fact]
    public void Menu_NearTheBottom_FlipsAboveTheCursor()
    {
        var r = PopupPlacement.Compute(At(1000, 1300), 224, 150, Area, Margin);
        Assert.Equal(1300 - 150, r.Top);
        Assert.Equal(1150, r.Top);
    }

    [Fact]
    public void Menu_ExactlyFitsAboveTheMargin_StaysBelow()
    {
        var r = PopupPlacement.Compute(At(1000, 1392 - 8 - 150), 224, 150, Area, Margin);
        Assert.Equal(1392 - 8 - 150, r.Top);
    }

    [Fact]
    public void Menu_FitsNeitherBelowNorAbove_IsPushedInside()
    {
        var small = new PixelRect(0, 0, 800, 300);
        var r = PopupPlacement.Compute(At(100, 120), 224, 200, small, Margin);
        Assert.Equal(300 - 8 - 200, r.Top); // as low as it fits
        Assert.True(r.Top >= 8);
    }

    [Fact]
    public void Menu_LargerThanTheArea_GoesToTheTopLeftMargin()
    {
        var tiny = new PixelRect(0, 0, 200, 100);
        var r = PopupPlacement.Compute(At(150, 50), 224, 150, tiny, Margin);
        Assert.Equal(8, r.Left);
        Assert.Equal(8, r.Top);
    }

    [Fact]
    public void Menu_NearTheLeftAndTopEdges_StaysInside()
    {
        var r = PopupPlacement.Compute(At(2, 3), 224, 150, Area, Margin);
        Assert.Equal(8, r.Left);
        Assert.Equal(8, r.Top);
    }

    [Fact]
    public void Menu_OnASecondaryMonitorWithNegativeCoordinates()
    {
        var left = new PixelRect(-1920, -200, 0, 880);
        var r = PopupPlacement.Compute(At(-30, 870), 224, 150, left, Margin);
        Assert.Equal(-8 - 224, r.Left);
        Assert.Equal(870 - 150, r.Top);
    }

    [Fact]
    public void Menu_FromTheKeyboard_OpensBelowTheItem_OrAboveIt()
    {
        var tile = new PixelRect(900, 600, 1006, 680);
        Assert.Equal(PixelRect.FromSize(900, 680, 224, 150), PopupPlacement.Compute(tile, 224, 150, Area, Margin));

        var lowTile = new PixelRect(900, 1300, 1006, 1380);
        Assert.Equal(PixelRect.FromSize(900, 1300 - 150, 224, 150), PopupPlacement.Compute(lowTile, 224, 150, Area, Margin));
    }

    [Fact]
    public void Rename_ReplacesTheMenuAtTheSameAnchor_KeptOnScreenTheSameWay()
    {
        var cursor = At(2400, 1250);
        var menu = PopupPlacement.Compute(cursor, 224, 146, Area, Margin);
        var rename = PopupPlacement.Compute(cursor, 272, 178, Area, Margin);
        Assert.Equal(2560 - 8 - 224, menu.Left);
        Assert.Equal(2560 - 8 - 272, rename.Left);
        Assert.Equal(1250 - 178, rename.Top); // flipped above like the menu
    }

    [Fact]
    public void PowerMenu_8ToTheRight_BottomAlignedWithTheButton()
    {
        var button = new PixelRect(27, 1300, 67, 1340);
        var r = PopupPlacement.Compute(button, 180, 138, Area, Margin, gap: 8, besideRight: true);
        Assert.Equal(75, r.Left);
        Assert.Equal(1340, r.Bottom);
        Assert.Equal(180, r.Width);
    }

    [Fact]
    public void PowerMenu_ButtonNearTheTop_IsPushedInsideTheMargin()
    {
        var button = new PixelRect(27, 20, 67, 60);
        var r = PopupPlacement.Compute(button, 180, 138, Area, Margin, gap: 8, besideRight: true);
        Assert.Equal(8, r.Top);
    }

    [Fact]
    public void PowerMenu_NoRoomOnTheRight_GoesToTheLeftOfTheButton()
    {
        var button = new PixelRect(2480, 1300, 2520, 1340);
        var r = PopupPlacement.Compute(button, 180, 138, Area, Margin, gap: 8, besideRight: true);
        Assert.Equal(2480 - 8 - 180, r.Left);
        Assert.Equal(1340, r.Bottom);
    }

    [Fact]
    public void PowerMenu_BottomAlignedButtonLowerThanTheAreaAllows_StaysInsideTheMargin()
    {
        var button = new PixelRect(27, 1360, 67, 1400);
        var r = PopupPlacement.Compute(button, 180, 138, Area, Margin, gap: 8, besideRight: true);
        Assert.Equal(1392 - 8, r.Bottom);
    }

    [Fact]
    public void Scaled_MarginAndGap_ArePixels()
    {
        Assert.Equal(12, PopupPlacement.Px(PopupPlacement.ScreenMargin, 1.5));
        Assert.Equal(12, PopupPlacement.Px(PopupPlacement.PowerMenuGap, 1.5));
        Assert.Equal(16, PopupPlacement.Px(PopupPlacement.ScreenMargin, 2));
        var r = PopupPlacement.Compute(At(3800, 500), 336, 225, new PixelRect(0, 0, 3840, 2088), 12);
        Assert.Equal(3840 - 12 - 336, r.Left);
    }

    [Fact]
    public void Shadow_ReachesAroundThePopup_CutToTheArea()
    {
        var popup = PixelRect.FromSize(1000, 500, 224, 150);
        Assert.Equal(new PixelRect(960, 476, 1264, 706), PopupPlacement.ShadowRect(popup, Area, 1));

        var low = PixelRect.FromSize(1000, 1230, 224, 150);
        Assert.Equal(1392, PopupPlacement.ShadowRect(low, Area, 1).Bottom); // never over the taskbar

        Assert.Equal(new PixelRect(940, 464, 1284, 734), PopupPlacement.ShadowRect(popup, Area, 1.5));
    }
}
