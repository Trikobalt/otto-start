using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

public class ForegroundWatchTests
{
    private static readonly IntPtr Other = new(0x1234);
    private const uint Own = 100;
    private const uint Them = 200;

    [Fact]
    public void ClosesWhenAnotherAppTookTheForeground() =>
        Assert.True(ForegroundWatch.ShouldClose(isOpen: true, isDragging: false, hadForeground: true, Other, Them, Own));

    [Theory]
    [InlineData(false, false, true)] // closed already
    [InlineData(true, true, true)] // during a drag: DragActivation decides
    [InlineData(true, false, false)] // never had the foreground (activation refused): stays until the next toggle
    public void DoesNotClose(bool isOpen, bool isDragging, bool hadForeground) =>
        Assert.False(ForegroundWatch.ShouldClose(isOpen, isDragging, hadForeground, Other, Them, Own));

    [Fact]
    public void DoesNotCloseForOurOwnWindows() =>
        Assert.False(ForegroundWatch.ShouldClose(true, false, true, Other, Own, Own));

    [Fact]
    public void DoesNotCloseWhileThereIsNoForegroundWindow() =>
        Assert.False(ForegroundWatch.ShouldClose(true, false, true, IntPtr.Zero, 0, Own));
}
