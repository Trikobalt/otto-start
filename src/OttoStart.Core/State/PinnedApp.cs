namespace OttoStart.Core.State;

/// <summary>A pinned app tile in the top-level grid.</summary>
public sealed record PinnedApp(Guid Key, string AppId) : PinnedEntry(Key);
