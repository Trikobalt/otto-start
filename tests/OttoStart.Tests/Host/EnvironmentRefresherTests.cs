using System.IO;
using OttoStart.Host;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Host;

public sealed class EnvironmentRefresherTests : IDisposable
{
    private readonly TempFolder _dir = new();
    private readonly Logger _log;
    private readonly FakeSource _source = new();
    private readonly Dictionary<string, string> _process = new(StringComparer.OrdinalIgnoreCase);
    private readonly EnvironmentRefresher _refresher;

    public EnvironmentRefresherTests()
    {
        _log = new Logger(Path.Combine(_dir.Path, "log.txt"));
        _refresher = new EnvironmentRefresher(_source, _log, () => new Dictionary<string, string>(_process, StringComparer.OrdinalIgnoreCase),
            (name, value) =>
            {
                if (value is null)
                    _process.Remove(name);
                else
                    _process[name] = value;
            });
    }

    public void Dispose() => _dir.Dispose();

    private string LogText => File.ReadAllText(_log.FilePath);

    [Fact]
    public void Refresh_AddsChangesAndRemoves_AndLogs()
    {
        _process["Path"] = @"C:\Windows";
        _process["OLDTOOL"] = "1";
        _process["SESSIONONLY"] = "s";
        _source.Snapshot = new([new("Path", @"C:\Windows", false)], [], [new("OLDTOOL", "1", false)]);
        _refresher.Snapshot();

        // An installer adds Git to the user Path and removes OLDTOOL.
        _source.Snapshot = new([new("Path", @"C:\Windows", false)], [], [new("Path", @"C:\Git\cmd", false), new("NEWVAR", "n", false)]);
        _refresher.Refresh();

        Assert.Equal(@"C:\Windows;C:\Git\cmd", _process["Path"]);
        Assert.Equal("n", _process["NEWVAR"]);
        Assert.False(_process.ContainsKey("OLDTOOL"));
        Assert.Equal("s", _process["SESSIONONLY"]);
        Assert.Contains("Environment refreshed: set ", LogText);
        Assert.Contains("removed OLDTOOL", LogText);

        _refresher.Refresh();
        Assert.Contains("Environment refreshed: no changes", LogText);
    }

    [Fact]
    public void UnreadableRegistry_ChangesNothing()
    {
        _process["Path"] = "p";
        _source.Snapshot = new([new("Path", "p", false)], [], []);
        _refresher.Snapshot();
        _source.Snapshot = null;
        _refresher.Refresh();
        Assert.Equal("p", _process["Path"]);
        Assert.Contains("Environment refresh skipped", LogText);
    }

    [Fact]
    public void SourceThrows_IsLogged()
    {
        _source.Throw = true;
        _refresher.Refresh();
        Assert.Contains("Environment refresh failed", LogText);
    }

    [Fact]
    public void RealRegistry_ReadsMachinePath()
    {
        var snapshot = new RegistryEnvironmentSource().Read();
        Assert.NotNull(snapshot);
        Assert.Contains(snapshot.Machine, v => string.Equals(v.Name, "Path", StringComparison.OrdinalIgnoreCase));
    }

    private sealed class FakeSource : IEnvironmentSource
    {
        public EnvironmentSnapshot? Snapshot { get; set; } = new([], [], []);

        public bool Throw { get; set; }

        public EnvironmentSnapshot? Read() => Throw ? throw new InvalidOperationException("boom") : Snapshot;
    }
}
