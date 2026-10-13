using System.Windows;
using System.Windows.Controls;
using OttoStart.Icons;

namespace OttoStart.Panel;

/// <summary>
/// An app icon at the size set by Width/Height (DIPs): the rounded Fill10 placeholder until <see cref="AppIcon.Image"/>
/// has loaded, then the image (high-quality scaling, not clipped: real icons bring their own shape). The template is
/// the implicit style in Theme/Controls.xaml.
/// </summary>
public sealed class AppIconView : Control
{
    public static readonly DependencyProperty IconProperty =
        DependencyProperty.Register(nameof(Icon), typeof(AppIcon), typeof(AppIconView));

    public static readonly DependencyProperty CornerRadiusProperty =
        DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius), typeof(AppIconView));

    static AppIconView()
    {
        FocusableProperty.OverrideMetadata(typeof(AppIconView), new FrameworkPropertyMetadata(false));
        IsHitTestVisibleProperty.OverrideMetadata(typeof(AppIconView), new UIPropertyMetadata(false));
    }

    public AppIcon? Icon
    {
        get => (AppIcon?)GetValue(IconProperty);
        set => SetValue(IconProperty, value);
    }

    /// <summary>The placeholder's corner radius (9 for 34/32 px icons, 3 for the mini preview cells).</summary>
    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }
}
