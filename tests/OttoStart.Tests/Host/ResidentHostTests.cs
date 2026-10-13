using System.IO;
using System.Windows.Threading;
using OttoStart.Core.Inventory;
using OttoStart.Host;
using OttoStart.Tests.Icons;

namespace OttoStart.Tests.Host;

/// <summary>
/// The whole host on this machine: reads the real Start Menu and packages (read-only), shows a tray icon
/// for a moment; state and log go to a temp folder.
/// </summary>
[Trait("Category", "Integration")]
public class ResidentHostTests
{
    [Fact]
    public void StartToggleExit()
    {
        using var dir = new TempFolder();
        var name = $@"Local\OttoStartTest.{Guid.NewGuid():N}";
        var log = new Logger(Path.Combine(dir.Path, "log.txt"));
        var statePath = Path.Combine(dir.Path, "state.json");

        UiThread.Run(() =>
        {
            using var instance = SingleInstance.TryAcquire(name)!;
            var host = new ResidentHost(Dispatcher.CurrentDispatcher, instance, log, statePath);
            var toggles = 0;
            var exited = false;
            host.ToggleRequested += () => toggles++;
            host.ExitRequested += () => exited = true;
            host.Start();

            Assert.True(UiThread.PumpUntil(
                () => host.Model.StateReady && host.Model.Inventory != AppInventory.NotScanned, TimeSpan.FromSeconds(30)));
            Assert.NotEmpty(host.Model.Inventory.Apps);
            Assert.True(File.Exists(statePath)); // first reconcile saved firstSeen

            // A second launch toggles; one right after a deactivate-hide doesn't.
            Signal(name);
            Assert.True(UiThread.PumpUntil(() => toggles == 1, TimeSpan.FromSeconds(2)));
            host.ToggleGuard.NoteDeactivateHide();
            Signal(name);
            UiThread.PumpUntil(() => false, TimeSpan.FromMilliseconds(200));
            Assert.Equal(1, toggles);

            host.Exit();
            Assert.True(exited);
            host.Dispose(); // idempotent
        });

        var text = File.ReadAllText(log.FilePath);
        Assert.Contains("State load: Missing", text);
        Assert.Contains("Scan (All):", text);
        Assert.Contains("Toggle requested", text);
        Assert.Contains("Toggle signal ignored", text);
        Assert.Contains("Stopped", text);
    }

    private static void Signal(string name)
    {
        SingleInstance? acquired = null;
        var thread = new Thread(() => acquired = SingleInstance.TryAcquire(name));
        thread.Start();
        thread.Join();
        Assert.Null(acquired);
    }
}
