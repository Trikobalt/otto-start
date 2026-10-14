using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace OttoStart.Panel;

/// <summary>
/// Wraps a section's items for UI Automation (step 13): it reports a List (pinned grid, open folder, Newly installed,
/// search results) or a Tree (All list) whose children are the <see cref="NavButton"/>s inside it. Layout-neutral (a
/// Decorator). An element marked <see cref="IsNestedHostProperty"/> (an All folder's child rows) is skipped: its rows
/// belong to their folder row (<see cref="NavButton.NestedItemsHost"/>).
/// </summary>
public class ItemsGroup : Decorator
{
    public static readonly DependencyProperty RoleProperty = DependencyProperty.Register(
        nameof(Role), typeof(GroupRole), typeof(ItemsGroup), new PropertyMetadata(GroupRole.List));

    public static readonly DependencyProperty IsNestedHostProperty = DependencyProperty.RegisterAttached(
        "IsNestedHost", typeof(bool), typeof(ItemsGroup), new PropertyMetadata(false));

    public GroupRole Role
    {
        get => (GroupRole)GetValue(RoleProperty);
        set => SetValue(RoleProperty, value);
    }

    public static bool GetIsNestedHost(DependencyObject element) => (bool)element.GetValue(IsNestedHostProperty);

    public static void SetIsNestedHost(DependencyObject element, bool value) => element.SetValue(IsNestedHostProperty, value);

    protected override AutomationPeer OnCreateAutomationPeer() => new ItemsGroupAutomationPeer(this);
}
