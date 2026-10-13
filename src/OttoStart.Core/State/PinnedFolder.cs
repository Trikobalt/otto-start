namespace OttoStart.Core.State;

/// <summary>
/// A pinned folder: a name and its ordered appIds. Folders hold apps only, never folders. In
/// <see cref="StartState.Pinned"/> a folder always has at least 2 apps (folder cleanup).
/// </summary>
public sealed record PinnedFolder(Guid Key, string Name, IReadOnlyList<string> Items) : PinnedEntry(Key)
{
    /// <summary>The name of a folder made by dropping an app onto another app.</summary>
    public const string DefaultName = "Folder";
}
