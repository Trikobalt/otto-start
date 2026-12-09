using System.Windows.Automation;
using OttoStart.Host;
using OttoStart.Panel;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Takeover;

/// <summary>
/// Finds the Start buttons with UI Automation (child with AutomationId <c>StartButton</c> of every <c>Shell_TrayWnd</c> /
/// <c>Shell_SecondaryTrayWnd</c>) on its own background thread, and publishes them as an immutable
/// <see cref="StartButtonMap"/> that the hook callbacks only read (<see cref="Map"/>). Never called from a hook callback.
/// <list type="bullet">
/// <item>Every <see cref="PollInterval"/>, and on <see cref="RequestRefresh"/>: the taskbar windows are listed again (cheap)
/// and the cached Start-button elements' rectangles re-read (one UIA property each; a centred taskbar moves its Start
/// button whenever app buttons come or go).</item>
/// <item>The elements are searched again (a UIA tree search) when the set of taskbar windows changes, an element is gone,
/// or a full refresh is asked for (TaskbarCreated, display or DPI change).</item>
/// </list>
/// </summary>
internal sealed class StartButtonLocator : IDisposable
{
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(2);

    private const string PrimaryTaskbarClass = "Shell_TrayWnd";
    private const string SecondaryTaskbarClass = "Shell_SecondaryTrayWnd";
    private const string StartButtonId = "StartButton";

    private readonly Logger _log;
    private readonly AutoResetEvent _refresh = new(false);
    private readonly ManualResetEvent _stop = new(false);
    private readonly Thread _thread;
    private StartButtonMap _map = StartButtonMap.Empty;
    private int _fullRequested = 1;
    private List<(IntPtr Taskbar, AutomationElement? Start)> _elements = [];
    private string _taskbarKey = "";
    private string? _lastFailure;

    public StartButtonLocator(Logger log)
    {
        _log = log;
        _thread = new Thread(Run) { IsBackground = true, Name = "OttoStart Start-button locator", Priority = ThreadPriority.BelowNormal };
        _thread.SetApartmentState(ApartmentState.MTA);
    }

    /// <summary>The latest rectangles (any thread; never blocks).</summary>
    public StartButtonMap Map => Volatile.Read(ref _map);

    public void Start() => _thread.Start();

    /// <summary>Any thread, cheap (hook callbacks may call it): refresh soon; <paramref name="full"/> = search the elements again.</summary>
    public void RequestRefresh(bool full)
    {
        if (full)
            Volatile.Write(ref _fullRequested, 1);
        _refresh.Set();
    }

    public void Dispose()
    {
        _stop.Set();
        if (_thread.IsAlive && !_thread.Join(TimeSpan.FromSeconds(2)))
            _log.Warn("Start-button locator did not stop within 2 s (a UI Automation call is slow); left to end with the process");
    }

    private void Run()
    {
        var handles = new WaitHandle[] { _stop, _refresh };
        do
        {
            try
            {
                Refresh(Interlocked.Exchange(ref _fullRequested, 0) == 1);
            }
            catch (Exception ex)
            {
                NoteFailure("Start-button locator failed", ex);
            }
        }
        while (WaitHandle.WaitAny(handles, PollInterval) != 0);
    }

    private void Refresh(bool full)
    {
        var taskbars = Taskbars();
        var key = string.Join(";", taskbars.Select(t => t.Hwnd.ToString("X")));
        var searched = false;
        if (full || key != _taskbarKey)
        {
            Search(taskbars, key);
            searched = true;
        }

        if (!TryReadRects(out var starts) && !searched)
        {
            Search(taskbars, key);
            searched = true;
            TryReadRects(out starts);
        }

        var map = new StartButtonMap(taskbars.Select(t => t.Rect).ToArray(), starts);
        var previous = Map;
        if (!map.SameAs(previous))
            Volatile.Write(ref _map, map);
        if (searched && (!map.SameAs(previous) || full))
            _log.Info($"Start-button takeover: {map}");
    }

    private void Search(List<(IntPtr Hwnd, PixelRect Rect)> taskbars, string key)
    {
        var condition = new PropertyCondition(AutomationElement.AutomationIdProperty, StartButtonId);
        var elements = new List<(IntPtr, AutomationElement?)>();
        foreach (var (hwnd, _) in taskbars)
        {
            AutomationElement? start = null;
            try
            {
                start = AutomationElement.FromHandle(hwnd).FindFirst(TreeScope.Descendants, condition);
                if (start is null)
                    NoteFailure($"Start-button takeover: no StartButton under taskbar 0x{hwnd:X}", null);
            }
            catch (Exception ex)
            {
                NoteFailure($"Start-button takeover: UI Automation search on taskbar 0x{hwnd:X} failed", ex);
            }

            elements.Add((hwnd, start));
        }

        _elements = elements;
        _taskbarKey = key;
    }

    /// <summary>
    /// The cached elements' rectangles; false if one is gone (explorer restarted, taskbar recreated) or was not found by
    /// the last search (the taskbar's content was still being built, e.g. right after sign-in or a Windows update), so
    /// the caller searches again instead of leaving that Start button unknown until the taskbar windows change.
    /// </summary>
    private bool TryReadRects(out PixelRect[] rects)
    {
        var list = new List<PixelRect>();
        var ok = true;
        foreach (var (_, start) in _elements)
        {
            if (start is null)
            {
                ok = false;
                continue;
            }

            try
            {
                var r = start.Current.BoundingRectangle;
                if (r.IsEmpty || r.Width <= 0 || r.Height <= 0)
                    continue;
                list.Add(new PixelRect((int)Math.Floor(r.Left), (int)Math.Floor(r.Top), (int)Math.Ceiling(r.Right), (int)Math.Ceiling(r.Bottom)));
            }
            catch (Exception ex) when (ex is ElementNotAvailableException or System.Runtime.InteropServices.COMException or InvalidOperationException)
            {
                ok = false;
            }
        }

        rects = list.ToArray();
        return ok;
    }

    private static List<(IntPtr Hwnd, PixelRect Rect)> Taskbars()
    {
        var list = new List<(IntPtr, PixelRect)>();
        foreach (var cls in new[] { PrimaryTaskbarClass, SecondaryTaskbarClass })
        {
            var hwnd = IntPtr.Zero;
            while ((hwnd = FindWindowEx(IntPtr.Zero, hwnd, cls, null)) != IntPtr.Zero)
            {
                if (GetWindowRect(hwnd, out var r) && r.Right > r.Left && r.Bottom > r.Top)
                    list.Add((hwnd, new PixelRect(r.Left, r.Top, r.Right, r.Bottom)));
            }
        }

        return list;
    }

    /// <summary>Logs a failure once until a different one happens (the poll would repeat it every 2 s).</summary>
    private void NoteFailure(string message, Exception? ex)
    {
        var text = message + (ex is null ? "" : ": " + ex.GetType().Name + " " + ex.Message);
        if (text == _lastFailure)
            return;
        _lastFailure = text;
        _log.Warn(text);
    }
}
