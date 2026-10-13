using OttoStart.Core.Inventory;

namespace OttoStart.ViewModels;

/// <summary>
/// One launch at a time for the whole panel: the app passes <see cref="LaunchAsync"/> to every section, so a click
/// anywhere (Pinned, Newly installed, All, search results, Enter in the search field) is ignored while an earlier
/// launch is still running. UI thread.
/// </summary>
public sealed class LaunchGate(Func<AppEntry, Task> launch)
{
    private bool _busy;

    /// <summary>A launch is running.</summary>
    public bool IsBusy => _busy;

    /// <summary>Launches <paramref name="app"/> unless a launch is already running (then does nothing).</summary>
    public async Task LaunchAsync(AppEntry app)
    {
        if (_busy)
            return;
        _busy = true;
        try
        {
            await launch(app);
        }
        finally
        {
            _busy = false;
        }
    }
}
