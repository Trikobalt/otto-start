using OttoStart.Host;

namespace OttoStart.Tests.Host;

public class EnvironmentMergeTests
{
    private static readonly IReadOnlySet<string> NoPrevious = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

    private static Dictionary<string, string> Process(params (string Name, string Value)[] vars) =>
        vars.ToDictionary(v => v.Name, v => v.Value, StringComparer.OrdinalIgnoreCase);

    private static EnvironmentVariable Sz(string name, string value) => new(name, value, false);

    private static EnvironmentVariable ExpandSz(string name, string value) => new(name, value, true);

    private static EnvironmentSnapshot Registry(EnvironmentVariable[]? machine = null, EnvironmentVariable[]? user = null,
        EnvironmentVariable[]? volatileVars = null) =>
        new(machine ?? [], volatileVars ?? [], user ?? []);

    private static HashSet<string> Names(params string[] names) => new(names, StringComparer.OrdinalIgnoreCase);

    [Fact]
    public void UnchangedEnvironment_NoChanges()
    {
        var current = Process(("Path", @"C:\Windows;C:\Users\o\bin"), ("TEMP", @"C:\Users\o\Temp"), ("SystemRoot", @"C:\Windows"));
        var registry = Registry(
            machine: [ExpandSz("Path", @"%SystemRoot%")],
            user: [ExpandSz("Path", @"C:\Users\o\bin"), Sz("TEMP", @"C:\Users\o\Temp")]);
        Assert.Empty(EnvironmentMerge.Compute(current, registry, registry.Names));
    }

    [Fact]
    public void Path_IsMachinePlusUser_Expanded()
    {
        var current = Process(("Path", @"C:\old"), ("SystemRoot", @"C:\Windows"), ("USERPROFILE", @"C:\Users\o"));
        var registry = Registry(
            machine: [ExpandSz("Path", @"%SystemRoot%\system32;%SystemRoot%;")],
            user: [ExpandSz("PATH", @"%USERPROFILE%\.dotnet\tools;C:\Git\cmd")]);

        var changes = EnvironmentMerge.Compute(current, registry, NoPrevious);

        Assert.Equal(@"C:\Windows\system32;C:\Windows;C:\Users\o\.dotnet\tools;C:\Git\cmd", changes["Path"]);
        Assert.Single(changes);
    }

    [Fact]
    public void Path_OnlyMachine_OrOnlyUser()
    {
        var current = Process(("Path", "x"));
        Assert.Equal("m", EnvironmentMerge.Compute(current, Registry(machine: [Sz("Path", "m")]), NoPrevious)["Path"]);
        Assert.Equal("u", EnvironmentMerge.Compute(current, Registry(user: [Sz("Path", "u")]), NoPrevious)["Path"]);
        Assert.Equal("m", EnvironmentMerge.Compute(current, Registry(machine: [Sz("Path", "m")], user: [Sz("Path", "")]), NoPrevious)["Path"]);
    }

    [Fact]
    public void NewUserVariable_IsAdded_AndUserOverridesMachine()
    {
        var current = Process(("JAVA_HOME", "old"));
        var registry = Registry(
            machine: [Sz("JAVA_HOME", @"C:\jdk-machine"), Sz("NEWMACHINE", "1")],
            user: [Sz("JAVA_HOME", @"C:\jdk-user"), Sz("GOPATH", @"C:\go")]);

        var changes = EnvironmentMerge.Compute(current, registry, NoPrevious);

        Assert.Equal(@"C:\jdk-user", changes["JAVA_HOME"]);
        Assert.Equal(@"C:\go", changes["GOPATH"]);
        Assert.Equal("1", changes["NEWMACHINE"]);
    }

    [Fact]
    public void ExpandSz_SeesMachineAndEarlierValues_SzIsLiteral()
    {
        var current = Process(("SystemDrive", "C:"));
        var registry = Registry(
            machine: [Sz("TOOLS", @"%SystemDrive%\tools"), ExpandSz("BIN", @"%TOOLS%\bin")],
            user: [ExpandSz("MINE", @"%BIN%;%NOPE%;50%")]);

        var changes = EnvironmentMerge.Compute(current, registry, NoPrevious);

        Assert.Equal(@"%SystemDrive%\tools", changes["TOOLS"]); // REG_SZ: not expanded
        Assert.Equal(@"%SystemDrive%\tools\bin", changes["BIN"]);
        Assert.Equal(@"%SystemDrive%\tools\bin;%NOPE%;50%", changes["MINE"]);
    }

    [Fact]
    public void VolatileVariables_AreApplied_BeforeUser()
    {
        var registry = Registry(
            volatileVars: [Sz("LOCALAPPDATA", @"C:\Users\o\AppData\Local")],
            user: [ExpandSz("TEMP", @"%LOCALAPPDATA%\Temp")]);
        var changes = EnvironmentMerge.Compute(Process(), registry, NoPrevious);
        Assert.Equal(@"C:\Users\o\AppData\Local\Temp", changes["TEMP"]);
    }

    [Fact]
    public void VariableDeletedFromRegistry_IsRemoved_OnlyIfItCameFromTheRegistry()
    {
        var current = Process(("OLDTOOL", "1"), ("COMPUTERNAME", "BOX"), ("OTTO_PROCESS_ONLY", "x"));
        var registry = Registry(user: [Sz("KEEP", "k")]);

        var changes = EnvironmentMerge.Compute(current, registry, Names("OLDTOOL", "KEEP"));

        Assert.True(changes.ContainsKey("OLDTOOL"));
        Assert.Null(changes["OLDTOOL"]);
        Assert.False(changes.ContainsKey("COMPUTERNAME")); // set by Windows per session, never in these keys
        Assert.False(changes.ContainsKey("OTTO_PROCESS_ONLY"));
    }

    [Fact]
    public void NamesAreCaseInsensitive_ExistingSpellingKept()
    {
        var current = Process(("Path", "old"));
        var changes = EnvironmentMerge.Compute(current, Registry(machine: [Sz("PATH", "new")]), NoPrevious);
        Assert.Equal("Path", Assert.Single(changes).Key);
    }

    [Theory]
    [InlineData("plain", "plain")]
    [InlineData("%A%", "1")]
    [InlineData("%a%-%B%", "1-2")]
    [InlineData("%A", "%A")]
    [InlineData("%%A%", "%1")]
    [InlineData("100%", "100%")]
    [InlineData("%X%%A%", "%X%1")]
    [InlineData("%%", "%%")]
    public void Expand(string value, string expected) =>
        Assert.Equal(expected, EnvironmentMerge.Expand(value, Process(("A", "1"), ("B", "2"))));
}
