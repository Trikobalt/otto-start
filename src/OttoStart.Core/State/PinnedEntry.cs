namespace OttoStart.Core.State;

/// <summary>
/// One top-level tile in the pinned grid: a <see cref="PinnedApp"/> or a <see cref="PinnedFolder"/>.
/// <see cref="Key"/> is a GUID saved in state.json, so it is stable across sessions and the UI can
/// refer to an entry (open folder, drag source, drop target) by it. Entries are immutable; the
/// operations on <see cref="StartState"/> replace them.
/// </summary>
public abstract record PinnedEntry(Guid Key);
