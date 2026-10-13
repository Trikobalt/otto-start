using System.IO;
using System.Windows.Media;
using OttoStart.Core.Inventory;
using OttoStart.Icons;

namespace OttoStart.Tests.Icons;

public class IconExtractorTests
{
    private static byte[] Pixel(byte b, byte g, byte r, byte a) => [b, g, r, a];

    [Fact]
    public void FormatOf_ColourAboveAlpha_IsStraight()
    {
        var pixels = Pixel(0, 0, 0, 0).Concat(Pixel(200, 10, 10, 100)).Concat(Pixel(1, 2, 3, 255)).ToArray();
        Assert.Equal(PixelFormats.Bgra32, IconExtractor.FormatOf(pixels));
    }

    [Fact]
    public void FormatOf_NoColourAboveAlpha_IsPremultiplied()
    {
        var pixels = Pixel(0, 0, 0, 0).Concat(Pixel(50, 100, 10, 100)).Concat(Pixel(255, 255, 255, 255)).ToArray();
        Assert.Equal(PixelFormats.Pbgra32, IconExtractor.FormatOf(pixels));
    }

    [Fact]
    public void FormatOf_AllZeroAlpha_IsOpaque()
    {
        var pixels = Pixel(10, 20, 30, 0).Concat(Pixel(0, 0, 0, 0)).ToArray();
        Assert.Equal(PixelFormats.Bgr32, IconExtractor.FormatOf(pixels));
        Assert.Equal(0xFF, pixels[3]);
        Assert.Equal(0xFF, pixels[7]);
    }

    /// <summary>A transparent square of <paramref name="size"/> with an opaque red block in the middle.</summary>
    private static IconExtractor.Pixels Icon(int size, int contentInset)
    {
        var data = new byte[size * size * 4];
        for (var y = contentInset; y < size - contentInset; y++)
        for (var x = contentInset; x < size - contentInset; x++)
            Set(data, size, x, y, 0x20, 0x20, 0xC0, 0xFF);
        return new IconExtractor.Pixels(size, size, data);
    }

    private static void Set(byte[] data, int size, int x, int y, byte b, byte g, byte r, byte a)
    {
        var i = (y * size + x) * 4;
        (data[i], data[i + 1], data[i + 2], data[i + 3]) = (b, g, r, a);
    }

    /// <summary>Paints ring <paramref name="inset"/>; top/left get <paramref name="grey"/>, bottom/right a bit darker, like the shell.</summary>
    private static void Ring(IconExtractor.Pixels image, int inset, byte grey, byte darker, byte alpha)
    {
        var n = image.Width;
        for (var i = inset; i < n - inset; i++)
        {
            Set(image.Data, n, i, inset, grey, grey, grey, alpha);
            Set(image.Data, n, inset, i, grey, grey, grey, alpha);
            Set(image.Data, n, i, n - 1 - inset, darker, darker, darker, alpha);
            Set(image.Data, n, n - 1 - inset, i, darker, darker, darker, alpha);
        }
    }

    [Fact]
    public void IsFramed_LightEdge_IsFramed()
    {
        // As seen at 56-68 px: a light grey edge, an almost transparent ring, the icon further in.
        var image = Icon(56, 4);
        Ring(image, 0, 0xA4, 0xAB, 0x30);
        Assert.True(IconExtractor.IsFramed(image));
    }

    [Fact]
    public void IsFramed_LightEdgeTouchingTheIcon_IsFramed()
    {
        // As seen at 51 px around a 48 px icon.
        var image = Icon(51, 1);
        Ring(image, 0, 0xAB, 0xAB, 0x2E);
        Assert.True(IconExtractor.IsFramed(image));
    }

    [Fact]
    public void IsFramed_DarkEdgeWithWhiteRing_IsFramed()
    {
        // As seen at 98-136 px: per-side grey edge, faint white ring inside.
        var image = Icon(102, 20);
        Ring(image, 0, 0x58, 0x30, 0x2E);
        Ring(image, 1, 0xFF, 0xFF, 0x2B);
        Assert.True(IconExtractor.IsFramed(image));
    }

