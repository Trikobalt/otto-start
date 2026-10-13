using System.Windows;

namespace OttoStart.Theme;

/// <summary>
/// The theme's resource dictionaries (merged in App.xaml). Colours live alone in <c>Theme/Colors.xaml</c> and
/// every consumer uses <c>DynamicResource</c> for brushes, so the colour set can be swapped at run time
/// without touching the rest.
/// </summary>
public static class ThemeResources
{
    public static readonly Uri ColorsSource = new("pack://application:,,,/OttoStart;component/Theme/Colors.xaml");

    /// <summary>
    /// Switches between the design colours and high contrast. Called at start-up and on
    /// <c>SystemParameters.HighContrast</c> changes.
    /// <para>TODO(step 13): add <c>Theme/HighContrastColors.xaml</c> with the same keys mapped to
    /// <c>SystemColors</c> (accent, New dot, drag line and merge outline → <c>SystemColors.HighlightBrush</c>;
    /// handoff Accessibility), swap it in here in place of the Colors.xaml entry, and listen for
    /// <c>SystemParameters.StaticPropertyChanged</c> (HighContrast). Until then the design colours stay.</para>
    /// </summary>
    /// <returns>Whether the colour set changed.</returns>
    public static bool ApplyContrastMode(ResourceDictionary appResources, bool highContrast)
    {
        _ = appResources;
        _ = highContrast;
        return false;
    }
}
