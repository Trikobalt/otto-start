using System.Diagnostics;
using System.Windows.Threading;
using OttoStart.Host;

namespace OttoStart.Tests.Host;

public class SingleInstanceTests
{
    private static string UniqueName() => $@"Local\OttoStartTest.{Guid.NewGuid():N}";

    /// <summary>TryAcquire on another thread (a mutex is re-entrant for its owning thread, as a second process is not).</summary>
    private static SingleInstance? AcquireElsewhere(string name)
    {
        SingleInstance? result = null;
        var thread = new Thread(() => result = SingleInstance.TryAcquire(name));
        thread.Start();
        thread.Join();
        return result;
    }

    [Fact]
    public void SecondInstance_SignalsTheFirst_WhichSeesItOnItsDispatcher()
    {
        var name = UniqueName();
        UiThread.Run(() =>
        {
            using var first = SingleInstance.TryAcquire(name);
            Assert.NotNull(first);
            var uiThread = Thread.CurrentThread;
            var signals = 0;
            first.Signaled += () =>
            {
                Assert.Same(uiThread, Thread.CurrentThread);
                signals++;
            };
            first.StartListening(Dispatcher.CurrentDispatcher);

            var watch = Stopwatch.StartNew();
            Assert.Null(AcquireElsewhere(name));
            Assert.True(watch.Elapsed < TimeSpan.FromSeconds(1));
            Assert.True(UiThread.PumpUntil(() => signals == 1, TimeSpan.FromSeconds(2)));

            Assert.Null(AcquireElsewhere(name));
            Assert.True(UiThread.PumpUntil(() => signals == 2, TimeSpan.FromSeconds(2)));
        });
    }

    [Fact]
    public void SignalBeforeListening_IsNotLost()
    {
        var name = UniqueName();
        UiThread.Run(() =>
        {
            using var first = SingleInstance.TryAcquire(name);
            Assert.NotNull(first);
            Assert.Null(AcquireElsewhere(name)); // e.g. a click while the first instance is still starting
            var signals = 0;
            first.Signaled += () => signals++;
            first.StartListening(Dispatcher.CurrentDispatcher);
            Assert.True(UiThread.PumpUntil(() => signals == 1, TimeSpan.FromSeconds(2)));
        });
    }

    [Fact]
    public void AfterDispose_TheNextProcessBecomesTheInstance()
    {
        var name = UniqueName();
        UiThread.Run(() =>
        {
            var first = SingleInstance.TryAcquire(name);
            Assert.NotNull(first);
            first.StartListening(Dispatcher.CurrentDispatcher);
            first.Dispose();
            first.Dispose(); // idempotent

            var next = AcquireElsewhere(name);
            Assert.NotNull(next);
        });
    }

    [Fact]
    public void AbandonedMutex_IsTakenOver()
    {
        var name = UniqueName();
        // The owner thread ends without releasing: like a crashed instance.
        var crashed = new Thread(() => SingleInstance.TryAcquire(name));
        crashed.Start();
        crashed.Join();

        var next = AcquireElsewhere(name);
        Assert.NotNull(next);
    }

    [Fact]
    public void Owner_PublishesItsProcessId_ForTheForegroundHandOff_AndTimestampsSignals()
    {
        var name = UniqueName();
        Assert.Null(SingleInstance.ReadOwnerProcessId(name));
        UiThread.Run(() =>
        {
            var first = SingleInstance.TryAcquire(name);
            Assert.NotNull(first);
            Assert.Equal(Environment.ProcessId, SingleInstance.ReadOwnerProcessId(name));
            Assert.Equal(0, first.LastSignalTimestamp);

            var signals = 0;
            first.Signaled += () => signals++;
            first.StartListening(Dispatcher.CurrentDispatcher);
            var before = Stopwatch.GetTimestamp();
            Assert.Null(AcquireElsewhere(name)); // reads the id, allows it the foreground, signals
            Assert.True(UiThread.PumpUntil(() => signals == 1, TimeSpan.FromSeconds(2)));
            Assert.InRange(first.LastSignalTimestamp, before, Stopwatch.GetTimestamp());

            first.Dispose();
        });
        Assert.Null(SingleInstance.ReadOwnerProcessId(name));
    }
}
