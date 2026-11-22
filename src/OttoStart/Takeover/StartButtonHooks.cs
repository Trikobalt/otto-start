using System.Runtime.InteropServices;
using OttoStart.Host;
using OttoStart.Interop;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Takeover;

/// <summary>
/// The low-level keyboard and mouse hooks of the Start-button takeover, on a dedicated thread with its own message loop
/// (overrides #5), so a busy UI thread never delays system-wide input. The callbacks stay tiny: they run the pure
/// filters (<see cref="StartKeyFilter"/>, <see cref="StartClickFilter"/>), read the locator's cached
/// <see cref="StartButtonMap"/>, inject the tagged dummy key, and report toggles through a callback that only posts.
/// Anything unexpected in a callback passes the event on. A hidden top-level window on the same thread receives
/// TaskbarCreated, WM_DISPLAYCHANGE, WM_SETTINGCHANGE and WM_DPICHANGED and asks the locator for a full refresh.
/// <para>Known limitation (handoff §8): low-level hooks don't see input while an elevated window has the focus (Otto
/// Start runs without elevation or uiAccess); Windows' own Start menu then opens as usual.</para>
/// </summary>
internal sealed class StartButtonHooks : IStartButtonHooks
{
    private const string WindowClass = "OttoStart.Takeover";
    private const int MaxLoggedFailures = 5;

    private readonly Action<TakeoverTrigger, (int X, int Y)?> _toggle;
    private readonly Logger _log;
    private readonly StartButtonLocator _locator;
    private readonly StartKeyFilter _keys = new(new AsyncKeyState());
    private readonly StartClickFilter _clicks = new();
    private readonly LowLevelHookProc _keyboardProc;
    private readonly LowLevelHookProc _mouseProc;
    private readonly WndProc _windowProc;
    private readonly ManualResetEventSlim _ready = new(false);
    private Thread? _thread;
    private uint _threadId;
    private bool _installed;
    private int _taskbarCreated;
    private int _failures;
    private bool _disposed;

    private StartButtonHooks(Action<TakeoverTrigger, (int X, int Y)?> toggle, Logger log)
    {
        _toggle = toggle;
        _log = log;
        _locator = new StartButtonLocator(log);
        _keyboardProc = OnKeyboard;
        _mouseProc = OnMouse;
        _windowProc = OnWindowMessage;
    }

    /// <summary>Starts the hook thread and installs both hooks; null (logged) if that fails.</summary>
    /// <param name="toggle">Called on the hook thread for every toggle; must only post.</param>
    public static StartButtonHooks? TryInstall(Action<TakeoverTrigger, (int X, int Y)?> toggle, Logger log)
    {
        var hooks = new StartButtonHooks(toggle, log);
        if (hooks.Start())
            return hooks;
        hooks._locator.Dispose();
        return null;
    }

    public void Dispose()
    {
        if (_disposed)
            return;
        _disposed = true;
        if (_thread is { IsAlive: true } thread)
        {
            if (!PostThreadMessage(_threadId, WmQuit, IntPtr.Zero, IntPtr.Zero))
                _log.Warn($"Start-button takeover: could not stop the hook thread (error {Marshal.GetLastWin32Error()})");
            else if (!thread.Join(TimeSpan.FromSeconds(2)))
                _log.Warn("Start-button takeover: the hook thread did not stop within 2 s");
        }

        _locator.Dispose();
        _ready.Dispose();
    }

    private bool Start()
    {
        _thread = new Thread(Run) { IsBackground = true, Name = "OttoStart input hooks", Priority = ThreadPriority.Highest };
        _thread.Start();
        if (!_ready.Wait(TimeSpan.FromSeconds(5)))
        {
            _log.Error("Start-button takeover: the hook thread did not start within 5 s");
            return false;
        }

        if (!_installed)
            return false;
        _locator.Start();
        return true;
    }

    private void Run()
    {
        _threadId = GetCurrentThreadId();
        var module = GetModuleHandle(null);
        var window = CreateMessageWindow(module);
        var keyboard = SetWindowsHookEx(WhKeyboardLl, _keyboardProc, module, 0);
        var keyboardError = Marshal.GetLastWin32Error();
        var mouse = SetWindowsHookEx(WhMouseLl, _mouseProc, module, 0);
        var mouseError = Marshal.GetLastWin32Error();
        try
        {
            if (keyboard == IntPtr.Zero || mouse == IntPtr.Zero)
            {
                _log.Error("Start-button takeover: SetWindowsHookEx failed (" +
                           $"keyboard {(keyboard == IntPtr.Zero ? $"error {keyboardError}" : "ok")}, " +
                           $"mouse {(mouse == IntPtr.Zero ? $"error {mouseError}" : "ok")})");
                _ready.Set();
                return;
            }

            _installed = true;
            _ready.Set();
            while (GetMessage(out var msg, IntPtr.Zero, 0, 0) > 0)
                DispatchMessage(ref msg);
        }
        catch (Exception ex)
        {
            _log.Error("Start-button takeover: hook thread failed", ex);
            _ready.Set();
        }
        finally
        {
            if (keyboard != IntPtr.Zero && !UnhookWindowsHookEx(keyboard))
                _log.Warn($"Start-button takeover: keyboard hook removal failed (error {Marshal.GetLastWin32Error()})");
            if (mouse != IntPtr.Zero && !UnhookWindowsHookEx(mouse))
                _log.Warn($"Start-button takeover: mouse hook removal failed (error {Marshal.GetLastWin32Error()})");
            if (window != IntPtr.Zero)
                DestroyWindow(window);
            UnregisterClass(WindowClass, module);
        }
    }

