using System.Windows.Controls;

namespace OttoStart.Panel;

/// <summary>The menu strip's view (see the XAML). Behaviour lives in <see cref="PanelWindow"/> and <see cref="PanelController"/>.</summary>
public partial class MenuStripView : UserControl
{
    /// <summary>The button stack's height with its padding (<see cref="RowReduction.StackHeight"/>).</summary>
    public const double StackHeight = RowReduction.StackHeight;

    public MenuStripView() => InitializeComponent();

    public NavButton Settings => SettingsButton;

    public NavButton StartMenu => StartMenuButton;

    public NavButton Power => PowerButton;

    /// <summary>Moves the button stack down from the strip's top (<see cref="StickyStack.Offset"/>).</summary>
    public void SetStackOffset(double y)
    {
        if (StackShift.Y != y)
            StackShift.Y = y;
    }

    /// <summary>Power's menu is open (hover look, expanded state for UI Automation).</summary>
    public void SetPowerOpen(bool open)
    {
        PowerButton.Tag = open;
        PowerButton.ExpandState = open;
    }
}
