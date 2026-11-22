namespace OttoStart.Panel;

/// <summary>
/// Automatic Pinned row reduction (round-3 handoff §6): the largest row count from the setting down to 1 at which the whole
/// button stack is visible at scroll offset 0. Pure decision; the heights come from the real layout (the window lays out
/// at each row count and reports where the All block starts).
/// </summary>
public static class RowReduction
{
    /// <summary>The button stack's minimum block height: 3 × 40 + 2 × 6 gaps + 8 top + 14 bottom.</summary>
    public const double StackHeight = 154;

    /// <summary>The stack is entirely visible at scroll 0: the All block starts at <paramref name="allBlockTop"/>.</summary>
    public static bool Fits(double allBlockTop, double viewportHeight, double stackHeight = StackHeight) =>
        allBlockTop + stackHeight <= viewportHeight;

    /// <summary>
    /// The rows to show: the most from <paramref name="rowsMax"/> down to 1 for which <paramref name="blockTopAt"/> (lays out
    /// with that many rows and returns the All block's top) fits; never below 1.
    /// </summary>
    public static int Choose(int rowsMax, double viewportHeight, Func<int, double> blockTopAt)
    {
        for (var rows = Math.Max(1, rowsMax); rows > 1; rows--)
        {
            if (Fits(blockTopAt(rows), viewportHeight))
                return rows;
        }

        return 1;
    }
}
