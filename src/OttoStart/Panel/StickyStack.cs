namespace OttoStart.Panel;

/// <summary>
/// Where the strip's button stack sits inside its strip (round-3 handoff §5 "Sticky buttons"). Pure math, so it is
/// unit-tested; <c>PanelWindow</c> measures the inputs and applies the result as a translate transform.
/// </summary>
public static class StickyStack
{
    /// <summary>
    /// The stack's offset from the strip's top: it rises to the viewport's bottom while any of the section is on screen,
    /// never above the strip's top and never below its natural place at the bottom of the strip.
    /// </summary>
    /// <param name="sectionTop">The strip's top in the scroller's content, DIPs.</param>
    /// <param name="sectionHeight">The strip's height.</param>
    /// <param name="stackHeight">The button stack's height (154 with its padding).</param>
    /// <param name="viewBottom">The viewport's bottom in the scroller's content (vertical offset + viewport height).</param>
    public static double Offset(double sectionTop, double sectionHeight, double stackHeight, double viewBottom)
    {
        var max = Math.Max(0, sectionHeight - stackHeight);
        return Math.Clamp(viewBottom - sectionTop - stackHeight, 0, max);
    }
}
