using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace OttoStart.Panel;

/// <summary>
/// Text colour of a tile, row, menu label or popup button that follows its item's hover state in high contrast (DECISIONS "High-contrast
/// hover"). A TextBlock (or a Control whose content inherits its Foreground) sets <see cref="InkProperty"/> (its normal
/// brush, a DynamicResource) instead of Foreground. The item's
/// style sets the inherited <see cref="IsHighlightedProperty"/> while hovered (or, for a folder tile, while its folder is
/// open). A highlighted TextBlock uses the colour set's <c>HoverTextBrush</c>: HighlightText in high contrast (on the Highlight
/// hover background), null in the design colours, where hovered text keeps its own ink.
/// </summary>
public static class ItemText
{
    public static readonly DependencyProperty InkProperty = DependencyProperty.RegisterAttached(
        "Ink", typeof(Brush), typeof(ItemText), new PropertyMetadata(null, (d, _) => Update(d)));

    public static readonly DependencyProperty IsHighlightedProperty = DependencyProperty.RegisterAttached(
        "IsHighlighted", typeof(bool), typeof(ItemText),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.Inherits, (d, _) => Update(d)));

    public static Brush? GetInk(DependencyObject element) => (Brush?)element.GetValue(InkProperty);

    public static void SetInk(DependencyObject element, Brush? value) => element.SetValue(InkProperty, value);

    public static bool GetIsHighlighted(DependencyObject element) => (bool)element.GetValue(IsHighlightedProperty);

    public static void SetIsHighlighted(DependencyObject element, bool value) => element.SetValue(IsHighlightedProperty, value);

    private static void Update(DependencyObject d)
    {
        if (d is not (TextBlock or Control) || GetInk(d) is not { } ink)
            return;
        var hover = GetIsHighlighted(d) ? ((FrameworkElement)d).TryFindResource(Theme.ThemeResources.HoverTextKey) as Brush : null;
        switch (d)
        {
            case TextBlock text:
                text.Foreground = hover ?? ink;
                break;
            case Control control:
                control.Foreground = hover ?? ink;
                break;
        }
    }
}
