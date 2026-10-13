using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace OttoStart.Panel;

/// <summary>
/// A Grid whose content is clipped to a rounded rectangle of its own size. The clip is its layout clip, computed
/// in the same arrange pass as the new size, so it never lags behind a size change: a clip set from SizeChanged
/// was still the old size for the first frames after the panel grew while open (step 9), cutting off its bottom.
/// </summary>
public sealed class RoundedClipGrid : Grid
{
    public static readonly DependencyProperty CornerRadiusProperty =
        DependencyProperty.Register(nameof(CornerRadius), typeof(CornerRadius), typeof(RoundedClipGrid),
            new FrameworkPropertyMetadata(default(CornerRadius), FrameworkPropertyMetadataOptions.AffectsArrange));

    /// <summary>The clip's corner radius (uniform: <see cref="System.Windows.CornerRadius.TopLeft"/> is used).</summary>
    public CornerRadius CornerRadius
    {
        get => (CornerRadius)GetValue(CornerRadiusProperty);
        set => SetValue(CornerRadiusProperty, value);
    }

    protected override Geometry GetLayoutClip(Size layoutSlotSize)
    {
        var radius = CornerRadius.TopLeft;
        var clip = new RectangleGeometry(new Rect(RenderSize), radius, radius);
        clip.Freeze();
        return clip;
    }
}
