using System.IO;
using System.Security;
using OttoStart.Host;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Host;

public class StartupRegistrationTests
{
    private const string Exe = @"C:\Users\Some One\AppData\Local\Programs\OttoStart\OttoStart.exe";

    private static Logger NewLog(TempFolder dir) => new(Path.Combine(dir.Path, "log.txt"));

    [Fact]
    public void Register_WritesQuotedExePath()
    {
        using var dir = new TempFolder();
        var key = new FakeRunKey();
        var registration = new StartupRegistration(key, Exe);
        Assert.False(registration.IsRegistered);

        Assert.True(registration.Register(NewLog(dir)));

        Assert.Equal($"\"{Exe}\"", key.Values["OttoStart"]);
        Assert.True(registration.IsRegistered);
        Assert.Single(key.Values);
    }

    [Fact]
    public void Register_OverwritesAnOldPath()
    {
        using var dir = new TempFolder();
        var key = new FakeRunKey();
        key.Values["OttoStart"] = "\"C:\\old\\OttoStart.exe\"";
        var registration = new StartupRegistration(key, Exe);
        Assert.False(registration.IsRegistered);
        registration.Register(NewLog(dir));
        Assert.True(registration.IsRegistered);
    }

    [Fact]
    public void Unregister_RemovesOnlyOurValue_AndToleratesMissing()
    {
        using var dir = new TempFolder();
        var key = new FakeRunKey();
        key.Values["OneDrive"] = "x";
        var registration = new StartupRegistration(key, Exe);
        registration.Register(NewLog(dir));

        Assert.True(registration.Unregister(NewLog(dir)));
        Assert.True(registration.Unregister(NewLog(dir)));
        Assert.False(registration.IsRegistered);
        Assert.Equal(["OneDrive"], key.Values.Keys);
    }

    [Theory]
    [InlineData(typeof(UnauthorizedAccessException))]
    [InlineData(typeof(SecurityException))]
    [InlineData(typeof(IOException))]
    public void RegistryErrors_ReturnFalseAndLog(Type exceptionType)
    {
        using var dir = new TempFolder();
        var key = new FakeRunKey { FailWith = (Exception)Activator.CreateInstance(exceptionType)! };
        var log = NewLog(dir);
        var registration = new StartupRegistration(key, Exe);
        Assert.False(registration.Register(log));
        Assert.False(registration.Unregister(log));
        Assert.Contains("Startup registration failed", File.ReadAllText(log.FilePath));
    }

    [Fact]
    public void RelativeExePath_IsMadeAbsolute() =>
        Assert.True(Path.IsPathFullyQualified(new StartupRegistration(new FakeRunKey(), "OttoStart.exe").ExePath));
}
