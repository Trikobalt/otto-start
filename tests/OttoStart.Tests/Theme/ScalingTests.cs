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
    // Starts with descenders and accents so they are inside the visible part at every width (the end is trimmed off).
    private const string LongName = "ÉÅgjpqy Microsoft Visual Studio Installer Bootstrapper (Preview Channel, Enterprise Edition)";

    private static ResourceDictionary Theme()
    {
        _ = PackUriHelper.UriSchemePack;
        var all = new ResourceDictionary();
        all.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(new Uri("/OttoStart;component/Theme/Colors.xaml", UriKind.Relative)));
        all.MergedDictionaries.Add((ResourceDictionary)Application.LoadComponent(new Uri("/OttoStart;component/Theme/Controls.xaml", UriKind.Relative)));
        return all;
    }

    /// <summary>
    /// A text line as the views use it, in its real width: the tile label (cell 106 − margin 2 − padding 8), a list row name
    /// (panel 884 − body padding 36 − row padding 20 − icon 28 − gaps 32 ≈ 768 is wide; use a narrow 120 to force the cut),
    /// a Newly installed name and date line (cell 282 − padding 24 − icon 32 − gap 10).
    /// </summary>
    public static TheoryData<string, double, double> Lines() => new()
    {
        { "TileLabelStyle", 96, 1.0 }, { "TileLabelStyle", 96, 1.5 }, { "TileLabelStyle", 96, 2.0 },
        { "RowName", 120, 1.0 }, { "RowName", 120, 1.5 }, { "RowName", 120, 2.0 },
        { "Caption", 216, 1.0 }, { "Caption", 216, 2.0 },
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
        var ink = Render(theme, text, LongName, width, scale);

        // One line, inside the width: the rest is cut off (TextBlock trims rather than wrapping or overflowing).
        Assert.Equal(TextWrapping.NoWrap, text.TextWrapping);
        Assert.Equal(TextTrimming.CharacterEllipsis, text.TextTrimming);
        Assert.True(text.ActualWidth <= width + 0.01, $"{text.ActualWidth} > {width}");
        var single = new TextBlock { Text = "Ég", FontFamily = text.FontFamily, FontSize = text.FontSize, LineHeight = text.LineHeight,
            LineStackingStrategy = text.LineStackingStrategy };
        single.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        Assert.Equal(single.DesiredSize.Height, text.ActualHeight, 3);

        // Ink reaches the right end (the ellipsis).
        Assert.True(ink.Right > ink.Width * 0.8, $"text ends at {ink.Right} of {ink.Width}: not cut at the end");

        // The visible part really has descenders and accents: its ink goes as low as "gjpqy" and as high as "ÉÅ" alone in
        // the same line box (LongName starts with them, so they are never trimmed off).
        var descenders = Render(theme, Line(theme, kind), "gjpqy", width, scale);
        var accents = Render(theme, Line(theme, kind), "ÉÅ", width, scale);
        Assert.True(ink.Bottom >= descenders.Bottom, $"lowest ink {ink.Bottom} above the descenders' {descenders.Bottom}");
        Assert.True(ink.Top <= accents.Top, $"highest ink {ink.Top} below the accents' {accents.Top}");

        // Nothing is clipped: the text is rendered with room above and below its line box, and no ink lies in a pixel row
        // wholly outside the box (a parent that clips to the box would cut it off). A row the box edge runs through may
        // hold ink: Segoe UI's descenders end within a pixel of the box bottom, so its antialiased edge lands there.
        Assert.True(ink.Top >= Math.Floor(ink.BoxTop), $"ink at row {ink.Top}, above the line box (top {ink.BoxTop:F2}): clipped");
        Assert.True(ink.Bottom < Math.Ceiling(ink.BoxBottom), $"ink at row {ink.Bottom}, below the line box (bottom {ink.BoxBottom:F2}): clipped");
    });

    /// <summary>Where a rendered line's ink is, in device pixels, and its line box (the TextBlock's bounds).</summary>
    private sealed record Ink(int Width, int Top, int Bottom, int Right, double BoxTop, double BoxBottom);

    /// <summary>
    /// Renders <paramref name="text"/> showing <paramref name="content"/> in white on black at the DPI, in a host
    /// <paramref name="width"/> wide with 8 DIPs of room above and below, so ink outside the line box would show.
    /// </summary>
    private static Ink Render(ResourceDictionary theme, TextBlock text, string content, double width, double scale)
    {
        const double room = 8;
        text.Text = content;
        text.FontFamily = (FontFamily)theme["UiFont"];
        text.Foreground = Brushes.White;
        var host = new Border { Width = width, Background = Brushes.Black, Resources = theme, Padding = new Thickness(0, room, 0, room), Child = text };
        host.Measure(new Size(width, double.PositiveInfinity));
        host.Arrange(new Rect(host.DesiredSize));
        host.UpdateLayout();

        var pixelsWide = (int)Math.Ceiling(width * scale);
        var pixelsHigh = (int)Math.Ceiling(host.ActualHeight * scale);
        var bitmap = new RenderTargetBitmap(pixelsWide, pixelsHigh, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        bitmap.Render(host);
        var pixels = new byte[pixelsWide * pixelsHigh * 4];
        bitmap.CopyPixels(pixels, pixelsWide * 4, 0);

        // Any coverage counts (green channel of white on black), so faint antialiased edges are seen too.
        int top = int.MaxValue, bottom = -1, right = -1;
        for (var y = 0; y < pixelsHigh; y++)
        {
            for (var x = 0; x < pixelsWide; x++)
            {
                if (pixels[(y * pixelsWide + x) * 4 + 1] == 0)
                    continue;
                right = Math.Max(right, x);
                top = Math.Min(top, y);
                bottom = Math.Max(bottom, y);
            }
        }

        var boxTop = text.TranslatePoint(new Point(0, 0), host).Y * scale;
        return new Ink(pixelsWide, top, bottom, right, boxTop, boxTop + text.ActualHeight * scale);
    }

    [Fact]
    public void ScaledLayout_IsTheSameInDips()
    {
        // WPF lays out in DIPs: a scale only multiplies the pixels, so truncation is the same at every DPI.
        UiThread.Run(() =>
        {
            var theme = Theme();
            double Measure(double scale)
            {
                var text = new TextBlock { Style = (Style)theme["TileLabelStyle"], Text = LongName, Width = 96 };
                var host = new Border { Resources = theme, Child = text, LayoutTransform = new ScaleTransform(scale, scale) };
                host.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                return host.DesiredSize.Height / scale;
            }

            Assert.Equal(Measure(1), Measure(1.5), 6);
            Assert.Equal(Measure(1), Measure(2), 6);
        });
    }
}
