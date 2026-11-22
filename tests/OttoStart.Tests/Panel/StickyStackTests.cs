using OttoStart.Panel;

namespace OttoStart.Tests.Panel;

/// <summary>The strip's sticky button stack (round-3 handoff §5): clamp(viewBottom - sectionTop - stackH, 0, sectionH - stackH).</summary>
public class StickyStackTests
{
    // A strip 1000 tall starting at 700 in the content; the stack is 154.
    [Theory]
    [InlineData(0, 0)]       // viewport bottom above the strip's top: the stack stays at the strip's top
    [InlineData(800, 0)]     // the viewport ends 100 into the strip, less than the stack: still the top
    [InlineData(854, 0)]     // exactly one stack height in
    [InlineData(1000, 146)]  // rises to the viewport bottom
    [InlineData(1700, 846)]  // the viewport bottom is the strip's bottom: the natural place
    [InlineData(5000, 846)]  // scrolled past: never below the natural place
    public void StackFollowsTheViewportBottom_WithinTheStrip(double viewBottom, double expected) =>
        Assert.Equal(expected, StickyStack.Offset(700, 1000, 154, viewBottom));

    [Fact]
    public void ShortStrip_TheStackCannotMove()
    {
        Assert.Equal(0, StickyStack.Offset(300, 154, 154, 2000));
        Assert.Equal(0, StickyStack.Offset(300, 100, 154, 2000)); // shorter than the stack: never negative
    }

    [Fact]
    public void AtScrollZero_TheStackIsAtTheBottomOfTheViewport_OrTheStripsTop()
    {
        // The strip starts at 500 with the minimum height: the block fits in a 774 viewport, the stack rests at 0.
        Assert.Equal(0, StickyStack.Offset(500, 154, 154, 774));
        // A long list: the strip is 3000 tall; the stack sits at the viewport bottom: 774 - 500 - 154.
        Assert.Equal(120, StickyStack.Offset(500, 3000, 154, 774));
    }
}
