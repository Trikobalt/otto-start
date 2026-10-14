using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;

namespace OttoStart.Panel;

/// <summary>
/// Polite live-region announcements (step 13): the search results count and the "Folder created" hint. The element
/// carries <c>AutomationProperties.LiveSetting="Polite"</c> and its text as <c>AutomationProperties.Name</c>; after the text
/// changes, <see cref="Announce"/> raises LiveRegionChanged so Narrator reads it without moving focus.
/// </summary>
public static class LiveRegion
{
    /// <summary>Raises LiveRegionChanged for <paramref name="element"/> (only when a client listens). Returns whether it did.</summary>
    public static bool Announce(UIElement element)
    {
        if (!AutomationPeer.ListenerExists(AutomationEvents.LiveRegionChanged))
            return false;
        if (UIElementAutomationPeer.CreatePeerForElement(element) is not { } peer)
            return false;
        peer.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        return true;
    }

    /// <summary>Marks an element as a polite live region.</summary>
    public static void MakePolite(UIElement element) => AutomationProperties.SetLiveSetting(element, AutomationLiveSetting.Polite);
}
