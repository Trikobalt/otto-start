using System.IO;
using OttoStart.Host;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Host;

public class LoggerTests
{
    [Fact]
    public void Writes_OneLinePerEntry_WithLevelAndPid()
    {
        using var dir = new TempFolder();
        var log = new Logger(Path.Combine(dir.Path, "sub", "log.txt"));
        log.Info("hello");
        log.Warn("careful");
        log.Error("broken", new InvalidOperationException("boom"));

        var lines = File.ReadAllLines(log.FilePath);
        Assert.Equal(3, lines.Length);
        Assert.Contains($"[{Environment.ProcessId}] INFO hello", lines[0]);
        Assert.Contains("WARN careful", lines[1]);
        Assert.Contains("ERROR broken: System.InvalidOperationException: boom", lines[2]);
    }

    [Fact]
    public void RollsAtMaxBytes_ToLog1_ReplacingTheOldOne()
    {
        using var dir = new TempFolder();
        var log = new Logger(Path.Combine(dir.Path, "log.txt"), maxBytes: 400);
        Assert.Equal(Path.Combine(dir.Path, "log.1.txt"), log.RolledPath);

        for (var i = 0; i < 40; i++)
            log.Info($"line {i:D2} " + new string('x', 30));

        Assert.True(new FileInfo(log.FilePath).Length <= 400);
        Assert.True(new FileInfo(log.RolledPath).Length <= 400);
        var all = File.ReadAllLines(log.RolledPath).Concat(File.ReadAllLines(log.FilePath)).ToList();
        Assert.EndsWith("line 39 " + new string('x', 30), all[^1]);
        // Entries in log.1 + log are consecutive: nothing lost in between.
        var numbers = all.Select(l => int.Parse(l.Split("line ")[1][..2])).ToList();
        Assert.Equal(Enumerable.Range(numbers[0], numbers.Count), numbers);
        Assert.Equal(2, Directory.GetFiles(dir.Path).Length);
    }

    [Fact]
    public void EntryLargerThanMax_StillWritten()
    {
        using var dir = new TempFolder();
        var log = new Logger(Path.Combine(dir.Path, "log.txt"), maxBytes: 10);
        log.Info(new string('a', 100));
        log.Info("b");
        Assert.Contains("INFO b", File.ReadAllText(log.FilePath));
        Assert.Contains(new string('a', 100), File.ReadAllText(log.RolledPath));
    }

    [Fact]
    public void NeverThrows_WhenThePathIsUnusable()
    {
        using var dir = new TempFolder();
        var blocker = Path.Combine(dir.Path, "file");
        File.WriteAllText(blocker, "");
        var log = new Logger(Path.Combine(blocker, "log.txt")); // a file where the folder should be
        log.Info("x");
        log.Error("y", new Exception());
        new Logger("").Info("z");
        new Logger("C:\\bad\0name\\log.txt").Info("z");
    }

    [Fact]
    public void ConcurrentWriters_LoseNothing()
    {
        using var dir = new TempFolder();
        var path = Path.Combine(dir.Path, "log.txt");
        var a = new Logger(path);
        var b = new Logger(path); // e.g. a second instance writing the same file
        Parallel.For(0, 200, i => (i % 2 == 0 ? a : b).Info($"n{i}"));
        Assert.Equal(200, File.ReadAllLines(path).Length);
    }
}
