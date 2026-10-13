namespace OttoStart.Core.State;

/// <summary>
/// The outcome of <see cref="StartState.Drop"/>. When <see cref="Applied"/> is false nothing
/// changed (the drop is treated as cancelled). <see cref="CreatedFolderKey"/> is set when merging
/// onto an app created a new folder: the UI opens it and shows the "Folder created" hint.
/// </summary>
public sealed record DropResult(bool Applied, Guid? CreatedFolderKey = null)
{
    public static DropResult NotApplied { get; } = new(false);
}
