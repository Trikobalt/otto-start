using System.Security.Principal;
using System.Windows.Threading;

namespace OttoStart.Host;

/// <summary>
/// One Otto Start per user session. The first process owns a named mutex; a later process (the user
/// clicked the taskbar pin) sets a named auto-reset event and exits. The owner waits for the event on
/// a background thread and raises <see cref="Signaled"/> on the UI dispatcher. Names live in the
/// session's <c>Local\</c> namespace and include the user's SID.
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private readonly ManualResetEvent _stop = new(false);
    private Thread? _listener;
    private bool _disposed;

    private SingleInstance(Mutex mutex, EventWaitHandle signal)
    {
        _mutex = mutex;
        _signal = signal;
    }

    /// <summary>Raised on the dispatcher passed to <see cref="StartListening"/> for every signal.</summary>
    public event Action? Signaled;

    /// <summary>The default name prefix: <c>Local\OttoStart.&lt;user SID&gt;</c>.</summary>
    public static string DefaultName =>
        $@"Local\OttoStart.{WindowsIdentity.GetCurrent().User?.Value ?? Environment.UserName}";

    /// <summary>
    /// Becomes the running instance and returns it, or, if another process already is, signals it and
    /// returns null (the caller exits). The event is created by whichever process gets there first, so a
    /// signal sent while the first instance is still starting is not lost: it is seen once that instance
    /// starts listening. An abandoned mutex (the previous instance crashed) is taken over.
    /// </summary>
    public static SingleInstance? TryAcquire(string? name = null)
    {
        name ??= DefaultName;
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, name + ".Show");
        var mutex = new Mutex(initiallyOwned: true, name + ".Instance", out var createdNew);
        var owned = createdNew;
        if (!owned)
        {
            try
            {
                owned = mutex.WaitOne(0);
            }
            catch (AbandonedMutexException)
            {
                owned = true;
            }
        }

        if (owned)
            return new SingleInstance(mutex, signal);

        signal.Set();
        signal.Dispose();
        mutex.Dispose();
        return null;
    }

    /// <summary>Starts the background wait. Signals are raised on <paramref name="dispatcher"/>.</summary>
    public void StartListening(Dispatcher dispatcher)
    {
        if (_listener is not null)
            return;
        _listener = new Thread(() =>
        {
            var handles = new WaitHandle[] { _signal, _stop };
            while (WaitHandle.WaitAny(handles) == 0)
                dispatcher.BeginInvoke(() => Signaled?.Invoke());
        })
        { IsBackground = true, Name = "OttoStart signal" };
        _listener.Start();
    }

    /// <summary>Stops listening and releases the mutex. Call on the thread that acquired it (the UI thread).</summary>
    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        _stop.Set();
        _listener?.Join(TimeSpan.FromSeconds(1));
        try
        {
            _mutex.ReleaseMutex();
        }
        catch (ApplicationException)
        {
            // Not owned by this thread; the OS releases it when the process ends.
        }

        _mutex.Dispose();
        _signal.Dispose();
        _stop.Dispose();
    }
}
