using OttoStart.Interop;
using OttoStart.Takeover;
using static OttoStart.Takeover.StartKeyFilter;

namespace OttoStart.Tests.Takeover;

/// <summary>
/// The keyboard decisions of the Start-button takeover. Pure: no hook is installed and nothing is injected. The fake key
/// state behaves like GetAsyncKeyState inside a low-level hook: a key's own event is not yet included.
/// </summary>
public class StartKeyFilterTests
{
    private const int VkE = 0x45;
    private const int VkX = 0x58;

    private readonly FakeKeys _keys = new();
    private readonly StartKeyFilter _filter;
    private bool _remote;

    public StartKeyFilterTests() => _filter = new StartKeyFilter(_keys, () => _remote);

    [Fact]
    public void RemoteDesktopFullScreen_WinAndCtrlEscAreTheRemotes()
    {
        _remote = true;
        Assert.Equal(HookDecision.Pass, Down(VkLWin));
        Assert.Equal(HookDecision.Pass, Up(VkLWin));
        Assert.False(_filter.IsWinHeld);

        _keys.Press(VkControl);
        Assert.Equal(HookDecision.Pass, Down(VkEscape));
        Assert.Equal(HookDecision.Pass, Up(VkEscape));
        _keys.Release(VkControl);

        // Back on this computer: a lone Win toggles again.
        _remote = false;
        Down(VkLWin);
        Assert.Equal(TakeoverTrigger.LoneWin, Up(VkLWin).Toggle);
    }

    [Fact]
    public void WinPressedHere_ThenRemoteTakesFocus_StillFinishesHere()
    {
        // The press started on this computer; where its up lands doesn't change whose press it was.
        Down(VkLWin);
        _remote = true;
        Assert.Equal(TakeoverTrigger.LoneWin, Up(VkLWin).Toggle);
    }

    [Theory]
    [InlineData(VkLWin)]
    [InlineData(VkRWin)]
    public void LoneWin_InjectsDummyAndTogglesOnUp_NeverSwallows(int win)
    {
        // The dummy goes with the up, injected before the up is passed on: the shell sees Win down, dummy, Win up.
        Assert.Equal(HookDecision.Pass, Down(win));

        var up = Up(win);
        Assert.False(up.Swallow);
        Assert.True(up.InjectDummy);
        Assert.Equal(TakeoverTrigger.LoneWin, up.Toggle);
        Assert.False(_filter.IsWinHeld);
    }

    [Theory]
    [InlineData(VkE)]
    [InlineData(VkX)]
    public void WinShortcut_DoesNotToggle_AndPassesEverything(int key)
    {
        Assert.Equal(HookDecision.Pass, Down(VkLWin));
        Assert.Equal(HookDecision.Pass, Down(key));
        Assert.Equal(HookDecision.Pass, Up(key));
        Assert.Equal(HookDecision.Pass, Up(VkLWin));

        // The next lone press toggles again.
        Down(VkLWin);
        Assert.Equal(TakeoverTrigger.LoneWin, Up(VkLWin).Toggle);
    }

    [Fact]
    public void WinHeld_ThenOtherKeyLater_IsAShortcut_EvenWithRepeats()
    {
        Assert.Equal(HookDecision.Pass, Down(VkLWin));
        // Auto-repeat while held: the key state already says down; no dummy, no toggle.
        for (var i = 0; i < 5; i++)
            Assert.Equal(HookDecision.Pass, Down(VkLWin));
        Down(VkE);
        Up(VkE);
        Assert.Equal(HookDecision.Pass, Up(VkLWin));
    }

    [Fact]
    public void WinAutoRepeat_ThenUp_StillTogglesOnce()
    {
        Down(VkLWin);
        Assert.Equal(HookDecision.Pass, Down(VkLWin));
        Assert.Equal(HookDecision.Pass, Down(VkLWin));
        Assert.Equal(TakeoverTrigger.LoneWin, Up(VkLWin).Toggle);
    }

    [Fact]
    public void KeyUpOfAKeyHeldBeforeWin_DoesNotMakeAShortcut()
    {
        Down(VkLWin);
        Assert.Equal(HookDecision.Pass, Up(VkE)); // E was released after Win went down: not a new key
        Assert.Equal(TakeoverTrigger.LoneWin, Up(VkLWin).Toggle);
    }

