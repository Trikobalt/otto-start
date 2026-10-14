using System.Diagnostics;
using System.IO;
using System.IO.MemoryMappedFiles;
using System.Windows.Threading;
using OttoStart.Interop;

namespace OttoStart.Host;

/// <summary>
/// One Otto Start per user session. The first process owns a named mutex; a later process (the user
/// clicked the taskbar pin) sets a named auto-reset event and exits. The owner waits for the event on
/// a background thread and raises <see cref="Signaled"/> on the UI dispatcher. Names: <see cref="InstanceNames"/>
/// (per user and session; shared with <c>OttoStartLauncher</c>, which does what a second process does here).
/// <para>Foreground rights: the owner runs in the background, so Windows may refuse to bring its panel
/// to the front. The second process was started by the shell right after the user's click and does have
/// foreground rights, so before signalling it passes them on with <c>AllowSetForegroundWindow</c> to the
/// owner's process id, which the owner publishes in a small named memory block (<c>...Pid</c>).</para>
/// </summary>
public sealed class SingleInstance : IDisposable
{
    private readonly Mutex _mutex;
    private readonly EventWaitHandle _signal;
    private readonly ManualResetEvent _stop = new(false);
    private readonly MemoryMappedFile? _pid;
    private Thread? _listener;
    private long _lastSignal;
    private bool _disposed;

    private SingleInstance(Mutex mutex, EventWaitHandle signal, MemoryMappedFile? pid)
    {
        _mutex = mutex;
        _signal = signal;
        _pid = pid;
    }

    /// <summary>Raised on the dispatcher passed to <see cref="StartListening"/> for every signal.</summary>
    public event Action? Signaled;

    /// <summary>
    /// <see cref="Stopwatch.GetTimestamp"/> of the latest signal, taken on the listening thread the moment
    /// the event fired (before the dispatcher hop); 0 before the first. For the open-latency log.
    /// </summary>
    public long LastSignalTimestamp => Interlocked.Read(ref _lastSignal);

    /// <summary>The default name prefix: <c>Local\OttoStart.&lt;user SID&gt;</c>.</summary>
    public static string DefaultName => InstanceNames.DefaultPrefix;

    /// <summary>
    /// Becomes the running instance and returns it, or, if another process already is, signals it and
    /// returns null (the caller exits). The event is created by whichever process gets there first, so a
    /// signal sent while the first instance is still starting is not lost: it is seen once that instance
    /// starts listening. An abandoned mutex (the previous instance crashed) is taken over.
    /// </summary>
    public static SingleInstance? TryAcquire(string? name = null)
    {
        name ??= DefaultName;
        var signal = new EventWaitHandle(false, EventResetMode.AutoReset, InstanceNames.ToggleEvent(name));
        var mutex = new Mutex(initiallyOwned: true, InstanceNames.Mutex(name), out var createdNew);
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
            return new SingleInstance(mutex, signal, PublishProcessId(name));

        AllowOwnerToTakeForeground(name);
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
            {
                Interlocked.Exchange(ref _lastSignal, Stopwatch.GetTimestamp());
                dispatcher.BeginInvoke(() => Signaled?.Invoke());
            }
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
        _pid?.Dispose();
    }

    /// <summary>The owner's process id as published under <paramref name="name"/>, or null if there is none (yet).</summary>
    internal static int? ReadOwnerProcessId(string name)
    {
        try
        {
            using var map = MemoryMappedFile.OpenExisting(InstanceNames.ProcessId(name), MemoryMappedFileRights.Read);
            using var view = map.CreateViewAccessor(0, sizeof(int), MemoryMappedFileAccess.Read);
            var pid = view.ReadInt32(0);
            return pid > 0 ? pid : null;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>Owner side: publish our process id for <see cref="AllowOwnerToTakeForeground"/>. Null if that fails.</summary>
    private static MemoryMappedFile? PublishProcessId(string name)
    {
        try
        {
            var map = MemoryMappedFile.CreateOrOpen(InstanceNames.ProcessId(name), sizeof(int));
            using var view = map.CreateViewAccessor(0, sizeof(int));
            view.Write(0, Environment.ProcessId);
            return map;
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>
    /// Second-process side: hand our foreground rights to the owner so its panel can activate. If the owner's
    /// id isn't readable (publishing failed), nothing is granted: granting ASFW_ANY would let any process
    /// take the foreground and gains nothing. Failure is harmless (the panel then may open without focus).
    /// </summary>
    private static void AllowOwnerToTakeForeground(string name)
    {
        if (ReadOwnerProcessId(name) is { } id)
            NativeMethods.AllowSetForegroundWindow((uint)id);
    }
}
