using System.IO;
using OttoStart.Icons;

namespace OttoStart.Tests.Icons;

public class PackagedLogoTests
{
    private static void WriteSizes(PackageFixture package, params int[] sizes)
    {
        foreach (var size in sizes)
        {
            package.WriteLogo($"AppList.targetsize-{size}_altform-unplated.png", size);
            package.WriteLogo($"AppList.targetsize-{size}_altform-lightunplated.png", size);
            package.WriteLogo($"AppList.targetsize-{size}.png", size);
        }
    }

    [Theory]
    [InlineData(32, 32)]
    [InlineData(34, 36)]
    [InlineData(20, 24)]
    [InlineData(68, 48)]
    public void FindDarkLogo_PicksSmallestUnplatedAtLeastTheRequest_ElseTheLargest(int request, int expected)
    {
        using var package = new PackageFixture();
        WriteSizes(package, 24, 32, 36, 48);

        Assert.Equal(package.LogoFile($"AppList.targetsize-{expected}_altform-unplated.png"),
            PackagedLogo.FindDarkLogo(package.App, request));
    }

    [Fact]
    public void FindDarkLogo_WithoutLightVariant_LeavesItToTheShell()
    {
        using var package = new PackageFixture();
        package.WriteLogo("AppList.targetsize-32_altform-unplated.png", 32);
        package.WriteLogo("AppList.targetsize-32.png", 32);

        Assert.Null(PackagedLogo.FindDarkLogo(package.App, 32));
    }

    [Fact]
    public void FindDarkLogo_IgnoresFilesWithOtherQualifiers()
    {
        using var package = new PackageFixture();
        package.WriteLogo("AppList.targetsize-32_altform-lightunplated.png", 32);
        package.WriteLogo("AppList.targetsize-32_altform-unplated_contrast-black.png", 32);
        package.WriteLogo("AppList.scale-200_altform-unplated.png", 88);
        package.WriteLogo("AppList.targetsize-24_altform-unplated.png", 24);

        Assert.Equal(package.LogoFile("AppList.targetsize-24_altform-unplated.png"), PackagedLogo.FindDarkLogo(package.App, 32));
    }

    [Fact]
    public void FindDarkLogo_QualifierOrderAndCaseDoNotMatter()
    {
        using var package = new PackageFixture();
        package.WriteLogo("AppList.altform-lightunplated_targetsize-32.png", 32);
        package.WriteLogo("AppList.AltForm-Unplated_TargetSize-32.png", 32);

        Assert.Equal(package.LogoFile("AppList.AltForm-Unplated_TargetSize-32.png"), PackagedLogo.FindDarkLogo(package.App, 32));
    }

    [Fact]
    public void FindDarkLogo_LooksInLanguageSubfolders()
    {
        using var package = new PackageFixture();
        package.WriteLogo("AppList.targetsize-32_altform-lightunplated.png", 32, "en-US");
        var expected = package.WriteLogo("AppList.targetsize-32_altform-unplated.png", 32, "en-US");

        Assert.Equal(expected, PackagedLogo.FindDarkLogo(package.App, 32));
    }

    [Fact]
    public void FindDarkLogo_ForwardSlashesInManifest_Work()
    {
        using var package = new PackageFixture("assets/AppList.png");
        WriteSizes(package, 32);

        Assert.NotNull(PackagedLogo.FindDarkLogo(package.App, 32));
    }

    [Fact]
    public void FindDarkLogo_UnknownAppOrNonAumid_IsNull()
    {
        using var package = new PackageFixture();
        WriteSizes(package, 32);

        Assert.Null(PackagedLogo.FindDarkLogo(package.App with { AppId = "OttoStart.TestPackage_0000000000000!Other" }, 32));
        Assert.Null(PackagedLogo.FindDarkLogo(package.App with { AppId = "NoBang" }, 32));
        Assert.Null(PackagedLogo.FindDarkLogo(package.App with { InstallFolder = null }, 32));
    }

    [Theory]
    [InlineData(@"..\outside\AppList.png")]
    [InlineData(@"assets\..\..\outside\AppList.png")]
    [InlineData(@"..\Package2\AppList.png")]
    public void FindDarkLogo_PathEscapingTheInstallFolder_IsRejected(string logo)
    {
        using var package = new PackageFixture(logo);
        foreach (var folder in new[] { "outside", "Package2" })
        {
            var dir = Directory.CreateDirectory(Path.Combine(package.Outside, folder)).FullName;
            PackageFixture.WritePng(Path.Combine(dir, "AppList.targetsize-32_altform-lightunplated.png"), 32);
            PackageFixture.WritePng(Path.Combine(dir, "AppList.targetsize-32_altform-unplated.png"), 32);
        }

        Assert.Null(PackagedLogo.FindDarkLogo(package.App, 32));
        Assert.Null(PackagedLogo.TryLoadDark(package.App, 32));
    }