    [Fact]
    public void BothWinKeys_AreNotALonePress()
    {
        Assert.Equal(HookDecision.Pass, Down(VkLWin));
        Assert.False(Down(VkRWin).Swallow);
        Assert.Equal(HookDecision.Pass, Up(VkLWin));
        Assert.Equal(HookDecision.Pass, Up(VkRWin));
        Assert.False(_filter.IsWinHeld);

        Down(VkRWin);
        Assert.Equal(TakeoverTrigger.LoneWin, Up(VkRWin).Toggle);
    }

    [Theory]
    [InlineData(VkControl)]
    [InlineData(VkShift)]
    [InlineData(VkMenu)]
    public void ModifierHeldBeforeWin_IsAShortcut(int modifier)
    {
        Down(modifier);
        Assert.Equal(HookDecision.Pass, Down(VkLWin));
        Assert.Equal(HookDecision.Pass, Up(VkLWin));
        Assert.Equal(HookDecision.Pass, Up(modifier));
    }

    [Fact]
    public void InjectedTaggedInput_IsIgnored_AndDoesNotBreakALonePress()
    {
        Down(VkLWin);
        // Our own dummy key (and the strip's tagged Ctrl+Esc) arrive tagged: no effect on the state.
        Assert.Equal(HookDecision.Pass, _filter.OnKey(InjectedInput.VkDummy, up: false, ours: true));
        Assert.Equal(HookDecision.Pass, _filter.OnKey(InjectedInput.VkDummy, up: true, ours: true));
        Assert.Equal(TakeoverTrigger.LoneWin, Up(VkLWin).Toggle);

        // A tagged Win press is not ours to take.
        Assert.Equal(HookDecision.Pass, _filter.OnKey(VkLWin, up: false, ours: true));
        Assert.Equal(HookDecision.Pass, _filter.OnKey(VkLWin, up: true, ours: true));
    }

    [Fact]
    public void TaggedCtrlEsc_PassesThrough()
    {
        _keys.Press(VkControl); // as the injected Ctrl down would set it
        Assert.Equal(HookDecision.Pass, _filter.OnKey(VkEscape, up: false, ours: true));
        Assert.Equal(HookDecision.Pass, _filter.OnKey(VkEscape, up: true, ours: true));
    }

    [Fact]
    public void WinUpWithoutSeenDown_Passes()
    {
        Assert.Equal(HookDecision.Pass, Up(VkLWin));
        Assert.Equal(HookDecision.Pass, Up(VkRWin));
    }

    [Fact]
    public void MissedWinUp_NextPressIsFresh()
    {
        Down(VkLWin);
        _keys.Release(VkLWin); // the up went to an elevated window; the hook never saw it
        Assert.Equal(HookDecision.Pass, Down(VkLWin));
        var up = Up(VkLWin);
        Assert.True(up.InjectDummy);
        Assert.Equal(TakeoverTrigger.LoneWin, up.Toggle);
    }

    [Fact]
    public void CtrlEsc_SwallowsEscDownAndUp_AndTogglesOnce_CtrlPasses()
    {
        Assert.Equal(HookDecision.Pass, Down(VkControl));
        var esc = Down(VkEscape);
        Assert.True(esc.Swallow);
        Assert.Equal(TakeoverTrigger.CtrlEsc, esc.Toggle);

        // Esc auto-repeat: swallowed, no second toggle.
        Assert.Equal(HookDecision.SwallowOnly, Down(VkEscape, record: false));
        Assert.Equal(HookDecision.SwallowOnly, Up(VkEscape));
        Assert.Equal(HookDecision.Pass, Up(VkControl));

        // Esc alone afterwards is untouched.
        Assert.Equal(HookDecision.Pass, Down(VkEscape));
        Assert.Equal(HookDecision.Pass, Up(VkEscape));
    }

    [Fact]
    public void CtrlEsc_CtrlReleasedFirst_EscUpStillSwallowed()
    {
        Down(VkControl);
        Assert.True(Down(VkEscape, record: false).Swallow);
        Assert.Equal(HookDecision.Pass, Up(VkControl));
        Assert.Equal(HookDecision.SwallowOnly, Up(VkEscape));
    }

    [Theory]
    [InlineData(VkShift)]
    [InlineData(VkMenu)]
    public void CtrlShiftEsc_AndCtrlAltEsc_AreNotTaken(int extra)
    {
        Down(VkControl);
        Down(extra);
        Assert.Equal(HookDecision.Pass, Down(VkEscape));
        Assert.Equal(HookDecision.Pass, Up(VkEscape));
    }

