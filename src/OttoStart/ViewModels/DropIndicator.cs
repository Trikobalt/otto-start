namespace OttoStart.ViewModels;

/// <summary>
/// What a pinned grid tile shows while something is dragged over it (handoff "Dragging in Pinned"): nothing, the
/// insertion line in the gap to its left (<see cref="Before"/>) or right (<see cref="After"/>), or the merge highlight.
/// </summary>
public enum DropIndicator
{
    None,
    Before,
    After,
    Merge,
}
