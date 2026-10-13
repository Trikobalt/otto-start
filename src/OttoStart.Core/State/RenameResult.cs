namespace OttoStart.Core.State;

/// <summary>The outcome of a rename (handoff README, "Rename popup").</summary>
public enum RenameResult
{
    /// <summary>The state changed (new name saved, or the custom name removed); save it.</summary>
    Changed,

    /// <summary>Nothing to do (same name, empty folder name, or no custom name to remove).</summary>
    Unchanged,

    /// <summary>Longer than <see cref="StartState.MaxNameLength"/> after trimming; nothing changed.</summary>
    TooLong,

    /// <summary>No pinned folder has that key; nothing changed.</summary>
    NotFound,

    /// <summary>
    /// The appId or the name is not valid UTF-16 (an unpaired surrogate), so it could not be saved
    /// losslessly; nothing changed.
    /// </summary>
    Invalid,
}
