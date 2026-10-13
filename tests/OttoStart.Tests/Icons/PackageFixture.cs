using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OttoStart.Core.Inventory;

namespace OttoStart.Tests.Icons;

/// <summary>
/// A fake package install folder in a temp dir: an AppxManifest.xml whose app "App" has the
/// Square44x44Logo given to the constructor (default <c>assets\AppList.png</c>), plus logo files.
/// </summary>
public sealed class PackageFixture : IDisposable
{
    private readonly TempFolder _folder = new();

    public PackageFixture(string logo = @"assets\AppList.png")
    {
        InstallFolder = Directory.CreateDirectory(Path.Combine(_folder.Path, "Package")).FullName;
        Directory.CreateDirectory(Path.Combine(InstallFolder, "assets"));
        File.WriteAllText(Path.Combine(InstallFolder, "AppxManifest.xml"), $"""
            <?xml version="1.0" encoding="utf-8"?>
            <Package xmlns="http://schemas.microsoft.com/appx/manifest/foundation/windows10"
                     xmlns:uap="http://schemas.microsoft.com/appx/manifest/uap/windows10">
              <Applications>
                <Application Id="App">
                  <uap:VisualElements DisplayName="Test" Square44x44Logo="{logo}" BackgroundColor="transparent" />
                </Application>
              </Applications>
            </Package>
            """);
        App = new AppEntry
        {
            AppId = "OttoStart.TestPackage_0000000000000!App",
            Name = "Test",
            InstallDate = default,
            IsPackaged = true,
            AppUserModelId = "OttoStart.TestPackage_0000000000000!App",
            InstallFolder = InstallFolder,
        };
    }

    public string InstallFolder { get; }

    /// <summary>The folder above <see cref="InstallFolder"/> (outside the package).</summary>
    public string Outside => _folder.Path;

    public AppEntry App { get; }

    public string LogoFile(string name, string? subfolder = null) =>
        Path.Combine(subfolder is null ? Path.Combine(InstallFolder, "assets") : Directory.CreateDirectory(
            Path.Combine(InstallFolder, "assets", subfolder)).FullName, name);

    /// <summary>Writes a solid <paramref name="size"/>² PNG and returns its path.</summary>
    public string WriteLogo(string name, int size, string? subfolder = null) => WritePng(LogoFile(name, subfolder), size);

    public static string WritePng(string path, int size)
    {
        var stride = size * 4;
        var pixels = new byte[stride * size];
        for (var i = 0; i < pixels.Length; i += 4)
            (pixels[i], pixels[i + 1], pixels[i + 2], pixels[i + 3]) = (0xFF, 0xFF, 0xFF, 0xFF);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(BitmapSource.Create(size, size, 96, 96, PixelFormats.Bgra32, null, pixels, stride)));
        using var stream = File.Create(path);
        encoder.Save(stream);
        return path;
    }

    public void Dispose() => _folder.Dispose();
}
