extern alias launcher;

using System.IO;
using System.Security.Principal;
using System.Windows.Threading;
using OttoStart.Host;
using OttoStart.Tests.Host;
using Launcher = launcher::OttoStartLauncher.Launcher;
using LauncherNames = launcher::OttoStart.Host.InstanceNames;

namespace OttoStart.Tests.OttoStartLauncher;

/// <summary>
/// <c>OttoStartLauncher</c> (the taskbar pin's target) against the app's <see cref="SingleInstance"/>. The launcher is
/// referenced under the <c>launcher</c> alias because it compiles its own copy of <see cref="InstanceNames"/>.
/// </summary>
public class LauncherTests
{
    private static string UniqueName() => $@"Local\OttoStartTest.{Guid.NewGuid():N}";

    [Fact]
    public void LauncherAndApp_BuildTheSameNames()
    {
        Assert.Equal(SingleInstance.DefaultName, LauncherNames.DefaultPrefix);
        Assert.Equal(InstanceNames.DefaultPrefix, LauncherNames.DefaultPrefix);
        // Unchanged since step 7, so an installed launcher and an older running app still find each other.
        Assert.Equal($@"Local\OttoStart.{WindowsIdentity.GetCurrent().User!.Value}", LauncherNames.DefaultPrefix);

        var prefix = UniqueName();
        Assert.Equal(InstanceNames.Mutex(prefix), LauncherNames.Mutex(prefix));
        Assert.Equal(InstanceNames.ToggleEvent(prefix), LauncherNames.ToggleEvent(prefix));
        Assert.Equal(InstanceNames.ProcessId(prefix), LauncherNames.ProcessId(prefix));
        Assert.Equal(prefix + ".Instance", LauncherNames.Mutex(prefix));
        Assert.Equal(prefix + ".Show", LauncherNames.ToggleEvent(prefix));
        Assert.Equal(prefix + ".Pid", LauncherNames.ProcessId(prefix));
    }

    [Fact]
    public void Running_IsSignalled_AndNothingIsStarted()
    {
        var name = UniqueName();
        UiThread.Run(() =>
        {
            using var owner = SingleInstance.TryAcquire(name);
            Assert.NotNull(owner);
            var signals = 0;
            owner.Signaled += () => signals++;
            owner.StartListening(Dispatcher.CurrentDispatcher);

            // The launcher reads the owner's id the same way the app's second process does.
            Assert.Equal(Environment.ProcessId, Launcher.ReadOwnerProcessId(name));

            var started = 0;
            Assert.Equal(Launcher.Signalled, Launcher.Run(name, Path.GetTempPath(), _ => ++started > 0));
            Assert.True(UiThread.PumpUntil(() => signals == 1, TimeSpan.FromSeconds(2)));
            Assert.Equal(Launcher.Signalled, Launcher.Run(name, Path.GetTempPath(), _ => ++started > 0));
            Assert.True(UiThread.PumpUntil(() => signals == 2, TimeSpan.FromSeconds(2)));
            Assert.Equal(0, started);
        });
    }

    [Fact]
    public void SignalFromTheLauncher_BeforeTheOwnerListens_IsNotLost()
    {
        var name = UniqueName();
        UiThread.Run(() =>
        {
            using var owner = SingleInstance.TryAcquire(name);
            Assert.NotNull(owner);
            Assert.Equal(Launcher.Signalled, Launcher.Run(name, Path.GetTempPath(), _ => true));
            var signals = 0;
            owner.Signaled += () => signals++;
            owner.StartListening(Dispatcher.CurrentDispatcher);
            Assert.True(UiThread.PumpUntil(() => signals == 1, TimeSpan.FromSeconds(2)));
        });
    }

    [Fact]
    public void NotRunning_StartsTheAppFromTheLaunchersFolder()
    {
        using var dir = new TempDir();
        var app = Path.Combine(dir.Path, Launcher.AppFileName);
        File.WriteAllText(app, "");
        var started = new List<string>();

        Assert.Equal(Launcher.Started, Launcher.Run(UniqueName(), dir.Path, path => { started.Add(path); return true; }));
        Assert.Equal([app], started);
    }

    [Fact]
    public void NotRunning_AfterTheOwnerExited_StartsTheApp()
    {
        var name = UniqueName();
        UiThread.Run(() =>
        {
            var owner = SingleInstance.TryAcquire(name);
            Assert.NotNull(owner);
            owner.Dispose();
        });
        using var dir = new TempDir();
        File.WriteAllText(Path.Combine(dir.Path, Launcher.AppFileName), "");

        Assert.Equal(Launcher.Started, Launcher.Run(name, dir.Path, _ => true));
    }

    [Fact]
    public void NotRunning_ReportsAMissingApp_AFailedStart_AndAThrowingStart()
    {
        using var dir = new TempDir();
        Assert.Equal(Launcher.AppMissing, Launcher.Run(UniqueName(), dir.Path, _ => throw new InvalidOperationException("not called")));

        File.WriteAllText(Path.Combine(dir.Path, Launcher.AppFileName), "");
        Assert.Equal(Launcher.StartFailed, Launcher.Run(UniqueName(), dir.Path, _ => false));
        Assert.Equal(Launcher.Failed, Launcher.Run(UniqueName(), dir.Path, _ => throw new InvalidOperationException("boom")));
    }

    [Fact]
    public void StartProcess_ReturnsFalse_ForAFileThatIsNotAProgram()
    {
        using var dir = new TempDir();
        var path = Path.Combine(dir.Path, Launcher.AppFileName);
        File.WriteAllText(path, "not a program");
        Assert.False(Launcher.StartProcess(path));
        Assert.False(Launcher.StartProcess(Path.Combine(dir.Path, "missing.exe")));
    }

    [Fact]
    public void ReadOwnerProcessId_IsNull_WithoutAnOwner()
    {
        Assert.Null(Launcher.ReadOwnerProcessId(UniqueName()));
    }

    private sealed class TempDir : IDisposable
    {
        public TempDir()
        {
            Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OttoStartTests", Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(Path);
        }

        public string Path { get; }

        public void Dispose()
        {
            try
            {
                Directory.Delete(Path, recursive: true);
            }
            catch (IOException)
            {
            }
        }
    }
}
