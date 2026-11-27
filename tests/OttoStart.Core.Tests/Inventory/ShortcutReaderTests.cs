using System.Globalization;
using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

public sealed class ShortcutReaderTests : IDisposable
{
    private readonly StartMenuFixture _fx = new();

    public void Dispose() => _fx.Dispose();

    [Fact]
    public void ReadLink_ReturnsTargetArgumentsAndIcon()
    {
        var target = _fx.Target("app.exe");
        var icon = _fx.Target("app.ico");
        var lnk = _fx.CreateLink(_fx.CommonRoot, "App.lnk", target, "  --profile work ", icon, 3);

        var info = ShortcutReader.ReadLink(lnk);

        Assert.NotNull(info);
        Assert.Equal(target, info.TargetPath, ignoreCase: true);
        Assert.Equal("--profile work", info.Arguments);
        Assert.Equal(icon, info.IconPath, ignoreCase: true);
        Assert.Equal(3, info.IconIndex);
        Assert.False(info.IsAdvertised);
    }

    [Fact]
    public void ReadLink_AdvertisedShortcut_HasNoTarget()
    {
        var lnk = _fx.CreateAdvertisedLink(_fx.CommonRoot, "Office App.lnk");

        var info = ShortcutReader.ReadLink(lnk);

        Assert.NotNull(info);
        Assert.True(info.IsAdvertised);
        Assert.Null(info.TargetPath);
    }

    [Fact]
    public void ReadLink_ShellItemLink_HasNoTargetPath()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, "This PC.lnk", StartMenuFixture.ThisPc);

        var info = ShortcutReader.ReadLink(lnk);

        Assert.NotNull(info);
        Assert.Null(info.TargetPath);
    }

    [Fact]
    public void ReadLink_EmptyLink_ReturnsNull()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, "Empty.lnk", target: null);

        Assert.Null(ShortcutReader.ReadLink(lnk));
    }

    [Fact]
    public void ReadLink_ReturnsTheAppUserModelId()
    {
        const string aumid = "Contoso.App_8wekyb3d8bbwe!App";
        var lnk = _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"), appUserModelId: aumid);
        var before = File.ReadAllBytes(lnk);

        var info = ShortcutReader.ReadLink(lnk);

        Assert.NotNull(info);
        Assert.Equal(aumid, info.AppUserModelId);
        Assert.Equal(before, File.ReadAllBytes(lnk));
    }

    [Fact]
    public void ReadLink_WithoutAppUserModelId_ReturnsNull()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, "App.lnk", _fx.Target("app.exe"));

        Assert.Null(ShortcutReader.ReadLink(lnk)!.AppUserModelId);
    }

    [Theory]
    [InlineData("zero")]
    [InlineData("garbage")]
    [InlineData("missing")]
    [InlineData("truncated")]
    public void ReadLink_CorruptOrMissingFile_ReturnsNull(string kind)
    {
        var path = kind switch
        {
            "zero" => _fx.WriteBytes(_fx.CommonRoot, "Zero.lnk", []),
            "garbage" => _fx.WriteBytes(_fx.CommonRoot, "Garbage.lnk", Garbage()),
            "truncated" => _fx.WriteBytes(_fx.CommonRoot, "Truncated.lnk",
                File.ReadAllBytes(_fx.CreateLink(_fx.UserRoot, "Whole.lnk", _fx.Target("app.exe")))[..40]),
            _ => Path.Combine(_fx.CommonRoot, "Missing.lnk"),
        };

        Assert.Null(ShortcutReader.ReadLink(path));
    }

    [Fact]
    public void ReadUrl_TakesFirstUrlInInternetShortcutSection()
    {
        var path = _fx.WriteFile(_fx.CommonRoot, "Game.url", """
            [{000214A0-0000-0000-C000-000000000046}]
            Prop3=19,0
            URL=ignored://outside-section
            [InternetShortcut]
            IDList=
            IconIndex=2
            URL=steam://rungameid/1594320
            IconFile=C:\Games\game.ico
            [InternetShortcut]
            URL=steam://other
            """);

        var info = ShortcutReader.ReadUrl(path);

        Assert.NotNull(info);
        Assert.Equal("steam://rungameid/1594320", info.Url);
        Assert.Equal(@"C:\Games\game.ico", info.IconPath);
        Assert.Equal(2, info.IconIndex);
    }

    [Fact]
    public void ReadUrl_WithoutUrl_ReturnsNull()
    {
        var path = _fx.WriteFile(_fx.CommonRoot, "Broken.url", "[InternetShortcut]\nIconIndex=0\n");

        Assert.Null(ShortcutReader.ReadUrl(path));
    }

    [Fact]
    public void ReadUrl_ParsesNegativeIconIndexWithInvariantCulture()
    {
        var path = _fx.WriteFile(_fx.CommonRoot, "App.url", "[InternetShortcut]\nURL=https://example.com\nIconIndex=-2\n");
        var original = CultureInfo.CurrentCulture;
        var culture = (CultureInfo)CultureInfo.InvariantCulture.Clone();
        culture.NumberFormat.NegativeSign = "~";
        try
        {
            CultureInfo.CurrentCulture = culture;
            Assert.Equal(-2, ShortcutReader.ReadUrl(path)!.IconIndex);
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }

    [Fact]
    public void GetDisplayName_HidesShortcutExtension()
    {
        var lnk = _fx.CreateLink(_fx.CommonRoot, "My App.lnk", _fx.Target("app.exe"));

        Assert.Equal("My App", ShortcutReader.GetDisplayName(lnk, "fallback"));
    }

    [Fact]
    public void GetDisplayName_MissingPath_ReturnsFallback()
    {
        var missing = Path.Combine(_fx.CommonRoot, "Gone", "Deleted.lnk");

        Assert.Equal("Deleted", ShortcutReader.GetDisplayName(missing, "Deleted"));
    }

    internal static byte[] Garbage() => Enumerable.Range(0, 500).Select(i => (byte)(i * 7 + 3)).ToArray();
}