    [Fact]
    public void Esc_WithoutCtrl_Passes()
    {
        Assert.Equal(HookDecision.Pass, Down(VkEscape));
        Assert.Equal(HookDecision.Pass, Up(VkEscape));
    }

    [Fact]
    public void CtrlEscWhileWinHeld_PassesAndMakesAShortcut()
    {
        Down(VkLWin);
        Down(VkControl);
        Assert.Equal(HookDecision.Pass, Down(VkEscape));
        Assert.Equal(HookDecision.Pass, Up(VkEscape));
        Up(VkControl);
        Assert.Null(Up(VkLWin).Toggle);
    }

    [Fact]
    public void MissedEscUp_EscWithoutCtrlPassesAndClears()
    {
        Down(VkControl);
        Assert.True(Down(VkEscape, record: false).Swallow);
        Up(VkControl); // the Esc up was never seen
        Assert.Equal(HookDecision.Pass, Down(VkEscape));
        Assert.Equal(HookDecision.Pass, Up(VkEscape));

        Down(VkControl);
        Assert.Equal(TakeoverTrigger.CtrlEsc, Down(VkEscape, record: false).Toggle);
    }

    [Theory]
    [InlineData(VkControl)]
    [InlineData(VkLControl)]
    [InlineData(VkRControl)]
    public void MissedEscUp_CtrlReleasedSince_NextCtrlEscTogglesAgain(int ctrl)
    {
        Down(VkControl);
        Assert.Equal(TakeoverTrigger.CtrlEsc, Down(VkEscape, record: false).Toggle);
        // The Esc up went to an elevated window; the hook only sees Ctrl go up (as LCONTROL/RCONTROL in a real hook).
        _filter.OnKey(ctrl, up: true, ours: false);
        _keys.Release(VkControl);

        Down(VkControl);
        var again = Down(VkEscape, record: false);
        Assert.True(again.Swallow);
        Assert.Equal(TakeoverTrigger.CtrlEsc, again.Toggle);
        Assert.Equal(HookDecision.SwallowOnly, Down(VkEscape, record: false)); // its repeat
        Assert.Equal(HookDecision.SwallowOnly, Up(VkEscape));
    }

    [Fact]
    public void WinClick_IsAShortcut_MouseWithoutWinChangesNothing()
    {
        _filter.OnMouseDown();
        Down(VkLWin);
        _filter.OnMouseDown();
        var up = Up(VkLWin);
        Assert.Equal(HookDecision.Pass, up);

        // A click before the press doesn't carry over.
        _filter.OnMouseDown();
        Down(VkLWin);
        Assert.Equal(TakeoverTrigger.LoneWin, Up(VkLWin).Toggle);
    }

    [Fact]
    public void NoKeyUpIsEverSwallowedExceptTheSwallowedEsc()
    {
        int[] keys = [VkLWin, VkRWin, VkControl, VkShift, VkMenu, VkE, VkX, 0x41, 0x20, 0x09];
        foreach (var first in keys)
        {
            foreach (var second in keys)
            {
                var filter = new StartKeyFilter(new FakeKeys());
                filter.OnKey(first, up: false, ours: false);
                filter.OnKey(second, up: false, ours: false);
                Assert.False(filter.OnKey(second, up: true, ours: false).Swallow);
                Assert.False(filter.OnKey(first, up: true, ours: false).Swallow);
            }
        }
    }

    /// <summary>A key event as the hook sees it, then the key state updated (as Windows does after the hook chain).</summary>
    private HookDecision Down(int vk, bool record = true)
    {
        var decision = _filter.OnKey(vk, up: false, ours: false);
        if (record && !decision.Swallow)
            _keys.Press(vk);
        return decision;
    }

    private HookDecision Up(int vk)
    {
        var decision = _filter.OnKey(vk, up: true, ours: false);
        _keys.Release(vk);
        return decision;
    }

    private sealed class FakeKeys : IKeyState
    {
        private readonly HashSet<int> _down = [];

        public bool IsDown(int virtualKey) => _down.Contains(virtualKey);

        public void Press(int vk) => _down.Add(vk);

        public void Release(int vk) => _down.Remove(vk);
    }
}
