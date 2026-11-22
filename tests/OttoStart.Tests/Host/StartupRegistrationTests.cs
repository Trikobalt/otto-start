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

    [Theory]
    [InlineData(new byte[] { 0x03, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, false)]
    [InlineData(new byte[] { 0x07 }, false)]
    [InlineData(new byte[] { 0x02, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0, 0 }, true)]
    [InlineData(new byte[] { 0x06 }, true)]
    [InlineData(new byte[0], true)]
    public void IsEnabled_FollowsTaskManagersStartupApproved(byte[] approval, bool enabled)
    {
        var key = new FakeRunKey();
        key.Values["OttoStart"] = "\"C:\\other\\OttoStart.exe\"";
        key.Approvals["OttoStart"] = approval;
        Assert.Equal(enabled, new StartupRegistration(key, Exe).IsEnabled);
    }

    [Fact]
    public void IsEnabled_NeedsTheRunValue_EvenIfApproved()
    {
        var key = new FakeRunKey();
        key.Approvals["OttoStart"] = [0x02];
        Assert.False(new StartupRegistration(key, Exe).IsEnabled);
    }

    [Fact]
    public void Register_ClearsATaskManagerDisable_AndKeepsOtherApprovals()
    {
        using var dir = new TempFolder();
        var key = new FakeRunKey();
        key.Values["OttoStart"] = $"\"{Exe}\"";
        key.Approvals["OttoStart"] = [0x03];
        key.Approvals["OneDrive"] = [0x03];
        var registration = new StartupRegistration(key, Exe);
        Assert.False(registration.IsEnabled);

        Assert.True(registration.Register(NewLog(dir)));

        Assert.True(registration.IsEnabled);
        Assert.Equal(["OneDrive"], key.Approvals.Keys);
    }
}