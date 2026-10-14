using OttoStart.Core.Inventory;

namespace OttoStart.ViewModels;

/// <summary>A cell in the Newly installed grid (32 DIP icon with the New dot, name, date line).</summary>
public sealed class NewAppViewModel : AppItemViewModel
{
    private string _dateText;

    internal NewAppViewModel(AppEntry app, string name, string dateText, double dpiScale, IconProvider icons,
        Action<AppItemViewModel> activate)
        : base(app, name, NewlyInstalledViewModel.IconSize, dpiScale, icons, activate)
    {
        _dateText = dateText;
    }

    /// <summary>"Installed today", "Installed yesterday" or "Installed N days ago".</summary>
    public string DateText
    {
        get => _dateText;
        internal set
        {
            if (Set(ref _dateText, value))
                OnAutomationTextChanged();
        }
    }

    /// <summary>"{name}, new, installed {when}" (handoff "Accessibility").</summary>
    public override string AutomationName => AutomationText.NewlyInstalled(Name, DateText);
}
