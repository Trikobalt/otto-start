using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;

namespace OttoStart.Panel;

/// <summary>
/// Automation peer of <see cref="NavButton"/>: its <see cref="NavButton.Role"/> as the control type, Invoke (from the
/// Button peer), ExpandCollapse when the button is expandable, and the nested child rows of an All folder as its children.
/// </summary>
public sealed class NavButtonAutomationPeer(NavButton owner) : ButtonAutomationPeer(owner), IExpandCollapseProvider
{
    private NavButton Button => (NavButton)Owner;

    protected override AutomationControlType GetAutomationControlTypeCore() => Button.Role switch
    {
        ItemRole.ListItem => AutomationControlType.ListItem,
        ItemRole.TreeItem => AutomationControlType.TreeItem,
        _ => AutomationControlType.Button,
    };

    protected override string GetClassNameCore() => nameof(NavButton);

    public override object? GetPattern(PatternInterface patternInterface) =>
        patternInterface == PatternInterface.ExpandCollapse && Button.ExpandState is not null ? this : base.GetPattern(patternInterface);

    /// <summary>Only the nested child rows (All folders); the icon and labels are described by the Name.</summary>
    protected override List<AutomationPeer>? GetChildrenCore() =>
        Button.NestedItemsHost is { Visibility: Visibility.Visible } host ? ItemsGroupAutomationPeer.ItemPeers(host) : null;

    public ExpandCollapseState ExpandCollapseState => ToState(Button.ExpandState);

    public void Expand() => SetExpanded(true);

    public void Collapse() => SetExpanded(false);

    internal static ExpandCollapseState ToState(bool? expanded) => expanded switch
    {
        true => ExpandCollapseState.Expanded,
        false => ExpandCollapseState.Collapsed,
        null => ExpandCollapseState.LeafNode,
    };

    private void SetExpanded(bool expand)
    {
        if (!IsEnabled())
            throw new ElementNotEnabledException();
        if (Button.ExpandState is not { } state)
            throw new InvalidOperationException("Not expandable.");
        // The command toggles (folder tile: open/close; All folder row: expand/collapse). A button without one (Power: its
        // click opens or closes the menu) is clicked.
        if (state == expand)
            return;
        if (Button.Command is { } command)
        {
            if (command.CanExecute(Button.CommandParameter))
                command.Execute(Button.CommandParameter);
        }
        else
        {
            Button.PerformClick();
        }
    }
}
