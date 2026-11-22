namespace OttoStart.Takeover;

/// <summary>
/// What a hook callback does with one input event: pass it on or swallow it, and optionally inject the dummy key
/// (<see cref="StartKeyFilter"/>) and/or toggle the menu.
/// </summary>
public readonly record struct HookDecision(bool Swallow, bool InjectDummy = false, TakeoverTrigger? Toggle = null)
{
    public static HookDecision Pass { get; } = new(false);

    public static HookDecision SwallowOnly { get; } = new(true);
}
