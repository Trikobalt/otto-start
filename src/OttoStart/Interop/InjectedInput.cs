using System.Runtime.InteropServices;

namespace OttoStart.Interop;

/// <summary>
/// Keyboard input Otto Start synthesizes (the strip's "Windows Start menu" button sends Ctrl+Esc). Every injected event
/// carries <see cref="Tag"/> in <c>dwExtraInfo</c>: the Start-button takeover hooks (round 3, R3) must ignore input with this
/// tag, or Otto Start would catch its own Ctrl+Esc and reopen itself instead of the real Start menu.
/// </summary>
internal static class InjectedInput
{
    /// <summary>Private marker in <c>dwExtraInfo</c> of everything Otto Start injects ("OTST").</summary>
    public const nuint Tag = 0x5453544F;

    private const uint InputKeyboard = 1;
    private const uint KeyEventFKeyUp = 0x0002;
    private const ushort VkControl = 0x11;
    private const ushort VkEscape = 0x1B;
    private const ushort VkMenu = 0x12;

    /// <summary>The hook-side check: whether an event's <c>dwExtraInfo</c> is ours.</summary>
    public static bool IsOurs(nuint extraInfo) => extraInfo == Tag;

    /// <summary>Ctrl down, Esc down, Esc up, Ctrl up: opens the real Windows Start menu. Returns whether all four events were sent.</summary>
    public static bool SendCtrlEsc()
    {
        var inputs = new[]
        {
            Key(VkControl, up: false), Key(VkEscape, up: false), Key(VkEscape, up: true), Key(VkControl, up: true),
        };
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;
    }

    /// <summary>
    /// Down and up of VK 0xE8 (unassigned): sent from the keyboard hook just before a lone Win key-up is passed on, so the
    /// shell sees Win down, dummy, Win up (a combination) and doesn't open its Start menu (Start-button takeover, lone
    /// Win). Returns whether both events were sent.
    /// </summary>
    public static bool SendDummyKey()
    {
        var inputs = new[] { Key(VkDummy, up: false), Key(VkDummy, up: true) };
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;
    }

    /// <summary>
    /// Alt down, VK 0xE8 down and up, Alt up: the last activation fallback (<c>PanelController.ForceForeground</c>). Input
    /// this process injects counts as its own last input, so a following SetForegroundWindow is allowed. The dummy between
    /// keeps the foreground app from reading a lone Alt tap (its menu bar). The caller makes sure no Win key is down
    /// (Win+Alt would be a shell shortcut). Returns whether all four events were sent.
    /// </summary>
    public static bool SendAltTap()
    {
        var inputs = new[]
        {
            Key(VkMenu, up: false), Key(VkDummy, up: false), Key(VkDummy, up: true), Key(VkMenu, up: true),
        };
        return SendInput((uint)inputs.Length, inputs, Marshal.SizeOf<Input>()) == inputs.Length;
    }

    /// <summary>The unassigned virtual key <see cref="SendDummyKey"/> sends.</summary>
    public const ushort VkDummy = 0xE8;

    private static Input Key(ushort vk, bool up) => new()
    {
        Type = InputKeyboard,
        Keyboard = new KeyboardInput { VirtualKey = vk, Flags = up ? KeyEventFKeyUp : 0, ExtraInfo = Tag },
    };

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, Input[] inputs, int size);

    // INPUT with the keyboard member of its union; the union is as large as MOUSEINPUT, which the padding covers.
    [StructLayout(LayoutKind.Sequential)]
    private struct Input
    {
        public uint Type;
        public KeyboardInput Keyboard;
        public long Padding;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct KeyboardInput
    {
        public ushort VirtualKey;
        public ushort ScanCode;
        public uint Flags;
        public uint Time;
        public nuint ExtraInfo;
    }
}
