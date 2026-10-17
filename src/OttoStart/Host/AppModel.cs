using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.Host;

/// <summary>
/// The app's live data: the current <see cref="Inventory"/> and <see cref="State"/>. UI thread only
/// (like <see cref="StartState"/>); the host does the slow work (scan, load) elsewhere and hands the
/// results in here.
/// <list type="bullet">
/// <item>Until the first scan, <see cref="Inventory"/> is <see cref="AppInventory.NotScanned"/>; until
/// the first load, <see cref="State"/> is an empty placeholder that is never saved.</item>
/// <item>If the load was <see cref="StateLoadStatus.Unreadable"/> the state stays a placeholder
/// (<see cref="NeedsReload"/>) and nothing is saved: <see cref="ReloadAsync"/> loads again off the UI
/// thread and adopts the result (PLAN Risks). Launches recorded meanwhile are re-applied to the adopted
/// state.</item>
/// <item>Every new inventory or adopted state is reconciled, and the state saved if it changed.</item>
/// </list>
/// </summary>
public sealed class AppModel
{
    private readonly StateStore _store;
    private readonly TimeProvider _clock;
    private readonly Logger _log;
    private readonly List<string> _launchedWhilePlaceholder = [];
    private bool _reloading;

    public AppModel(StateStore store, TimeProvider clock, Logger log)
    {
        _store = store;
        _clock = clock;
        _log = log;
    }

    public AppInventory Inventory { get; private set; } = AppInventory.NotScanned;

    public StartState State { get; private set; } = new();

    /// <summary>The state came from a successful load (Loaded, Missing, RecoveredFromTemp, Corrupt, NewerVersion) and may be saved.</summary>
    public bool StateReady { get; private set; }

    /// <summary>The last load was Unreadable: the state is a placeholder until <see cref="ReloadAsync"/> succeeds.</summary>
    public bool NeedsReload { get; private set; }

    /// <summary>Raised after the inventory or the state changed (step 8+ refresh the views).</summary>
    public event Action? Changed;

    /// <summary>Adopts a load result (from a load run off the UI thread).</summary>
    public void AdoptLoad(StateLoadResult result)
    {
        _log.Info(result.BackupPath is null
            ? $"State load: {result.Status} ({_store.FilePath})"
            : $"State load: {result.Status}; bad file moved to \"{result.BackupPath}\"");

        if (result.Status == StateLoadStatus.Unreadable)
        {
            // Keep any earlier good state; if there is none, stay on the placeholder.
            NeedsReload = !StateReady;
            if (NeedsReload)
                _log.Warn("State file unreadable; saving disabled until a later load succeeds");
            return;
        }

        State = result.State;
        StateReady = true;
        NeedsReload = false;
        foreach (var appId in _launchedWhilePlaceholder)
            State.MarkLaunched(appId);
        var changed = _launchedWhilePlaceholder.Count > 0;
        _launchedWhilePlaceholder.Clear();

        if (Inventory != AppInventory.NotScanned)
            changed |= Reconcile();
        if (changed)
            Save();
        Changed?.Invoke();
    }

    /// <summary>Adopts a new scan: reconcile, save if changed. Returns what changed, for the icon cache.</summary>
    public InventoryDiff AdoptInventory(AppInventory inventory)
    {
        var diff = InventoryDiff.Compute(Inventory, inventory);
        Inventory = inventory;
        if (Reconcile() && StateReady)
            Save();
        Changed?.Invoke();
        return diff;
    }

    /// <summary>Records a launch (removes the app from Newly installed) and saves.</summary>
    public void RecordLaunched(string appId)
    {
        if (!StateReady)
        {
            // Shown at once; written to the real state once it is loaded.
            _launchedWhilePlaceholder.Add(appId);
            if (State.MarkLaunched(appId))
                Changed?.Invoke();
            return;
        }

        if (State.MarkLaunched(appId))
        {
            Save();
            Changed?.Invoke();
        }
    }

