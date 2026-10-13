namespace OttoStart.Panel;

/// <summary>
/// A right-press in the panel that closed a popup must not open a new menu on its release (pure, UI thread). The release
/// may happen off the panel (the panel has no mouse capture) and never be seen, so the mark is also cleared by the next
/// press and when the panel hides.
/// </summary>
public sealed class RightReleaseSwallow
{
    public bool IsArmed { get; private set; }

    /// <summary>Any mouse press in the panel. Arms only for a right-press that closed a popup.</summary>
    public void OnPress(bool closedPopup, bool isRightButton) => IsArmed = closedPopup && isRightButton;

    /// <summary>A right-button release in the panel: true if it must be swallowed (used up either way).</summary>
    public bool OnRightRelease()
    {
        var armed = IsArmed;
        IsArmed = false;
        return armed;
    }

    public void Reset() => IsArmed = false;
}
