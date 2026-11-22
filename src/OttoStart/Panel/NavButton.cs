using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace OttoStart.Panel;

/// <summary>
/// The Button of every app surface, pinned folder tile and All folder row (step 13). It behaves like a Button (click,
/// Enter and Space run its command) and tells UI Automation what it is:
/// <list type="bullet">
/// <item><see cref="Role"/>: ListItem (grids, results) or TreeItem (All list).</item>
/// <item><see cref="ExpandState"/> (null = not expandable): pinned folder tiles and All folder rows expose the
/// ExpandCollapse pattern; Expand/Collapse run the command when the state differs, and changes are announced.</item>
/// <item><see cref="NestedItemsHost"/>: for an All folder row, the element holding its child rows, which become the tree
/// item's children (so a screen reader knows their level).</item>
/// </list>
/// The visual content (icon, labels) is not exposed: the automation Name says it all.
/// </summary>
public class NavButton : Button
{
    public static readonly DependencyProperty RoleProperty = DependencyProperty.Register(
        nameof(Role), typeof(ItemRole), typeof(NavButton), new PropertyMetadata(ItemRole.Button));

    public static readonly DependencyProperty ExpandStateProperty = DependencyProperty.Register(
        nameof(ExpandState), typeof(bool?), typeof(NavButton), new PropertyMetadata(null, OnExpandStateChanged));

    public static readonly DependencyProperty NestedItemsHostProperty = DependencyProperty.Register(
        nameof(NestedItemsHost), typeof(UIElement), typeof(NavButton), new PropertyMetadata(null));

    public ItemRole Role
    {
        get => (ItemRole)GetValue(RoleProperty);
        set => SetValue(RoleProperty, value);
    }

    /// <summary>True = expanded, false = collapsed, null = not expandable.</summary>
    public bool? ExpandState
    {
        get => (bool?)GetValue(ExpandStateProperty);
        set => SetValue(ExpandStateProperty, value);
    }

    public UIElement? NestedItemsHost
    {
        get => (UIElement?)GetValue(NestedItemsHostProperty);
        set => SetValue(NestedItemsHostProperty, value);
    }

    /// <summary>A click from UI Automation (Expand/Collapse on a button without a command).</summary>
    internal void PerformClick() => OnClick();

    protected override AutomationPeer OnCreateAutomationPeer() => new NavButtonAutomationPeer(this);

    private static void OnExpandStateChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (UIElementAutomationPeer.FromElement((UIElement)d) is not NavButtonAutomationPeer peer)
            return;
        peer.RaisePropertyChangedEvent(ExpandCollapsePatternIdentifiers.ExpandCollapseStateProperty,
            NavButtonAutomationPeer.ToState((bool?)e.OldValue), NavButtonAutomationPeer.ToState((bool?)e.NewValue));
        peer.ResetChildrenCache();
    }
}
