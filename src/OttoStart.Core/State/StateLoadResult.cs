namespace OttoStart.Core.State;

/// <summary>
/// The loaded state (empty unless <see cref="Status"/> is Loaded or RecoveredFromTemp) and
/// where an unusable state.json was moved, if it was.
/// </summary>
public sealed record StateLoadResult(StartState State, StateLoadStatus Status, string? BackupPath = null);
