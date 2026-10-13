namespace OttoStart.ViewModels;

/// <summary>What happened to the popup (<see cref="PopupViewModel.Changed"/>); the view places, shows or hides it.</summary>
public enum PopupChange
{
    /// <summary>A popup opened (or a new one replaced the old one at a new anchor).</summary>
    Opened,

    /// <summary>The rename popup replaced the right-click menu at the same anchor.</summary>
    Replaced,

    /// <summary>The popup closed.</summary>
    Closed,
}
