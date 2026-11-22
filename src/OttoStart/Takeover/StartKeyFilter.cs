namespace OttoStart.Takeover;

/// <summary>
/// The keyboard half of the Start-button takeover (handoff §8, overrides #4): pure, called from the low-level keyboard
/// hook for every event. Never swallows a Win key event or a modifier; the only keys ever swallowed are the Esc down and
/// up of a Ctrl+Esc.
/// <list type="bullet">
/// <item><b>Lone Win:</b> a fresh LWin/RWin down passes and asks for the dummy key (the shell then sees a combination and
/// doesn't open its Start menu). Any other key down before the last Win key goes up (Win+E, Win+X, the other Win key, or
/// Ctrl/Shift/Alt already held at the Win down) makes it a shortcut. The last Win up passes and toggles if it was not.</item>
/// <item><b>Ctrl+Esc:</b> Esc down while Ctrl is down and neither Shift (Ctrl+Shift+Esc = Task Manager) nor Alt nor a Win
/// key is: swallowed and toggles; its repeats and its up are swallowed too.</item>
/// <item>Input Otto Start injected itself (<see cref="Interop.InjectedInput.Tag"/>) passes untouched and changes nothing.</item>
/// <item>A missed Win up (the hook doesn't see input while an elevated window has focus) is recovered at the next Win down:
/// the key state says the key is up, so the down is a fresh press, not a repeat.</item>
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

    private readonly IKeyState _keys;
    private bool _leftHeld;
    private bool _rightHeld;
    private bool _combination;
    private bool _escSwallowed;

    public StartKeyFilter(IKeyState keys) => _keys = keys;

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
            _ => OnOtherKey(up),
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

        SetHeld(vk, true);
        _combination = _keys.IsDown(VkControl) || _keys.IsDown(VkShift) || _keys.IsDown(VkMenu);
        return new HookDecision(false, InjectDummy: true);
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
        return lone ? new HookDecision(false, Toggle: TakeoverTrigger.LoneWin) : HookDecision.Pass;
    }

    private HookDecision OnEscDown()
    {
        if (IsWinHeld)
        {
            _combination = true;
            return HookDecision.Pass;
        }

        var ctrlEsc = _keys.IsDown(VkControl) && !_keys.IsDown(VkShift) && !_keys.IsDown(VkMenu);
        if (_escSwallowed)
        {
            // A repeat of the swallowed Esc. Its state never went down, so the key state can't tell a repeat from a new
            // press after a missed up; Ctrl decides.
            if (ctrlEsc)
                return HookDecision.SwallowOnly;
            _escSwallowed = false;
            return HookDecision.Pass;
        }

        if (!ctrlEsc)
            return HookDecision.Pass;
        _escSwallowed = true;
        return new HookDecision(true, Toggle: TakeoverTrigger.CtrlEsc);
    }

    private HookDecision OnEscUp()
    {
        if (!_escSwallowed)
            return HookDecision.Pass;
        _escSwallowed = false;
        return HookDecision.SwallowOnly;
    }

    private HookDecision OnOtherKey(bool up)
    {
        if (!up && IsWinHeld)
            _combination = true;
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
