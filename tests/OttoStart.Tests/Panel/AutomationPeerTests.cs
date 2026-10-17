using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using OttoStart.Panel;
using OttoStart.Tests.Host;
using OttoStart.ViewModels;

namespace OttoStart.Tests.Panel;

/// <summary>Step 13: the UI Automation shape of the panel's items (List/ListItem, Tree/TreeItem, ExpandCollapse, live region).</summary>
public class AutomationPeerTests
{
    private static NavButton Item(string name, ItemRole role = ItemRole.ListItem)
    {
        var button = new NavButton { Role = role };
        AutomationProperties.SetName(button, name);
        return button;
    }

    private static AutomationPeer PeerOf(UIElement element) => UIElementAutomationPeer.CreatePeerForElement(element);

    private static string[] ChildNames(AutomationPeer peer) => (peer.GetChildren() ?? []).Select(c => c.GetName()).ToArray();

    [Fact]
    public void List_OfListItems_WithNamesAndHelpText() => UiThread.Run(() =>
    {
        var renamed = Item("Calc test");
        AutomationProperties.SetHelpText(renamed, "Calculator");
        var group = new ItemsGroup { Role = GroupRole.List, Child = new StackPanel { Children = { renamed, Item("Paint") } } };
        AutomationProperties.SetName(group, "Pinned");

        var peer = PeerOf(group);
        Assert.Equal(AutomationControlType.List, peer.GetAutomationControlType());
        Assert.Equal("Pinned", peer.GetName());
        Assert.Equal(["Calc test", "Paint"], ChildNames(peer));
        var first = peer.GetChildren()![0];
        Assert.Equal(AutomationControlType.ListItem, first.GetAutomationControlType());
        Assert.Equal("Calculator", first.GetHelpText());
        Assert.NotNull(first.GetPattern(PatternInterface.Invoke));
        Assert.Null(first.GetPattern(PatternInterface.ExpandCollapse)); // an app is not expandable
        Assert.Null(first.GetChildren()); // icon and label are covered by the name
    });

    [Fact]
    public void FolderTile_ExpandCollapse_RunsItsToggleCommand() => UiThread.Run(() =>
    {
        var open = false;
        var tile = Item("Office, folder, 3 apps");
        tile.Command = new RelayCommand(() =>
        {
            open = !open;
            tile.ExpandState = open;
        });
        tile.ExpandState = false;

        var provider = Assert.IsAssignableFrom<IExpandCollapseProvider>(PeerOf(tile).GetPattern(PatternInterface.ExpandCollapse));
        Assert.Equal(ExpandCollapseState.Collapsed, provider.ExpandCollapseState);
        provider.Collapse(); // already collapsed: nothing
        Assert.False(open);
        provider.Expand();
        Assert.True(open);
        Assert.Equal(ExpandCollapseState.Expanded, provider.ExpandCollapseState);
        provider.Expand(); // already expanded: nothing (the command toggles, so it must not run)
        Assert.True(open);
        provider.Collapse();
        Assert.False(open);
    });

    [Fact]
    public void Tree_FolderRowsNestTheirChildren() => UiThread.Run(() =>
    {
        // As AllAppsView: one A→Z list (DECISIONS 2026-10-17) where each folder is a StackPanel of the row and its children
        // host (a nested host) and each app a row.
        UIElement Folder(string name, bool expanded, params string[] children)
        {
            var host = new Border
            {
                Visibility = expanded ? Visibility.Visible : Visibility.Collapsed,
                Child = new StackPanel(),
            };
            ItemsGroup.SetIsNestedHost(host, true);
            foreach (var child in children)
                ((StackPanel)host.Child).Children.Add(Item(child, ItemRole.TreeItem));
            var row = Item(name, ItemRole.TreeItem);
            row.ExpandState = expanded;
            row.NestedItemsHost = host;
            return new StackPanel { Children = { row, host } };
        }

        var tree = new ItemsGroup
        {
            Role = GroupRole.Tree,
            Child = new StackPanel
            {
                Children =
                {
                    Folder("Git, 2 apps", true, "Git Bash", "Git GUI"), Item("Notepad", ItemRole.TreeItem),
                    Folder("Office, 2 apps", false, "Excel", "Word"), Item("Paint", ItemRole.TreeItem),
                },
            },
        };

        var peer = PeerOf(tree);
        Assert.Equal(AutomationControlType.Tree, peer.GetAutomationControlType());
        Assert.Equal(["Git, 2 apps", "Notepad", "Office, 2 apps", "Paint"], ChildNames(peer)); // children are not repeated at the top
        var git = peer.GetChildren()![0];
        Assert.Equal(AutomationControlType.TreeItem, git.GetAutomationControlType());
        Assert.Equal(["Git Bash", "Git GUI"], ChildNames(git));
        Assert.Equal(ExpandCollapseState.Expanded, ((IExpandCollapseProvider)git.GetPattern(PatternInterface.ExpandCollapse)).ExpandCollapseState);
        var office = peer.GetChildren()![2];
        Assert.Empty(ChildNames(office)); // collapsed: its rows are hidden
        Assert.Equal(ExpandCollapseState.Collapsed, ((IExpandCollapseProvider)office.GetPattern(PatternInterface.ExpandCollapse)).ExpandCollapseState);
    });

    [Fact]
    public void HiddenItemsAreLeftOut() => UiThread.Run(() =>
    {
        var hidden = Item("Hidden");
        hidden.Visibility = Visibility.Collapsed;
        var group = new ItemsGroup { Child = new StackPanel { Children = { Item("Shown"), hidden } } };
        Assert.Equal(["Shown"], ChildNames(PeerOf(group)));
    });

    [Fact]
    public void PlainNavButton_IsAButton() => UiThread.Run(() =>
        Assert.Equal(AutomationControlType.Button, PeerOf(new NavButton()).GetAutomationControlType()));

    [Fact]
    public void SearchCountLabel_IsTextNamedByItsAutomationName_AndPolite() => UiThread.Run(() =>
    {
        var label = new SpacedTextBlock { Text = "2 APPS" };
        Assert.Equal("2 APPS", PeerOf(label).GetName());
        AutomationProperties.SetName(label, "2 apps");
        LiveRegion.MakePolite(label);
        var peer = PeerOf(label);
        Assert.Equal(AutomationControlType.Text, peer.GetAutomationControlType());
        Assert.Equal("2 apps", peer.GetName());
        Assert.Equal(AutomationLiveSetting.Polite, peer.GetLiveSetting());
        // Raising the event is safe without a listener (no screen reader during tests).
        _ = LiveRegion.Announce(label);
    });
}
