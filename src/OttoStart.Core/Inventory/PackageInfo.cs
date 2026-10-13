namespace OttoStart.Core.Inventory;

/// <summary>A main package installed for the current user.</summary>
public sealed record PackageInfo(string FamilyName, DateTimeOffset InstalledDate, string? InstallFolder);
