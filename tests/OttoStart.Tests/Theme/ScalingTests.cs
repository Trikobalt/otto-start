using System.IO.Packaging;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OttoStart.Tests.Host;

namespace OttoStart.Tests.Theme;

/// <summary>
/// Step 13 (handoff "Accessibility", Scaling): labels cut long text with "…" and never clip, at 100/150/200% DPI. Rendered
/// in-process into bitmaps at those DPIs (RenderTargetBitmap); the system's DPI and text-size settings are not touched.
/// </summary>
[Collection(ThemeLoading.Name)]
public class ScalingTests
{
    private const string LongName = "Microsoft Visual Studio Installer Bootstrapper (Preview) gjpqy";

    private static ResourceDictionary Theme()
    {
        _ = PackUriHelper.UriSchemePack;
        var all = new ResourceDictionary();
        all.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(new Uri("/OttoStart;component/Theme/Colors.xaml", UriKind.Relative)));
        all.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(new Uri("/OttoStart;component/Theme/Controls.xaml", UriKind.Relative)));
        return all;
    }

    /// <summary>
    /// A text line as the views use it, in its real width: the tile label (cell 96 − margin 2 − padding 8), a list row name
    /// (panel 804 − body padding 36 − row padding 20 − icon 28 − gaps 32 ≈ 688 is wide; use a narrow 120 to force the cut),
    /// a Newly installed name and date line (cell 256 − padding 24 − icon 32 − gap 10).
    /// </summary>
    public static TheoryData<string, double, double> Lines() => new()
    {
        { "TileLabelStyle", 86, 1.0 }, { "TileLabelStyle", 86, 1.5 }, { "TileLabelStyle", 86, 2.0 },
        { "RowName", 120, 1.0 }, { "RowName", 120, 1.5 }, { "RowName", 120, 2.0 },
        { "Caption", 190, 1.0 }, { "Caption", 190, 2.0 },
    };

    private static TextBlock Line(ResourceDictionary theme, string kind) => kind switch
    {
        "TileLabelStyle" => new TextBlock { Style = (Style)theme["TileLabelStyle"] },
        "RowName" => new TextBlock { FontSize = (double)theme["RowNameFontSize"], TextTrimming = TextTrimming.CharacterEllipsis },
        _ => new TextBlock { FontSize = (double)theme["CaptionFontSize"], TextTrimming = TextTrimming.CharacterEllipsis },
    };

    [Theory]
    [MemberData(nameof(Lines))]
    public void LongText_IsCutWithAnEllipsis_AndNotClipped(string kind, double width, double scale) => UiThread.Run(() =>
    {
        var theme = Theme();
        var text = Line(theme, kind);
        text.Text = LongName;
        text.FontFamily = (FontFamily)theme["UiFont"];
        text.Foreground = Brushes.White;
        var host = new Border { Width = width, Background = Brushes.Black, Resources = theme, Child = text };
        host.Measure(new Size(width, double.PositiveInfinity));
        host.Arrange(new Rect(host.DesiredSize));
        host.UpdateLayout();

        // One line, inside the width: the rest is cut off (TextBlock trims rather than wrapping or overflowing).
        Assert.Equal(TextWrapping.NoWrap, text.TextWrapping);
        Assert.Equal(TextTrimming.CharacterEllipsis, text.TextTrimming);
        Assert.True(text.ActualWidth <= width + 0.01, $"{text.ActualWidth} > {width}");
        var single = new TextBlock { Text = "Ég", FontFamily = text.FontFamily, FontSize = text.FontSize, LineHeight = text.LineHeight,
            LineStackingStrategy = text.LineStackingStrategy };
        single.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Assert.Equal(single.DesiredSize.Height, text.ActualHeight, 3);

        // Rendered at the DPI: ink reaches the right end (the ellipsis), and no ink touches the top or bottom pixel row,
        // i.e. ascenders, accents and descenders fit inside the line box.
        var pixelsWide = (int)Math.Ceiling(width * scale);
        var pixelsHigh = (int)Math.Ceiling(host.ActualHeight * scale);
        var bitmap = new RenderTargetBitmap(pixelsWide, pixelsHigh, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(host);
        var pixels = new byte[pixelsWide * pixelsHigh * 4];
        bitmap.CopyPixels(pixels, pixelsWide * 4, 0);
        bool Ink(int x, int y) => pixels[(y * pixelsWide + x) * 4 + 1] > 64; // green channel of white text on black

        var rightmost = -1;
        var top = int.MaxValue;
        var bottom = -1;
        for (var y = 0; y < pixelsHigh; y++)
        {
            for (var x = 0; x < pixelsWide; x++)
            {
                if (!Ink(x, y))
                    continue;
                rightmost = Math.Max(rightmost, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
        }

        Assert.True(rightmost > pixelsWide * 0.8, $"text ends at {rightmost} of {pixelsWide}: not cut at the end");
        Assert.True(top > 0, "ink in the top row: clipped");
        Assert.True(bottom < pixelsHigh - 1, "ink in the bottom row: clipped");
    });

    [Fact]
    public void ScaledLayout_IsTheSameInDips()
    {
        // WPF lays out in DIPs: a scale only multiplies the pixels, so truncation is the same at every DPI.
        UiThread.Run(() =>
        {
            var theme = Theme();
            double Measure(double scale)
            {
                var text = new TextBlock { Style = (Style)theme["TileLabelStyle"], Text = LongName, Width = 98 };
                var host = new Border { Resources = theme, Child = text, LayoutTransform = new ScaleTransform(scale, scale) };
                host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return host.DesiredSize.Height / scale;
            }

            Assert.Equal(Measure(1), Measure(1.5), 6);
            Assert.Equal(Measure(1), Measure(2), 6);
        });
    }
}
