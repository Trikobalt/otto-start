using System.Globalization;
using OttoStart.Core.Inventory;
using OttoStart.Core.Search;
using OttoStart.Core.State;
using static OttoStart.Core.Tests.State.StateTestData;

namespace OttoStart.Core.Tests.Search;

/// <summary>Handoff README "Search results".</summary>
public sealed class AppSearchTests
{
    private static AppEntry App(string appId, string name, string? folder = null, bool packaged = false) => new()
    {
        AppId = appId,
        Name = name,
        FolderName = folder,
        InstallDate = LongAgo,
        IsPackaged = packaged,
        AppUserModelId = packaged ? appId : null,
    };

    private static AppInventory Inventory(params AppEntry[] apps) => new(apps, isComplete: true);

    /// <summary>Runs a search under a fixed culture, so the tests don't depend on the OS language.</summary>
    private static IReadOnlyList<SearchResult> Search(string? query, AppInventory inventory, StartState? state = null, string culture = "en-US")
    {
        var saved = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo(culture);
            return AppSearch.Search(query, inventory, state ?? new StartState());
        }
        finally
        {
            CultureInfo.CurrentCulture = saved;
        }
    }

    private static string[] Names(IEnumerable<SearchResult> results) => results.Select(r => r.DisplayName).ToArray();

    private static readonly AppInventory Sample = Inventory(
        App("word", "Word", "Microsoft Office"),
        App("excel", "Excel", "Microsoft Office"),
        App("notepad", "Notepad"),
        App("Microsoft.WindowsCalculator_8wekyb3d8bbwe!App", "Calculator", packaged: true),
        App("hammer", "Hammer", "Tools"));

    // ---- Query ---------------------------------------------------------------------------------

    [Theory]
    [InlineData(null, null)]
    [InlineData("", null)]
    [InlineData("   ", null)]
    [InlineData("\t \r\n", null)]
    [InlineData("  wo ", "wo")]
    [InlineData("visual studio", "visual studio")]
    [InlineData(" a  b ", "a  b")]
    public void NormalizeQuery_TrimsAndTreatsBlankAsNoSearch(string? query, string? expected)
    {
        Assert.Equal(expected, AppSearch.NormalizeQuery(query));
        Assert.Equal(expected is not null, AppSearch.IsSearch(query));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("    ")]
    public void EmptyQuery_ReturnsNothing(string? query) => Assert.Empty(Search(query, Sample));

    [Fact]
    public void QueryIsTrimmed()
    {
        Assert.Equal(["Notepad"], Names(Search("  note\t", Sample)));
        // Inner spaces are kept: "pad" is not "p ad".
        Assert.Empty(Search("p ad", Sample));
    }

    // ---- Matching ------------------------------------------------------------------------------

    [Theory]
    [InlineData("word")]
    [InlineData("WORD")]
    [InlineData("oR")]
    [InlineData("d")]
    public void Contains_IgnoresCase(string query) => Assert.Contains("Word", Names(Search(query, Sample)));

    [Fact]
    public void MatchesAnywhereInTheName()
    {
        Assert.Equal(["Calculator"], Names(Search("cul", Sample)));
        Assert.Equal(["Excel"], Names(Search("cel", Sample)));
    }

    [Fact]
    public void NoMatch_ReturnsEmpty() => Assert.Empty(Search("zzz", Sample));

    [Fact]
    public void FolderNamesAndAppIdsAreNotSearched()
    {
        Assert.Empty(Search("Tools", Sample));
        Assert.Empty(Search("Office", Sample));
        Assert.Empty(Search("8wekyb3d8bbwe", Sample));
    }

    [Fact]
    public void PackagedAppsAreSearchable_AndShowApps()
    {
        var result = Assert.Single(Search("calc", Sample));
        Assert.True(result.App.IsPackaged);
        Assert.Equal("Apps", result.FolderName);
    }

    [Fact]
    public void ResultCarriesAppDisplayNameAndFolder()
    {
        var word = Assert.Single(Search("word", Sample));
        Assert.Equal("word", word.App.AppId);
        Assert.Equal("Word", word.DisplayName);
        Assert.Equal("Microsoft Office", word.FolderName);

        var notepad = Assert.Single(Search("notepad", Sample));
        Assert.Equal(AppSearch.NoFolderName, notepad.FolderName);
        Assert.Equal("Apps", AppSearch.NoFolderName);
    }

    [Fact]
    public void RenamedApp_IsFoundByBothNames_AndShownByItsNewName()
    {
        var state = new StartState();
        Assert.Equal(RenameResult.Changed, state.RenameApp("word", "Word", "Essays"));

        var byNew = Assert.Single(Search("essay", Sample, state));
        var byOriginal = Assert.Single(Search("wor", Sample, state));
        Assert.Same(byNew.App, byOriginal.App);
        Assert.Equal("Essays", byNew.DisplayName);
        Assert.Equal("Essays", byOriginal.DisplayName);
        Assert.Equal("Microsoft Office", byNew.FolderName);
    }

    [Fact]
    public void AppMatchingByBothNames_AppearsOnce()
    {
        var state = new StartState();
        state.RenameApp("word", "Word", "Word Pad");

        var result = Assert.Single(Search("word", Sample, state));
        Assert.Equal("Word Pad", result.DisplayName);
    }

    [Fact]
    public void DuplicateAppIds_AppearOnce()
    {
        // The same app from both Start Menu roots (different case in the appId, different folder).
        var inventory = Inventory(App("c:\\x\\app.exe", "App", "One"), App("C:\\X\\APP.EXE", "App", "Two"), App("other", "App"));

        var results = Search("app", inventory);
        Assert.Equal(2, results.Count);
        Assert.Equal(results.Count, results.Select(r => r.App.AppId).Distinct(AppIds.Comparer).Count());
    }

    [Fact]
    public void SameDisplayName_BothShown_FolderTellsThemApart()
    {
        var inventory = Inventory(App("b", "Setup", "Beta"), App("a", "Setup", "Alpha"), App("c", "Setup"));

        var results = Search("setup", inventory);
        Assert.Equal(["Alpha", "Apps", "Beta"], results.Select(r => r.FolderName));
    }

    [Fact]
    public void MissingApp_IsNotFound_EvenByItsRename()
    {
        // "gone" has a pin and a rename in state but is not in the current inventory (hidden as missing).
        var state = new StartState();
        state.Pin("gone");
        state.RenameApp("gone", "Gone App", "Wordsmith");

        Assert.Equal(["Word"], Names(Search("word", Sample, state)));
        Assert.Empty(Search("gone", Sample, state));
        Assert.Empty(Search("wordsmith", Sample, state));
    }

    [Fact]
    public void DiacriticsAndWidthAreSignificant()
    {
        var inventory = Inventory(App("cafe", "Café Manager"), App("fw", "ＡＢＣ Tool"));

        Assert.Empty(Search("cafe", inventory));
        Assert.Single(Search("CAFÉ", inventory));
        Assert.Empty(Search("abc", inventory));
        Assert.Single(Search("ａｂｃ", inventory));
    }

    [Fact]
    public void NonAsciiCaseFolding()
    {
        var inventory = Inventory(App("ü", "Übersetzer"), App("ж", "Журнал"));

        Assert.Single(Search("über", inventory, culture: "de-DE"));
        Assert.Single(Search("ЖУР", inventory));
    }

    [Theory]
    [InlineData("int", "Internet Explorer")]
    [InlineData("INST", "Instagram")]
    [InlineData("inst", "Instagram")]
    [InlineData("i", "Instagram")]
    public void TurkishCulture_StillMatchesEnglishNames(string query, string expected)
    {
        var inventory = Inventory(App("ie", "Internet Explorer"), App("ig", "Instagram"), App("v", "Visio"));

        Assert.Contains(expected, Names(Search(query, inventory, culture: "tr-TR")));
    }

    [Fact]
    public void LigaturesAndSoftHyphens_MatchTheirPlainLetters()
    {
        var inventory = Inventory(App("lig", "\uFB01le tool"), App("shy", "Note\u00ADpad"));

        Assert.Equal(["\uFB01le tool"], Names(Search("fi", inventory)));
        Assert.Equal(["Note\u00ADpad"], Names(Search("notepad", inventory)));
    }

    [Fact]
    public void QueryOfOnlyIgnorableCharacters_MatchesNothing()
    {
        const string zeroWidthSpace = "\u200B";
        Assert.True(AppSearch.IsSearch(zeroWidthSpace));
        Assert.Empty(Search(zeroWidthSpace, Sample));
    }

    // ---- Order ---------------------------------------------------------------------------------

    [Fact]
    public void Order_PrefixMatchesFirst_ThenOthers_EachAToZ()
    {
        var inventory = Inventory(
            App("1", "Visual Studio Code"),
            App("2", "Code Insiders", "Dev"),
            App("3", "Xcode Helper"),
            App("4", "codec pack"),
            App("5", "Barcode Reader", "Tools"),
            App("6", "Unrelated"));

        Assert.Equal(
            ["Code Insiders", "codec pack", "Barcode Reader", "Visual Studio Code", "Xcode Helper"],
            Names(Search("code", inventory)));
    }

    [Fact]
    public void Order_UsesDisplayNames_AndAPrefixOfTheOriginalNameCounts()
    {
        var inventory = Inventory(App("vs", "Visual Studio"), App("zz", "Zebra Visuals"), App("aa", "Alpha"));
        var state = new StartState();
        state.RenameApp("vs", "Visual Studio", "Zed IDE");     // original name starts with "vis"
        state.RenameApp("aa", "Alpha", "Avisio");             // display name contains "vis"

        Assert.Equal(["Zed IDE", "Avisio", "Zebra Visuals"], Names(Search("vis", inventory, state)));
    }

    [Fact]
    public void Order_IsDeterministic_ForTies()
    {
        var apps = new[] { App("b", "Tool", "X"), App("a", "Tool", "X"), App("c", "tool"), App("d", "Tool", "A") };
        var expected = Search("tool", Inventory(apps)).Select(r => r.App.AppId).ToArray();

        // Same name (ignoring case) → by folder line ("A" < "Apps" < "X"), then appId.
        Assert.Equal(["d", "c", "a", "b"], expected);
        Assert.Equal(expected, Search("tool", Inventory(apps.Reverse().ToArray())).Select(r => r.App.AppId));
    }

    // ---- Count label ---------------------------------------------------------------------------

    [Theory]
    [InlineData(0, "No apps found")]
    [InlineData(1, "1 app")]
    [InlineData(2, "2 apps")]
    [InlineData(248, "248 apps")]
    public void CountText(int count, string expected) => Assert.Equal(expected, AppSearch.CountText(count));
}
