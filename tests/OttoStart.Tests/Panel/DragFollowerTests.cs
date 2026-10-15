using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using OttoStart.Panel;
using OttoStart.Tests.Host;

namespace OttoStart.Tests.Panel;

/// <summary>The follower's bitmap: exactly the icon's layout box, at the monitor's scale (DECISIONS 2026-10-14 "Drag feel in Pinned").</summary>
public class DragFollowerTests
{
    [Theory]
    [InlineData(1.0, 34)]
    [InlineData(1.5, 51)]
    [InlineData(2.0, 68)]
    public void RenderIcon_DrawsTheIconsBox_NotItsOffsetInTheTile(double scale, int expectedPixels) => UiThread.Run(() =>
    {
        // The icon sits 20 DIPs into its tile, like a tile's icon under the tile padding.
        var icon = new Border { Width = 34, Height = 34, Background = Brushes.Red, Margin = new Thickness(20, 12, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Top };
        var tile = new Grid { Width = 100, Height = 80, Background = Brushes.Blue };
        tile.Children.Add(icon);
        tile.Measure(new Size(100, 80));
        tile.Arrange(new Rect(0, 0, 100, 80));
        tile.UpdateLayout();

        var bitmap = DragFollower.RenderIcon(icon, icon.RenderSize, scale);

        Assert.Equal(expectedPixels, bitmap.PixelWidth);
        Assert.Equal(expectedPixels, bitmap.PixelHeight);
        var pixels = new byte[bitmap.PixelWidth * bitmap.PixelHeight * 4];
        bitmap.CopyPixels(pixels, bitmap.PixelWidth * 4, 0);
        // Every corner and the centre are the icon's red (BGRA, opaque): nothing of the blue tile, nothing shifted.
        foreach (var (x, y) in new[] { (0, 0), (expectedPixels - 1, 0), (0, expectedPixels - 1), (expectedPixels - 1, expectedPixels - 1),
                     (expectedPixels / 2, expectedPixels / 2) })
        {
            var i = (y * bitmap.PixelWidth + x) * 4;
            Assert.Equal(new byte[] { 0, 0, 255, 255 }, pixels[i..(i + 4)]);
        }
    });

    [Fact]
    public void RenderIcon_KeepsTransparency() => UiThread.Run(() =>
    {
        var icon = new Grid { Width = 10, Height = 10 };
        icon.Children.Add(new Border { Width = 4, Height = 4, Background = Brushes.White, HorizontalAlignment = HorizontalAlignment.Left,
            VerticalAlignment = VerticalAlignment.Top });
        icon.Measure(new Size(10, 10));
        icon.Arrange(new Rect(0, 0, 10, 10));

        var bitmap = DragFollower.RenderIcon(icon, icon.RenderSize, 1);
        var pixels = new byte[10 * 10 * 4];
        bitmap.CopyPixels(pixels, 40, 0);

        Assert.Equal(255, pixels[3]);            // (0,0) white, opaque
        Assert.Equal(0, pixels[(9 * 10 + 9) * 4 + 3]); // (9,9) transparent
    });
}
