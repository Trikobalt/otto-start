using System.IO.Packaging;
using OttoStart.Host;

namespace OttoStart.Tests.Host;

/// <summary>The tray icon files are built into the app and load at every tray size (icons handoff 2026-11-22).</summary>
public class TrayIconTests
{
    [Theory]
    [InlineData(true, 16)]
    [InlineData(true, 20)]
    [InlineData(true, 24)]
    [InlineData(true, 32)]
    [InlineData(false, 16)]
    [InlineData(false, 20)]
    [InlineData(false, 24)]
    [InlineData(false, 32)]
    public void TryLoad_GivesTheFrameForThatSize(bool lightTaskbar, int size)
    {
        _ = PackUriHelper.UriSchemePack; // Register pack:// for resource loads outside a WPF Application.
        using var icon = TrayIcon.TryLoad(lightTaskbar, size);
        Assert.NotNull(icon);
        Assert.Equal(size, icon.Width);
        Assert.Equal(size, icon.Height);
    }

    [Fact]
    public void ResourceName_LightTaskbarGetsTheDarkGlyph()
    {
        Assert.Equal("Assets/OttoStart-tray-dark.ico", TrayIcon.ResourceName(lightTaskbar: true));
        Assert.Equal("Assets/OttoStart-tray-light.ico", TrayIcon.ResourceName(lightTaskbar: false));
    }
}
