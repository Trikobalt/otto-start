namespace OttoStart.Takeover;

/// <summary>
/// The keyboard half of the Start-button takeover (handoff §8, overrides #4): pure, called from the low-level keyboard
/// hook for every event. Never swallows a Win key event or a modifier; the only keys ever swallowed are the Esc down and
/// up of a Ctrl+Esc.
/// <list type="bullet">
/// <item><b>Lone Win:</b> a fresh LWin/RWin down passes. Any other key down or mouse button before the last Win key goes up
/// (Win+E, Win+X, Win+click, the other Win key, or Ctrl/Shift/Alt already held at the Win down) makes it a shortcut. The
/// last Win up passes and, if it was lone, asks for the dummy key and toggles. The hook injects the dummy before it passes
/// the Win up on, so the shell sees Win down, dummy, Win up: a combination, and doesn't open its Start menu (AutoHotkey's
/// menu-mask key works the same way).</item>
/// <item><b>Ctrl+Esc:</b> Esc down while Ctrl is down and neither Shift (Ctrl+Shift+Esc = Task Manager) nor Alt nor a Win
/// key is: swallowed and toggles; its repeats and its up are swallowed too. If that Esc up is missed (an elevated window
/// got it), a Ctrl up seen since marks the next Ctrl+Esc as a new press.</item>
/// <item>Input Otto Start injected itself (<see cref="Interop.InjectedInput.Tag"/>) passes untouched and changes nothing.</item>
/// <item>A missed Win up (the hook doesn't see input while an elevated window has focus) is recovered at the next Win down:
/// the key state says the key is up, so the down is a fresh press, not a repeat.</item>
/// <item>While another computer has the Windows keys (Remote Desktop in full screen), a fresh Win down and an Esc down
/// pass untouched and start nothing: that press is the remote's.</item>
/// </list>
/// Not thread-safe: the hook thread only.
/// </summary>
public sealed class StartKeyFilter
{
    public const int VkLWin = 0x5B;
    public const int VkRWin = 0x5C;
    public const int VkShift = 0x10;
    public const int VkControl = 0x11;
    public const int VkMenu = 0x12;
    public const int VkEscape = 0x1B;
    public const int VkLControl = 0xA2;
    public const int VkRControl = 0xA3;

    private readonly IKeyState _keys;
    private readonly Func<bool> _remoteHasKeys;
    private bool _leftHeld;
    private bool _rightHeld;
    private bool _combination;
    private bool _escSwallowed;
    private bool _ctrlUpSinceEsc;

    /// <param name="remoteHasKeys">Does another computer get the Windows keys right now? Asked only at a fresh Win down
    /// and an Esc down. Default: never.</param>
    public StartKeyFilter(IKeyState keys, Func<bool>? remoteHasKeys = null)
    {
        _keys = keys;
        _remoteHasKeys = remoteHasKeys ?? (() => false);
    }

    /// <summary>A Win key is down (as far as the hook has seen).</summary>
    public bool IsWinHeld => _leftHeld || _rightHeld;

    /// <param name="virtualKey">The event's virtual-key code.</param>
    /// <param name="up">Key-up (LLKHF_UP) rather than key-down.</param>
    /// <param name="ours">The event carries Otto Start's injection tag.</param>
    public HookDecision OnKey(int virtualKey, bool up, bool ours)
    {
        if (ours)
            return HookDecision.Pass;
        return virtualKey switch
        {
            VkLWin or VkRWin => up ? OnWinUp(virtualKey) : OnWinDown(virtualKey),
            VkEscape => up ? OnEscUp() : OnEscDown(),
            _ => OnOtherKey(virtualKey, up),
        };
    }

    private HookDecision OnWinDown(int vk)
    {
        var held = IsHeld(vk);
        if (held && _keys.IsDown(vk))
            return HookDecision.Pass; // auto-repeat

        if (held)
        {
            // Its up was missed: this is a new press.
            _leftHeld = _rightHeld = false;
        }

        if (IsWinHeld)
        {
            // The other Win key while one is down: not a lone press.
            _combination = true;
            SetHeld(vk, true);
            return HookDecision.Pass;
        }

        if (_remoteHasKeys())
            return HookDecision.Pass; // not held: its up passes too

        SetHeld(vk, true);
        _combination = _keys.IsDown(VkControl) || _keys.IsDown(VkShift) || _keys.IsDown(VkMenu);
        return HookDecision.Pass;
    }

    private HookDecision OnWinUp(int vk)
    {
        if (!IsHeld(vk))
            return HookDecision.Pass; // its down came before the hook (or was missed)
        SetHeld(vk, false);
        if (IsWinHeld)
            return HookDecision.Pass;
        var lone = !_combination;
        _combination = false;
        return lone ? new HookDecision(false, InjectDummy: true, Toggle: TakeoverTrigger.LoneWin) : HookDecision.Pass;
    }

    /// <summary>A mouse button down or wheel (never swallowed here): with a Win key held, Win+click is not a lone press.</summary>
    public void OnMouseDown()
    {
        if (IsWinHeld)
            _combination = true;
    }

    private HookDecision OnEscDown()
    {
        if (IsWinHeld)
        {
            _combination = true;
            return HookDecision.Pass;
        }

        var ctrlEsc = _keys.IsDown(VkControl) && !_keys.IsDown(VkShift) && !_keys.IsDown(VkMenu);
        if (_escSwallowed && _ctrlUpSinceEsc)
        {
            // Ctrl went up since the swallowed Esc, so this is a new press whose earlier Esc up was missed.
            _escSwallowed = false;
        }

        if (_escSwallowed)
        {
            // A repeat of the swallowed Esc. Its state never went down, so the key state can't tell a repeat from a new
            // press after a missed up; Ctrl decides.
            if (ctrlEsc)
                return HookDecision.SwallowOnly;
            _escSwallowed = false;
            return HookDecision.Pass;
        }

        if (!ctrlEsc || _remoteHasKeys())
            return HookDecision.Pass;
        _escSwallowed = true;
        _ctrlUpSinceEsc = false;
        return new HookDecision(true, Toggle: TakeoverTrigger.CtrlEsc);
    }

    private HookDecision OnEscUp()
    {
        if (!_escSwallowed)
            return HookDecision.Pass;
        _escSwallowed = false;
        return HookDecision.SwallowOnly;
    }

    private HookDecision OnOtherKey(int vk, bool up)
    {
        if (!up && IsWinHeld)
            _combination = true;
        if (up && _escSwallowed && vk is VkControl or VkLControl or VkRControl)
            _ctrlUpSinceEsc = true;
        return HookDecision.Pass;
    }

    private bool IsHeld(int vk) => vk == VkLWin ? _leftHeld : _rightHeld;

    private void SetHeld(int vk, bool held)
    {
        if (vk == VkLWin)
            _leftHeld = held;
        else
            _rightHeld = held;
    }
}
