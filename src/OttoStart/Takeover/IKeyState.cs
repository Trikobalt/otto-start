namespace OttoStart.Takeover;

/// <summary>
/// The asynchronous key state (<c>GetAsyncKeyState</c>). In a low-level keyboard hook it does not yet include the event
/// being processed: a key that reads as down while its key-down arrives is auto-repeating.
/// </summary>
public interface IKeyState
{
    bool IsDown(int virtualKey);
}
