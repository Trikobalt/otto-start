namespace OttoStart.Core.State;

/// <summary>How <see cref="StateStore.Load"/> went.</summary>
public enum StateLoadStatus
{
    /// <summary>state.json was read.</summary>
    Loaded,

    /// <summary>No state.json (first run): empty state.</summary>
    Missing,

    /// <summary>
    /// No state.json, but the temp file of an interrupted save parsed; the state came from it and it
    /// was moved into place.
    /// </summary>
    RecoveredFromTemp,

    /// <summary>
    /// state.json was not a valid state file. It was moved aside (see
    /// <see cref="StateLoadResult.BackupPath"/>); empty state.
    /// </summary>
    Corrupt,

    /// <summary>state.json was written by a newer version of Otto Start. It was moved aside; empty state.</summary>
    NewerVersion,

    /// <summary>
    /// state.json exists but could not be read (after retries), or a corrupt or newer file could not
    /// be moved aside. Empty state, and <see cref="StateStore.Save"/> is disabled until a later
    /// <see cref="StateStore.Load"/> succeeds, so that the file is never overwritten unseen.
    /// </summary>
    Unreadable,
}