    [Fact]
    public void FindDarkLogo_AbsoluteLogoPath_IsRejected()
    {
        using var outside = new TempFolder();
        PackageFixture.WritePng(Path.Combine(outside.Path, "AppList.targetsize-32_altform-lightunplated.png"), 32);
        PackageFixture.WritePng(Path.Combine(outside.Path, "AppList.targetsize-32_altform-unplated.png"), 32);
        using var package = new PackageFixture(Path.Combine(outside.Path, "AppList.png"));

        Assert.Null(PackagedLogo.FindDarkLogo(package.App, 32));
    }

    [Theory]
    [InlineData(@"C:\Pkg", @"assets\a.png", @"C:\Pkg\assets\a.png")]
    [InlineData(@"C:\Pkg\", "assets/a.png", @"C:\Pkg\assets\a.png")]
    [InlineData(@"C:\Pkg", @"assets\..\a.png", @"C:\Pkg\a.png")]
    [InlineData(@"C:\Pkg", @"..\a.png", null)]
    [InlineData(@"C:\Pkg", @"..\Pkg2\a.png", null)]
    [InlineData(@"C:\Pkg", @"C:\Windows\a.png", null)]
    [InlineData(@"C:\Pkg", @"\Windows\a.png", null)]
    [InlineData(@"C:\Pkg", @"C:a.png", null)]
    [InlineData(@"C:\Pkg", @"\\host\share\a.png", null)]
    [InlineData(@"C:\Pkg", "//host/share/a.png", null)]
    [InlineData(@"\\host\share\Pkg", @"assets\a.png", null)]
    [InlineData(@"\\?\C:\Pkg", @"assets\a.png", null)]
    [InlineData(@"Pkg", @"assets\a.png", null)]
    public void ContainedPath(string installFolder, string logo, string? expected) =>
        Assert.Equal(expected, PackagedLogo.ContainedPath(installFolder, logo));

    [Fact]
    public void UncInstallFolder_IsNeverTouched()
    {
        // Must return before any file-system call (which would contact the host over SMB).
        using var package = new PackageFixture();
        Assert.Null(PackagedLogo.FindDarkLogo(package.App with { InstallFolder = @"\\otto-start-test.invalid\share\Pkg" }, 32));
    }

    [Fact]
    public void TryLoadDark_LoadsFrozen96DpiBitmap()
    {
        using var package = new PackageFixture();
        WriteSizes(package, 32);

        var bitmap = PackagedLogo.TryLoadDark(package.App, 32);

        Assert.NotNull(bitmap);
        Assert.True(bitmap.IsFrozen);
        Assert.Equal(32, bitmap.PixelWidth);
        Assert.Equal(96, bitmap.DpiX);
    }

    [Fact]
    public void TryLoadDark_FileOverSizeLimit_IsNotLoaded()
    {
        using var package = new PackageFixture();
        package.WriteLogo("AppList.targetsize-32_altform-lightunplated.png", 32);
        var path = package.WriteLogo("AppList.targetsize-32_altform-unplated.png", 32);
        using (var stream = new FileStream(path, FileMode.Append))
            stream.Write(new byte[PackagedLogo.MaxFileBytes]);

        Assert.Null(PackagedLogo.TryLoadDark(package.App, 32));
    }

    [Fact]
    public void Load_DimensionsOverLimit_AreNotDecoded()
    {
        using var folder = new TempFolder();
        var path = PackageFixture.WritePng(Path.Combine(folder.Path, "big.png"), PackagedLogo.MaxPixels + 1);

        Assert.True(new FileInfo(path).Length < PackagedLogo.MaxFileBytes);
        Assert.Null(PackagedLogo.Load(path));
    }

    [Fact]
    public void TryLoadDark_CorruptFile_ReturnsNullWithoutThrowing()
    {
        using var package = new PackageFixture();
        package.WriteLogo("AppList.targetsize-32_altform-lightunplated.png", 32);
        File.WriteAllBytes(package.LogoFile("AppList.targetsize-32_altform-unplated.png"), [0x89, (byte)'P', (byte)'N', (byte)'G', 0, 0]);

        Assert.Null(PackagedLogo.TryLoadDark(package.App, 32));
    }

    [Fact]
    public void TryLoadDark_BrokenManifest_ReturnsNullWithoutThrowing()
    {
        using var package = new PackageFixture();
        WriteSizes(package, 32);
        File.WriteAllText(Path.Combine(package.InstallFolder, "AppxManifest.xml"), "<Package><Applications>");

        Assert.Null(PackagedLogo.TryLoadDark(package.App, 32));
    }
}