    /// <summary>A hidden top-level window (top-level, so broadcasts reach it); zero if it can't be created (logged; not fatal).</summary>
    private IntPtr CreateMessageWindow(IntPtr module)
    {
        _taskbarCreated = RegisterWindowMessage("TaskbarCreated");
        var wc = new WndClassEx
        {
            CbSize = (uint)Marshal.SizeOf<WndClassEx>(),
            LpfnWndProc = Marshal.GetFunctionPointerForDelegate(_windowProc),
            HInstance = module,
            LpszClassName = WindowClass,
        };
        RegisterClassEx(ref wc);
        var hwnd = CreateWindowEx(WsExToolWindow, WindowClass, "Otto Start takeover", WsPopup, 0, 0, 0, 0,
            IntPtr.Zero, IntPtr.Zero, module, IntPtr.Zero);
        if (hwnd == IntPtr.Zero)
            _log.Warn($"Start-button takeover: no window for taskbar notifications (error {Marshal.GetLastWin32Error()}); the 2 s poll still refreshes");
        return hwnd;
    }

    private IntPtr OnWindowMessage(IntPtr hwnd, int msg, IntPtr wParam, IntPtr lParam)
    {
        if (msg is WmDisplayChange or WmSettingChange or WmDpiChanged || (msg == _taskbarCreated && msg != 0))
            _locator.RequestRefresh(full: true);
        return DefWindowProc(hwnd, msg, wParam, lParam);
    }

    private IntPtr OnKeyboard(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                var key = Marshal.PtrToStructure<KbdLlHookStruct>(lParam);
                var decision = _keys.OnKey((int)key.VkCode, (key.Flags & LlkhfUp) != 0, InjectedInput.IsOurs(key.ExtraInfo));
                if (decision.InjectDummy && !InjectedInput.SendDummyKey())
                    NoteFailure($"dummy key could not be sent (error {Marshal.GetLastWin32Error()}); Windows' Start menu may open too");
                if (decision.Toggle is { } trigger)
                    _toggle(trigger, null);
                if (decision.Swallow)
                    return 1;
            }
            catch (Exception ex)
            {
                NoteFailure("keyboard hook: " + ex);
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    private IntPtr OnMouse(int code, IntPtr wParam, IntPtr lParam)
    {
        if (code >= 0)
        {
            try
            {
                var message = (int)wParam;
                if (message is WmLButtonDown or WmLButtonUp or WmMouseMove)
                {
                    var mouse = Marshal.PtrToStructure<MsLlHookStruct>(lParam);
                    var ours = InjectedInput.IsOurs(mouse.ExtraInfo);
                    switch (message)
                    {
                        case WmMouseMove:
                            if (_clicks.OnMove(mouse.Pt.X, mouse.Pt.Y, _locator.Map))
                                _locator.RequestRefresh(full: false);
                            break;
                        case WmLButtonDown:
                            var down = _clicks.OnLeftDown(mouse.Pt.X, mouse.Pt.Y, ours, _locator.Map);
                            if (down.Toggle is { } trigger)
                                _toggle(trigger, (mouse.Pt.X, mouse.Pt.Y));
                            if (down.Swallow)
                                return 1;
                            break;
                        case WmLButtonUp:
                            if (_clicks.OnLeftUp(ours).Swallow)
                                return 1;
                            break;
                    }
                }
            }
            catch (Exception ex)
            {
                NoteFailure("mouse hook: " + ex);
            }
        }

        return CallNextHookEx(IntPtr.Zero, code, wParam, lParam);
    }

    /// <summary>Hook thread: the log write happens on the thread pool (file I/O never runs in a hook callback); the first few only.</summary>
    private void NoteFailure(string message)
    {
        if (Interlocked.Increment(ref _failures) > MaxLoggedFailures)
            return;
        ThreadPool.QueueUserWorkItem(_ => _log.Warn("Start-button takeover: " + message));
    }

    private sealed class AsyncKeyState : IKeyState
    {
        public bool IsDown(int virtualKey) => (GetAsyncKeyState(virtualKey) & 0x8000) != 0;
    }
}
