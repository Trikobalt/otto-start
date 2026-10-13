using OttoStart.Core.Inventory;

namespace OttoStart.Host;

/// <summary>
/// How a new inventory differs from the previous one, for the icon cache: apps that appeared, apps
/// that are gone, and apps whose icon may have changed (any field other than the name and folder,
/// e.g. a re-created shortcut has a new creation time, an updated package a new install date).
/// </summary>
public sealed record InventoryDiff(IReadOnlyList<AppEntry> Added, IReadOnlyList<string> Removed, IReadOnlyList<AppEntry> Changed)
{
    public bool IsEmpty => Added.Count == 0 && Removed.Count == 0 && Changed.Count == 0;

    public static InventoryDiff Compute(AppInventory before, AppInventory after)
    {
        var added = new List<AppEntry>();
        var changed = new List<AppEntry>();
        foreach (var app in after.Apps)
        {
            if (before.Find(app.AppId) is not { } old)
                added.Add(app);
            else if (IconKey(old) != IconKey(app))
                changed.Add(app);
        }

        var removed = before.Apps.Where(a => !after.Contains(a.AppId)).Select(a => a.AppId).ToList();
        return new InventoryDiff(added, removed, changed);
    }

    private static AppEntry IconKey(AppEntry app) => app with { Name = "", FolderName = null };
}
