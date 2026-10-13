namespace OttoStart.Panel;

/// <summary>Whose window is in the foreground when a deactivation is checked.</summary>
public enum ForegroundOwner
{
    /// <summary>No foreground window (Windows is between activations): treated like another app.</summary>
    None,
    Popup,
    Panel,
    Other,
}

/// <summary>What a settled deactivation means while popups are involved.</summary>
public enum ActivationOutcome
{
    /// <summary>Activation is still ours (the popup has it): nothing to do.</summary>
    Nothing,

    /// <summary>The panel has it back (a click inside the panel): close only the popup.</summary>
    ClosePopup,

    /// <summary>The user went elsewhere: close the whole menu as a deactivation (reported to the toggle-race guard).</summary>
    CloseMenu,
}

/// <summary>
/// The rules for losing activation while a popup is open (step 11; pure, unit-tested). The popup window takes activation
/// from the panel, so neither window's Deactivated may close anything at once:
/// <list type="bullet">
/// <item>The panel's Deactivated is deferred (<see cref="ShouldDefer"/>) while a popup is open or a check is pending;
/// otherwise it closes the panel at once, as before step 11.</item>
/// <item>The deferred check (<see cref="Decide"/>) looks at the foreground window once the activation change has settled.</item>
/// </list>
/// </summary>
public static class PopupActivation
{
    public static bool ShouldDefer(bool popupOpen, bool checkPending) => popupOpen || checkPending;

    public static ActivationOutcome Decide(ForegroundOwner foreground, bool popupOpen) => foreground switch
    {
        ForegroundOwner.Popup => ActivationOutcome.Nothing,
        ForegroundOwner.Panel => popupOpen ? ActivationOutcome.ClosePopup : ActivationOutcome.Nothing,
        _ => ActivationOutcome.CloseMenu,
    };

    public static ForegroundOwner Classify(IntPtr foreground, IntPtr popup, IntPtr panel)
    {
        if (foreground == IntPtr.Zero)
            return ForegroundOwner.None;
        if (foreground == popup)
            return ForegroundOwner.Popup;
        return foreground == panel ? ForegroundOwner.Panel : ForegroundOwner.Other;
    }
}
