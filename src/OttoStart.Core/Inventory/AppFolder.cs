namespace OttoStart.Core.Inventory;

/// <summary>A top-level Start Menu folder (merged across both roots). Never empty.</summary>
public sealed record AppFolder(string Name, IReadOnlyList<AppEntry> Apps);
