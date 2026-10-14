using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Media;

namespace OttoStart.Panel;

/// <summary>Automation peer of <see cref="ItemsGroup"/>: a List or Tree whose children are its visible items.</summary>
public sealed class ItemsGroupAutomationPeer(ItemsGroup owner) : FrameworkElementAutomationPeer(owner)
{
    protected override AutomationControlType GetAutomationControlTypeCore() =>
        ((ItemsGroup)Owner).Role == GroupRole.Tree ? AutomationControlType.Tree : AutomationControlType.List;

    protected override string GetClassNameCore() => nameof(ItemsGroup);

    protected override List<AutomationPeer> GetChildrenCore() => ItemPeers(Owner);

    /// <summary>
    /// The peers of the visible <see cref="NavButton"/>s under <paramref name="root"/>, in visual order, without looking
    /// inside a NavButton or a nested host (those rows belong to their folder row).
    /// </summary>
    internal static List<AutomationPeer> ItemPeers(DependencyObject root)
    {
        var peers = new List<AutomationPeer>();
        Collect(root, peers);
        return peers;
    }

    private static void Collect(DependencyObject parent, List<AutomationPeer> peers)
    {
        var count = VisualTreeHelper.GetChildrenCount(parent);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(parent, i);
            if (child is UIElement { Visibility: not Visibility.Visible } || ItemsGroup.GetIsNestedHost(child))
                continue;
            if (child is NavButton button)
            {
                if (UIElementAutomationPeer.CreatePeerForElement(button) is { } peer)
                    peers.Add(peer);
                continue;
            }

            Collect(child, peers);
        }
    }
}
