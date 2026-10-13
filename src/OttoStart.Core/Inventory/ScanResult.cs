namespace OttoStart.Core.Inventory;

/// <summary>
/// Items read from a source, and whether the read finished. When <see cref="IsComplete"/> is false,
/// <see cref="Items"/> holds only what was read before the failure, so an item missing from it may
/// still be installed: callers must not treat it as uninstalled.
/// </summary>
public sealed record ScanResult<T>(IReadOnlyList<T> Items, bool IsComplete);
