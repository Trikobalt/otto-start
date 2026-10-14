using System.IO.Packaging;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Effects;

namespace OttoStart.Theme;

/// <summary>
/// The theme's resource dictionaries (merged in App.xaml). Colours live alone in <c>Theme/Colors.xaml</c> and every
/// consumer uses <c>DynamicResource</c> for brushes, so the colour set can be swapped at run time without touching the
/// rest.
/// <para>High contrast (step 13, handoff "Accessibility"): while <c>SystemParameters.HighContrast</c> is on, the colour
/// set is replaced by <see cref="CreateHighContrastColors"/>, the same keys mapped to the current <c>SystemColors</c>. The
/// app calls <see cref="ApplyContrastMode"/> at start-up and again whenever the setting or the system colours change.</para>
/// </summary>
public static class ThemeResources
{
    public static readonly Uri ColorsSource = new("pack://application:,,,/OttoStart;component/Theme/Colors.xaml");

    /// <summary>Key of the marker string in each colour set: "Design" or "HighContrast".</summary>
    public const string ColorSetKey = "ThemeColorSet";

    public const string DesignSet = "Design";

    /// <summary>Text of a hovered or open item (Panel.ItemText): null in the design colours, HighlightText in high contrast.</summary>
    public const string HoverTextKey = "HoverTextBrush";
    public const string HighContrastSet = "HighContrast";

    /// <summary>
    /// The colour tokens and the system colour each one becomes in high contrast. Text is WindowText on Window; the dimmest
    /// token (Ink42: disabled menu items, the search result folder line) is GrayText. Hover and fill tints become the
    /// window colour and every line is WindowText. Hover (and a folder tile's open state) is a Highlight background with
    /// HighlightText (DECISIONS "High-contrast hover"; text via <c>HoverTextBrush</c> and Panel.ItemText). The accent (New
    /// dot and tag, drag line, merge outline, Save, Reset, rename border, drag hint) and the focus outline are Highlight,
    /// with HighlightText on it.
    /// </summary>
    public static IReadOnlyDictionary<string, Func<Color>> HighContrastMap { get; } = new Dictionary<string, Func<Color>>
    {
        ["Surface"] = () => SystemColors.WindowColor,
        ["SurfaceRaised"] = () => SystemColors.WindowColor,
        ["Ink"] = () => SystemColors.WindowTextColor,
        ["Ink92"] = () => SystemColors.WindowTextColor,
        ["Ink86"] = () => SystemColors.WindowTextColor,
        ["Ink85"] = () => SystemColors.WindowTextColor,
        ["Ink82"] = () => SystemColors.WindowTextColor,
        ["Ink80"] = () => SystemColors.WindowTextColor,
        ["Ink78"] = () => SystemColors.WindowTextColor,
        ["Ink75"] = () => SystemColors.WindowTextColor,
        ["Ink72"] = () => SystemColors.WindowTextColor,
        ["Ink70"] = () => SystemColors.WindowTextColor,
        ["Ink68"] = () => SystemColors.WindowTextColor,
        ["Ink65"] = () => SystemColors.WindowTextColor,
        ["Ink60"] = () => SystemColors.WindowTextColor,
        ["Ink50"] = () => SystemColors.WindowTextColor,
        ["Ink45"] = () => SystemColors.WindowTextColor,
        ["Ink42"] = () => SystemColors.GrayTextColor,
        ["InkHover"] = () => SystemColors.HighlightTextColor,
        ["OnIcon"] = () => SystemColors.HighlightTextColor,
        ["HoverInk"] = () => SystemColors.HighlightTextColor,
        ["PowerOpenInk"] = () => SystemColors.HighlightTextColor,
        ["Hover"] = () => SystemColors.HighlightColor,
        ["HoverInPanel"] = () => SystemColors.HighlightColor,
        ["HoverStrong"] = () => SystemColors.HighlightColor,
        ["Fill5"] = () => SystemColors.WindowColor,
        ["Fill6"] = () => SystemColors.WindowColor,
        ["Fill10"] = () => SystemColors.WindowColor,
        ["BorderPanel"] = () => SystemColors.WindowTextColor,
        ["BorderPopup"] = () => SystemColors.WindowTextColor,
        ["BorderStrong"] = () => SystemColors.WindowTextColor,
        ["Rule"] = () => SystemColors.WindowTextColor,
        ["IndentRule"] = () => SystemColors.WindowTextColor,
        ["Separator"] = () => SystemColors.WindowTextColor,
        ["ScrollThumb"] = () => SystemColors.WindowTextColor,
        ["Accent"] = () => SystemColors.HighlightColor,
        ["AccentMerge"] = () => SystemColors.WindowColor,
        ["FocusOutline"] = () => SystemColors.HighlightColor,
        ["Shadow"] = () => Colors.Black,
    };

