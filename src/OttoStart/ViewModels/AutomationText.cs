namespace OttoStart.ViewModels;

/// <summary>Texts UI Automation announces (handoff "Accessibility"; step 13).</summary>
public static class AutomationText
{
    /// <summary>"1 app" or "N apps".</summary>
    public static string AppCount(int count) => count == 1 ? "1 app" : $"{count} apps";

    /// <summary>A Newly installed cell: "{name}, new, installed {when}" from its date line ("Installed 2 days ago").</summary>
    public static string NewlyInstalled(string name, string dateText)
    {
        var when = dateText.Length > 0 ? char.ToLowerInvariant(dateText[0]) + dateText[1..] : dateText;
        return $"{name}, new, {when}";
    }
}
