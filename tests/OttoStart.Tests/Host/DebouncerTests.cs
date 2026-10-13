using OttoStart.Host;

namespace OttoStart.Tests.Host;

public class DebouncerTests
{
    private static readonly TimeSpan Quiet = TimeSpan.FromMilliseconds(200);
    private static readonly TimeSpan Max = TimeSpan.FromSeconds(1);

    private static (ManualClock Clock, Debouncer Debouncer, Func<int> Count) Create()
    {
        var clock = new ManualClock();
        var count = 0;
        var debouncer = new Debouncer(Quiet, Max, () => count++, clock);
        return (clock, debouncer, () => count);
    }

    [Fact]
    public void SingleTrigger_FiresOnceAfterQuiet()
    {
        var (clock, debouncer, count) = Create();
        debouncer.Trigger();
        clock.Advance(TimeSpan.FromMilliseconds(199));
        Assert.Equal(0, count());
        clock.Advance(TimeSpan.FromMilliseconds(1));
        Assert.Equal(1, count());
        clock.Advance(TimeSpan.FromSeconds(10));
        Assert.Equal(1, count());
    }

    [Fact]
    public void Burst_FiresOnceAfterTheLastTrigger()
    {
        var (clock, debouncer, count) = Create();
        for (var i = 0; i < 4; i++)
        {
            debouncer.Trigger();
            clock.Advance(TimeSpan.FromMilliseconds(150));
        }

        Assert.Equal(0, count());
        clock.Advance(TimeSpan.FromMilliseconds(50));
        Assert.Equal(1, count());
    }

    [Fact]
    public void SteadyStream_FiresAtMaxDelay()
    {
        var (clock, debouncer, count) = Create();
        var fired = new List<int>();
        for (var ms = 0; ms <= 2500; ms += 100)
        {
            debouncer.Trigger();
            clock.Advance(TimeSpan.FromMilliseconds(100));
            fired.Add(count());
        }

        // Triggers every 100 ms never leave 200 ms of quiet; the cap fires at 1 s and again at 2 s.
        Assert.Equal(0, fired[8]);  // t = 900 ms
        Assert.Equal(1, fired[9]);  // t = 1000 ms
        Assert.Equal(1, fired[18]); // t = 1900 ms
        Assert.Equal(2, fired[19]); // t = 2000 ms (new burst started at 1000 ms)
    }

    [Fact]
    public void TriggerAfterFire_StartsANewBurst()
    {
        var (clock, debouncer, count) = Create();
        debouncer.Trigger();
        clock.Advance(Quiet);
        debouncer.Trigger();
        clock.Advance(Quiet);
        Assert.Equal(2, count());
    }

    [Fact]
    public void Dispose_CancelsPending()
    {
        var (clock, debouncer, count) = Create();
        debouncer.Trigger();
        debouncer.Dispose();
        clock.Advance(TimeSpan.FromSeconds(5));
        debouncer.Trigger();
        clock.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(0, count());
    }

    [Fact]
    public void MaxDelayShorterThanQuiet_Throws() =>
        Assert.Throws<ArgumentOutOfRangeException>(() => new Debouncer(Max, Quiet, () => { }));

    [Fact]
    public async Task RealClock_Fires()
    {
        var fired = new TaskCompletionSource();
        using var debouncer = new Debouncer(TimeSpan.FromMilliseconds(50), TimeSpan.FromMilliseconds(200), () => fired.TrySetResult());
        debouncer.Trigger();
        debouncer.Trigger();
        Assert.Same(fired.Task, await Task.WhenAny(fired.Task, Task.Delay(5000)));
    }
}