    [Fact]
    public void IsFramed_DarkShadowEdgeAroundOpaqueIcon_IsNotFramed()
    {
        // TI Connect at 48 px: a real icon with a black drop-shadow edge.
        var image = Icon(48, 1);
        Ring(image, 0, 0x00, 0x00, 0x29);
        Assert.False(IconExtractor.IsFramed(image));
    }

    [Fact]
    public void IsFramed_OrdinaryIcon_IsNotFramed()
    {
        Assert.False(IconExtractor.IsFramed(Icon(68, 4)));
        Assert.False(IconExtractor.IsFramed(Icon(68, 0)));
    }

    [Fact]
    public void IsFramed_ColouredOrUnevenEdge_IsNotFramed()
    {
        var coloured = Icon(56, 4);
        Ring(coloured, 0, 0xA4, 0xA4, 0x30);
        Set(coloured.Data, 56, 20, 0, 0xA4, 0xA4, 0xB0, 0x30);
        Assert.False(IconExtractor.IsFramed(coloured));

        var uneven = Icon(56, 4);
        Ring(uneven, 0, 0xA4, 0xA4, 0x30);
        Set(uneven.Data, 56, 20, 0, 0xA4, 0xA4, 0xA4, 0x08);
        Assert.False(IconExtractor.IsFramed(uneven));
    }

    [Fact]
    public void IsFramed_TinyImage_IsNotFramed()
    {
        var image = Icon(11, 2);
        Ring(image, 0, 0xA4, 0xA4, 0x30);
        Assert.False(IconExtractor.IsFramed(image));
    }

    [Fact]
    public void TryExtract_MissingAndBrokenSources_ReturnNullWithoutThrowing()
    {
        using var dir = new TempFolder();
        var broken = Path.Combine(dir.Path, "broken.lnk");
        File.WriteAllBytes(broken, []);
        AppEntry[] apps =
        [
            new() { AppId = "missing", Name = "m", InstallDate = default, ShortcutPath = Path.Combine(dir.Path, "missing.lnk") },
            new() { AppId = "none", Name = "n", InstallDate = default },
            new() { AppId = "Nope.Nope_0000000000000!App", Name = "p", InstallDate = default, IsPackaged = true, InstallFolder = dir.Path },
        ];

        foreach (var app in apps)
            Assert.True(IconExtractor.TryExtract(app, 32) is null, app.AppId);

        // A zero-byte .lnk: depending on the thread's apartment the shell gives its blank-file icon or
        // fails (then the cache uses the generic icon). Either way, no exception.
        var exception = Record.Exception(() => IconExtractor.TryExtract(
            new AppEntry { AppId = "broken", Name = "b", InstallDate = default, ShortcutPath = broken }, 32));
        Assert.Null(exception);
    }

    [Fact]
    public void TryExtract_PackagedAppWithUndecodableLogo_FallsThroughToTheShellWithoutThrowing()
    {
        using var package = new PackageFixture();
        package.WriteLogo("AppList.targetsize-32_altform-lightunplated.png", 32);
        File.WriteAllBytes(package.LogoFile("AppList.targetsize-32_altform-unplated.png"), [0x89, (byte)'P', (byte)'N', (byte)'G', 1, 2, 3]);

        // Not installed, so the shell fails too: null (the cache then shows the generic icon), never an exception.
        Assert.Null(IconExtractor.TryExtract(package.App, 32));
    }

    [Fact]
    public void GenericIcon_IsAvailableAtTheRequestedSize()
    {
        var icon = IconExtractor.TryGenericIcon(32);
        Assert.NotNull(icon);
        Assert.Equal(32, icon.PixelWidth);
        Assert.True(icon.IsFrozen);
    }
}
