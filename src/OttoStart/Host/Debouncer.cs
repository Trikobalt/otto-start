namespace OttoStart.Host;

/// <summary>
/// Runs an action once a burst of triggers has gone quiet for <see cref="Quiet"/>, but no later than
/// <see cref="MaxDelay"/> after the first trigger of the burst, so a steady stream of events (an
/// installer writing many shortcuts) still gets handled. The action runs on a timer (thread-pool)
/// thread, never concurrently with itself; a trigger that arrives while it runs starts a new burst.
/// Thread-safe.
/// </summary>
public sealed class Debouncer : IDisposable
{
    private readonly object _lock = new();
    private readonly object _runLock = new();
    private readonly Action _action;
    private readonly TimeProvider _clock;
    private readonly ITimer _timer;
    private long? _burstStart;
    private bool _disposed;

    public Debouncer(TimeSpan quiet, TimeSpan maxDelay, Action action, TimeProvider? clock = null)
    {
        ArgumentOutOfRangeException.ThrowIfLessThan(maxDelay, quiet);
        Quiet = quiet;
        MaxDelay = maxDelay;
        _action = action;
        _clock = clock ?? TimeProvider.System;
        _timer = _clock.CreateTimer(_ => Fire(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    public TimeSpan Quiet { get; }

    public TimeSpan MaxDelay { get; }

    public void Trigger()
    {
        lock (_lock)
        {
            if (_disposed)
                return;
            _burstStart ??= _clock.GetTimestamp();
            var left = MaxDelay - _clock.GetElapsedTime(_burstStart.Value);
            var due = left < Quiet ? left : Quiet;
            _timer.Change(due < TimeSpan.Zero ? TimeSpan.Zero : due, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _disposed = true;
            _timer.Dispose();
        }
    }

    private void Fire()
    {
        lock (_lock)
        {
            if (_disposed || _burstStart is null)
                return;
            _burstStart = null;
        }

        // A Trigger while the action runs can fire another callback; keep the action itself serial.
        lock (_runLock)
            _action();
    }
}
