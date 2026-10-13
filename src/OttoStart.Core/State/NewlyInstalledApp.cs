using OttoStart.Core.Inventory;

namespace OttoStart.Core.State;

/// <summary>An app in the Newly installed section, with its date line ("Installed today", ...).</summary>
public sealed record NewlyInstalledApp(AppEntry App, DateTimeOffset FirstSeen, int DaysAgo, string DateText);
