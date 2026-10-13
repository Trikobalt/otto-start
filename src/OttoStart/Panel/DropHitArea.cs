using System.Windows;

namespace OttoStart.Panel;

/// <summary>
/// Where the Pinned grid takes drops (step 12, pure): only the part of the grid that is visible in the body's scroll
/// viewport. A grid row scrolled under the header row is not a target, so a cursor over the search field (or below the
/// viewport) shows no indicator and drops nothing.
/// </summary>
public static class DropHitArea
{
    /// <param name="gridSize">The grid's size; its own coordinates start at (0, 0).</param>
    /// <param name="viewportInGrid">The body's viewport in the grid's coordinates.</param>
    /// <param name="at">The cursor in the grid's coordinates.</param>
    public static bool Contains(Size gridSize, Rect viewportInGrid, Point at)
    {
        var visible = new Rect(gridSize);
        visible.Intersect(viewportInGrid);
        return !visible.IsEmpty && visible.Contains(at);
    }
}
