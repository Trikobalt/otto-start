using System.Windows;
using System.Windows.Controls;

namespace OttoStart.Panel;

/// <summary>The All list's view. View only; the behaviour is in <see cref="ViewModels.AllAppsViewModel"/>.</summary>
public partial class AllAppsView : UserControl
{
    public AllAppsView() => InitializeComponent();

    /// <summary>The tree's rows (for keyboard navigation).</summary>
    public FrameworkElement ItemsRoot => Tree;

    /// <summary>"Expand all" / "Collapse all".</summary>
    public Button ToggleAllButton => ExpandAllButton;
}
