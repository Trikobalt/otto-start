using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.Core.Tests.State;

/// <summary>Builders for pinned layouts, apps, and inventories.</summary>
public static class StateTestData
{
    public static readonly DateTimeOffset LongAgo = new(2020, 1, 1, 0, 0, 0, TimeSpan.Zero);

    public static PinnedApp A(string appId) => new(Guid.NewGuid(), appId);

    public static PinnedFolder F(params string[] items) => new(Guid.NewGuid(), PinnedFolder.DefaultName, items);

    public static PinnedFolder NamedFolder(string name, params string[] items) => new(Guid.NewGuid(), name, items);

    public static StartState WithPinned(params PinnedEntry[] entries) => new(entries);

    public static AppEntry App(string appId, string? name = null, DateTimeOffset? installed = null) => new()
    {
        AppId = appId,
        Name = name ?? appId,
        InstallDate = installed ?? LongAgo,
    };

    public static AppInventory Scan(params string[] appIds) => new(appIds.Select(id => App(id)), isComplete: true);

    public static AppInventory Incomplete(params string[] appIds) => new(appIds.Select(id => App(id)), isComplete: false);

    /// <summary>The pinned grid as text: apps by appId, folders as "Name[a,b]".</summary>
    public static string Layout(IEnumerable<PinnedEntry> pinned) => string.Join(" ", pinned.Select(e => e switch
    {
        PinnedApp app => app.AppId,
        PinnedFolder folder => $"{folder.Name}[{string.Join(",", folder.Items)}]",
        _ => "?",
    }));

    public static string Layout(StartState state) => Layout(state.Pinned);
}
