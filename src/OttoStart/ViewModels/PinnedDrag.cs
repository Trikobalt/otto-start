using OttoStart.Core.State;

namespace OttoStart.ViewModels;

/// <summary>
/// The pure parts of dragging in Pinned (step 12; handoff "Dragging in Pinned", "Pinned grid"): the header hint text and
/// the mapping between Core's drop positions and the tile visuals. The hit zones themselves are Core's
/// (<see cref="StartState.PositionFor"/>, <see cref="StartState.CanMerge"/>).
/// </summary>
public static class PinnedDrag
{
    /// <summary>Header hint while an app is dragged (from the grid or out of the open folder).</summary>
    public const string AppHint = "Drop on an app to make a folder";

    /// <summary>Header hint while a folder is dragged (folders only reorder).</summary>
    public const string FolderHint = "Drop to reorder";

    /// <summary>The in-panel hint after a drop created a folder (handoff "Toasts": the one message we keep).</summary>
    public const string FolderCreatedHint = "Folder created — right-click it to rename";

    /// <summary>How long the "Folder created" hint stays (it also goes on the next press in the panel).</summary>
    public static readonly TimeSpan FolderCreatedHintDuration = TimeSpan.FromSeconds(6);

    public static string HintText(bool draggingFolder) => draggingFolder ? FolderHint : AppHint;

    /// <summary>The visual for a drop position: an insertion line before/after the target, or the merge highlight.</summary>
    public static DropIndicator IndicatorFor(DropPosition position) => position switch
    {
        DropPosition.Before => DropIndicator.Before,
        DropPosition.After => DropIndicator.After,
        DropPosition.Merge => DropIndicator.Merge,
        _ => DropIndicator.None,
    };

    /// <summary>
    /// The visual for the cursor at <paramref name="relativeX"/> (0 = the target tile's left edge, 1 = its right edge):
    /// left 28% before, right 28% after, middle 44% merge; split at 50% when the drop can't merge.
    /// </summary>
    public static DropIndicator IndicatorFor(double relativeX, bool canMerge) =>
        IndicatorFor(StartState.PositionFor(relativeX, canMerge));

    /// <summary>The drop position an indicator stands for (null for <see cref="DropIndicator.None"/>).</summary>
    public static DropPosition? PositionOf(DropIndicator indicator) => indicator switch
    {
        DropIndicator.Before => DropPosition.Before,
        DropIndicator.After => DropPosition.After,
        DropIndicator.Merge => DropPosition.Merge,
        _ => null,
    };
}
