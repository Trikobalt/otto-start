using System.Windows;
using System.Windows.Controls;

namespace OttoStart.Panel;

/// <summary>The Newly installed section's view. View only; the behaviour is in <see cref="ViewModels.NewlyInstalledViewModel"/>.</summary>
public partial class NewlyInstalledView : UserControl
{
    public NewlyInstalledView() => InitializeComponent();

    /// <summary>The cells (for keyboard navigation).</summary>
    public FrameworkElement ItemsRoot => Cells;
}
