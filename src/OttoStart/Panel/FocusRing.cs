using System.Windows;

namespace OttoStart.Panel;

/// <summary>
/// The search field's keyboard focus outline (step 13). Every other panel element shows its outline whenever it has
/// keyboard focus (in the panel only the keyboard can focus them), but the search field has focus whenever the panel is
/// open and shows that with its caret; it shows the outline only after keyboard navigation moved focus to it (Tab,
/// Shift+Tab, Up from the body). <c>PanelWindow</c> sets <see cref="IsShownProperty"/>; the field's template draws it.
/// </summary>
public static class FocusRing
{
    public static readonly DependencyProperty IsShownProperty = DependencyProperty.RegisterAttached(
        "IsShown", typeof(bool), typeof(FocusRing), new PropertyMetadata(false));

    public static bool GetIsShown(DependencyObject element) => (bool)element.GetValue(IsShownProperty);

    public static void SetIsShown(DependencyObject element, bool value) => element.SetValue(IsShownProperty, value);
}