    /// <summary>
    /// Switches the colour set in <paramref name="appResources"/> (the merged dictionary carrying <see cref="ColorSetKey"/>)
    /// to high contrast or back to the design colours. In high contrast the set is rebuilt from the current system
    /// colours, so a change between high-contrast themes is picked up too.
    /// </summary>
    /// <returns>Whether the colour set changed.</returns>
    public static bool ApplyContrastMode(ResourceDictionary appResources, bool highContrast)
    {
        var merged = appResources.MergedDictionaries;
        var index = -1;
        for (var i = 0; i < merged.Count; i++)
        {
            if (merged[i].Contains(ColorSetKey))
            {
                index = i;
                break;
            }
        }

        if (index < 0)
            return false;
        var current = merged[index];
        var isHighContrast = current[ColorSetKey] as string == HighContrastSet;
        if (!highContrast)
        {
            if (!isHighContrast)
                return false;
            merged[index] = LoadDesignColors();
            return true;
        }

        var next = CreateHighContrastColors();
        if (isHighContrast && SameColors(current, next))
            return false;
        merged[index] = next;
        return true;
    }

    /// <summary>The high-contrast colour set: every key of Colors.xaml (<c>&lt;Token&gt;Color</c>, frozen <c>&lt;Token&gt;Brush</c>, the shadows).</summary>
    public static ResourceDictionary CreateHighContrastColors()
    {
        var set = new ResourceDictionary { [ColorSetKey] = HighContrastSet };
        foreach (var (token, color) in HighContrastMap)
        {
            var value = color();
            set[token + "Color"] = value;
            if (token == "Shadow")
                continue; // a colour for the shadow effects only, as in Colors.xaml
            var brush = new SolidColorBrush(value);
            brush.Freeze();
            set[token + "Brush"] = brush;
        }

        var hoverText = new SolidColorBrush(SystemColors.HighlightTextColor);
        hoverText.Freeze();
        set[HoverTextKey] = hoverText;
        set["PanelShadowEffect"] = Shadow(90, 30, 0.6);
        set["PopupShadowEffect"] = Shadow(40, 16, 0.5);
        return set;
    }

    /// <summary>A fresh copy of the design colours (Colors.xaml).</summary>
    public static ResourceDictionary LoadDesignColors()
    {
        _ = PackUriHelper.UriSchemePack; // registers pack:// when there is no WPF Application (tests)
        return (ResourceDictionary)Application.LoadComponent(new Uri("/OttoStart;component/Theme/Colors.xaml", UriKind.Relative));
    }

    private static bool SameColors(ResourceDictionary a, ResourceDictionary b) =>
        HighContrastMap.Keys.All(token => a[token + "Color"] is Color x && b[token + "Color"] is Color y && x == y);

    private static DropShadowEffect Shadow(double blur, double depth, double opacity)
    {
        var effect = new DropShadowEffect { BlurRadius = blur, ShadowDepth = depth, Direction = 270, Opacity = opacity, Color = Colors.Black };
        effect.Freeze();
        return effect;
    }
}
