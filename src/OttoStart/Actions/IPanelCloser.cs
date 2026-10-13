namespace OttoStart.Actions;

/// <summary>The part of the panel that actions need: closing it after an action (<c>Panel.PanelController</c>).</summary>
public interface IPanelCloser
{
    /// <summary>Counts the opens, so a slow action never closes a later open.</summary>
    int OpenCount { get; }

    /// <summary>Closes the panel (if open) after an action; <paramref name="reason"/> is logged.</summary>
    void CloseAfterAction(string reason);
}
