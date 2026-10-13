using OttoStart.Core.Inventory;

namespace OttoStart.Core.Tests.Inventory;

public class AppIdsTests
{
    [Fact]
    public void ForTarget_LowerCasesAndNormalizesThePath()
    {
        Assert.Equal(@"c:\program files\app\app.exe", AppIds.ForTarget(@"C:\Program Files\App\Sub\..\App.EXE", null));
    }

    [Fact]
    public void ForTarget_ExpandsEnvironmentVariables()
    {
        var expected = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "notepad.exe")
            .ToLowerInvariant();

        Assert.Equal(expected, AppIds.ForTarget(@"%SystemRoot%\notepad.exe", null));
    }

    [Fact]
    public void ForTarget_AppendsTrimmedArgumentsAfterASpace()
    {
        Assert.Equal(@"c:\app.exe --profile Work", AppIds.ForTarget(@"C:\App.exe", "  --profile Work  "));
        Assert.Equal(@"c:\app.exe", AppIds.ForTarget(@"C:\App.exe", "   "));
    }

    [Fact]
    public void ForTarget_StripsQuotesAndSurroundingSpace()
    {
        Assert.Equal(@"c:\app.exe", AppIds.ForTarget(" \"C:\\App.exe\" ", null));
    }

    [Fact]
    public void ForShortcutPath_IsRelativeToTheRoot()
    {
        Assert.Equal(@"office\word.lnk", AppIds.ForShortcutPath(@"C:\Start\Programs\", @"C:\Start\Programs\Office\Word.lnk"));
    }

    [Fact]
    public void Comparer_IgnoresCase()
    {
        Assert.True(AppIds.Comparer.Equals(@"c:\app.exe --X", @"C:\APP.EXE --x"));
    }
}