    /// <summary>
    /// Applies a user change to the state (pin, unpin, rename, ...; step 11+): <paramref name="change"/> runs a
    /// <see cref="StartState"/> rule and returns whether it changed anything; if it did, the state is saved and
    /// <see cref="Changed"/> raised, so every view updates. Refused (false, nothing run) while the state is a
    /// placeholder: a change made then would be lost when the real state is adopted.
    /// </summary>
    public bool ChangeState(Func<StartState, bool> change)
    {
        if (!StateReady)
            return false;
        if (!change(State))
            return false;
        Save();
        Changed?.Invoke();
        return true;
    }

    /// <summary>
    /// Applies a drop in Pinned (step 12) through <see cref="ChangeState"/>: saved and <see cref="Changed"/> raised (so the
    /// views are up to date when this returns) if it was applied. Not applied while the state is a placeholder.
    /// </summary>
    public DropResult Drop(DragSource source, Guid targetKey, DropPosition position)
    {
        var result = DropResult.NotApplied;
        ChangeState(state => (result = state.Drop(source, targetKey, position)).Applied);
        var what = source.IsFromFolder ? $"app out of folder {source.Key}" : source.Key.ToString();
        var created = result.CreatedFolderKey is { } key ? $", created folder {key}" : "";
        _log.Info($"Drop: {what} {position} {targetKey}; applied {result.Applied}{created}");
        return result;
    }

    /// <summary>
    /// An app from an open folder dropped on a sibling in the same folder (DECISIONS 2026-10-17): it moves within the folder
    /// (<see cref="StartState.ReorderInFolder"/>), through <see cref="ChangeState"/> like <see cref="Drop"/>.
    /// </summary>
    public DropResult ReorderInFolder(DragSource source, string targetAppId, DropPosition position)
    {
        var result = DropResult.NotApplied;
        // Compared with what the panel shows: a drop that only moves the app across hidden apps is not saved.
        var shown = Inventory == AppInventory.NotScanned ? null : Inventory;
        ChangeState(state => (result = state.ReorderInFolder(source, targetAppId, position, shown)).Applied);
        _log.Info($"Drop: app in folder {source.Key} {position} a sibling; applied {result.Applied}");
        return result;
    }

    /// <summary>
    /// A drop in Pinned that hit no tile (DECISIONS 2026-10-14 "Drag feel in Pinned"): the item goes to the end of the top
    /// level (<see cref="StartState.DropAtEnd"/>), through <see cref="ChangeState"/> like <see cref="Drop"/>.
    /// </summary>
    public DropResult DropAtEnd(DragSource source)
    {
        var result = DropResult.NotApplied;
        ChangeState(state => (result = state.DropAtEnd(source)).Applied);
        var what = source.IsFromFolder ? $"app out of folder {source.Key}" : source.Key.ToString();
        _log.Info($"Drop: {what} at the end; applied {result.Applied}");
        return result;
    }

    /// <summary>
    /// If <see cref="NeedsReload"/>, loads state.json again on a thread-pool thread (Load can block about
    /// 1 s while retrying a locked file) and adopts the result on the calling (UI) thread. One reload at
    /// a time; otherwise a no-op.
    /// </summary>
    public async Task ReloadAsync()
    {
        if (!NeedsReload || _reloading)
            return;
        _reloading = true;
        try
        {
            var result = await Task.Run(_store.Load);
            AdoptLoad(result);
        }
        finally
        {
            _reloading = false;
        }
    }

    /// <summary>Saves now (e.g. on exit). Never saves a placeholder state.</summary>
    public bool Save()
    {
        if (!StateReady)
            return false;
        if (_store.Save(State))
            return true;
        _log.Error($"Saving state failed ({_store.FilePath})");
        return false;
    }

    private bool Reconcile()
    {
        if (Inventory == AppInventory.NotScanned)
            return false;
        var result = State.Reconcile(Inventory, _clock);
        if (result.Purged.Count > 0)
            _log.Info($"Purged state of {result.Purged.Count} uninstalled app(s): {string.Join(", ", result.Purged)}");
        return result.Changed;
    }
}
