using OttoStart.Core.Inventory;

namespace OttoStart.Core.State;

/// <summary>
/// Otto Start's saved user state (state.json) and every rule that changes it: the pinned grid and
/// its folders, renames, the launched set, first-seen dates, and uninstall cleanup. The reference
/// is the handoff prototype's <c>&lt;script&gt;</c> (<c>normalize</c>, <c>applyDrop</c>,
/// <c>saveRename</c>), as modified by DECISIONS. Every appId comparison uses <see cref="AppIds.Comparer"/>.
/// <para>
/// <b>Threading:</b> not thread-safe. One thread (the UI thread) owns the state and makes every call,
/// queries included. Scan off the UI thread if needed, then pass the <see cref="AppInventory"/> to
/// <see cref="Reconcile"/> on the UI thread. Each mutating call reports whether anything changed;
/// save after every change (<see cref="StateStore.Save"/>, synchronous — the state is small).
/// </para>
/// <para>
/// <b>Missing apps:</b> an appId that is not in the current inventory keeps all of its state until
/// <see cref="Reconcile"/> purges it, but UI-facing queries (<see cref="VisiblePinned"/>,
/// <see cref="NewlyInstalled"/>) hide it.
/// </para>
/// <para>
/// <b>Invalid appIds:</b> blank appIds, and appIds that are not valid UTF-16 (an unpaired surrogate,
/// which NTFS allows in a path but JSON can't store losslessly), are ignored at every entry point:
/// <see cref="Pin"/>, <see cref="RenameApp"/>, <see cref="MarkLaunched"/>, <see cref="Reconcile"/>
/// and loading. Such an app can be shown and launched, but nothing about it is saved.
/// </para>
/// </summary>
public sealed class StartState
{
    /// <summary>Longest custom app or folder name, in Unicode code points, after trimming.</summary>
    public const int MaxNameLength = 64;

    /// <summary>How long an app must be absent from complete scans before its state is purged (DECISIONS).</summary>
    public static readonly TimeSpan UninstallGracePeriod = TimeSpan.FromHours(24);

    private readonly Dictionary<string, string> _renames = new(AppIds.Comparer);
    private readonly HashSet<string> _launched = new(AppIds.Comparer);
    private readonly HashSet<string> _dismissedNew = new(AppIds.Comparer);
    private readonly Dictionary<string, DateTimeOffset> _firstSeen = new(AppIds.Comparer);
    private readonly Dictionary<string, DateTimeOffset> _missingSince = new(AppIds.Comparer);
    private List<PinnedEntry> _pinned = [];

    /// <summary>Empty state (first run).</summary>
    public StartState()
    {
    }

    /// <summary>
    /// State from saved parts (state.json, tests). Tolerant: blank appIds, renames that are blank or
    /// too long, and repeated keys are dropped (the first one wins); folder names are trimmed (blank
    /// becomes "Folder", too long is cut); then the pinned list is cleaned up (see <see cref="Pinned"/>).
    /// Every pinned app is added to <see cref="DismissedNew"/>, so the invariant "pinned implies
    /// dismissed" also holds for hand-written or older files.
    /// </summary>
    public StartState(
        IEnumerable<PinnedEntry>? pinned,
        IEnumerable<KeyValuePair<string, string>>? renames = null,
        IEnumerable<string>? launched = null,
        IEnumerable<KeyValuePair<string, DateTimeOffset>>? firstSeen = null,
        IEnumerable<KeyValuePair<string, DateTimeOffset>>? missingSince = null,
        IEnumerable<string>? dismissedNew = null)
    {
        _pinned = CleanUp((pinned ?? []).Select(e => e is PinnedFolder f ? f with { Name = CleanFolderName(f.Name) } : e));

        foreach (var (appId, name) in renames ?? [])
        {
            var trimmed = name?.Trim() ?? "";
            if (IsAppId(appId) && IsValidName(trimmed))
                _renames.TryAdd(appId, trimmed);
        }

        foreach (var appId in launched ?? [])
        {
            if (IsAppId(appId))
                _launched.Add(appId);
        }

        foreach (var appId in (dismissedNew ?? []).Concat(PinnedAppIds()))
        {
            if (IsAppId(appId))
                _dismissedNew.Add(appId);
        }

        foreach (var (appId, date) in firstSeen ?? [])
        {
            if (IsAppId(appId))
                _firstSeen.TryAdd(appId, date.ToUniversalTime());
        }

        foreach (var (appId, date) in missingSince ?? [])
        {
            if (IsAppId(appId))
                _missingSince.TryAdd(appId, date.ToUniversalTime());
        }
    }

    /// <summary>
    /// The pinned grid in order, missing apps included (see <see cref="VisiblePinned"/> for the UI).
    /// Invariants, restored after every change: every folder has at least 2 apps (a folder left with
    /// 1 app becomes that app in the same spot, an empty folder is removed), folders hold apps only,
    /// an appId is pinned at most once in the whole grid, and keys are unique.
    /// </summary>
    public IReadOnlyList<PinnedEntry> Pinned => _pinned;

    /// <summary>Custom display names by appId. Only stored when different from the original name.</summary>
    public IReadOnlyDictionary<string, string> Renames => _renames;

    /// <summary>appIds launched from Otto Start at least once (only used by the Newly installed rule).</summary>
    public IReadOnlySet<string> Launched => _launched;

    /// <summary>
    /// appIds that have ever been pinned (DECISIONS "Step 4 product details"): pinning removes an app
    /// from Newly installed for good, even if it is unpinned later.
    /// </summary>
    public IReadOnlySet<string> DismissedNew => _dismissedNew;

    /// <summary>When each appId was first observed (UTC): min(install date, scan time). Never changes afterwards.</summary>
    public IReadOnlyDictionary<string, DateTimeOffset> FirstSeen => _firstSeen;

    /// <summary>When each absent appId was first missing from a complete scan (UTC).</summary>
    public IReadOnlyDictionary<string, DateTimeOffset> MissingSince => _missingSince;

    // ---- Names ---------------------------------------------------------------------------------

    /// <summary>The name to show: the user's rename, or the app's original name.</summary>
    public string DisplayName(AppEntry app) => DisplayName(app.AppId, app.Name);

    /// <inheritdoc cref="DisplayName(AppEntry)"/>
    public string DisplayName(string appId, string originalName) =>
        _renames.TryGetValue(appId, out var name) ? name : originalName;

    /// <summary>True if the app has a custom name (the rename popup shows Reset only then).</summary>
    public bool HasRename(string appId) => _renames.ContainsKey(appId);

    /// <summary>
    /// Saves a custom app name. The text is trimmed; if it is empty or equal to the original name
    /// (exact match), the custom name is removed, as with <see cref="ResetRename"/>.
    /// </summary>
    public RenameResult RenameApp(string appId, string originalName, string text)
    {
        var name = text.Trim();
        if (!IsAppId(appId) || !IsWellFormed(name))
            return RenameResult.Invalid;
        if (name.Length == 0 || name == originalName)
            return ResetRename(appId) ? RenameResult.Changed : RenameResult.Unchanged;
        if (IsTooLong(name))
            return RenameResult.TooLong;
        if (_renames.TryGetValue(appId, out var current) && current == name)
            return RenameResult.Unchanged;

        _renames[appId] = name;
        return RenameResult.Changed;
    }

    /// <summary>Removes the app's custom name. False if it had none.</summary>
    public bool ResetRename(string appId) => _renames.Remove(appId);

    /// <summary>Renames a pinned folder. The text is trimmed; if it is empty, the old name is kept.</summary>
    public RenameResult RenameFolder(Guid folderKey, string text)
    {
        var index = _pinned.FindIndex(e => e.Key == folderKey);
        if (index < 0 || _pinned[index] is not PinnedFolder folder)
            return RenameResult.NotFound;

        var name = text.Trim();
        if (!IsWellFormed(name))
            return RenameResult.Invalid;
        if (name.Length == 0 || name == folder.Name)
            return RenameResult.Unchanged;
        if (IsTooLong(name))
            return RenameResult.TooLong;

        _pinned[index] = folder with { Name = name };
        return RenameResult.Changed;
    }

    // ---- Launched ------------------------------------------------------------------------------

    public bool IsLaunched(string appId) => _launched.Contains(appId);

    /// <summary>Records a launch from Otto Start. False if the app was already recorded (or the appId is invalid).</summary>
    public bool MarkLaunched(string appId) => IsAppId(appId) && _launched.Add(appId);

    // ---- Pinned --------------------------------------------------------------------------------

    /// <summary>True if the app is pinned anywhere: in the grid or inside a pinned folder.</summary>
    public bool IsPinned(string appId) => _pinned.Any(e => e switch
    {
        PinnedApp app => Same(app.AppId, appId),
        PinnedFolder folder => folder.Items.Contains(appId, AppIds.Comparer),
        _ => false,
    });

    /// <summary>The top-level entry with this key, or null.</summary>
    public PinnedEntry? FindEntry(Guid key) => _pinned.Find(e => e.Key == key);

    /// <summary>
    /// Adds the app to the end of the grid and to <see cref="DismissedNew"/>. False (no change) if it
    /// is already pinned anywhere. This is the only way an app enters the pinned grid: drops only
    /// move apps that are already pinned.
    /// </summary>
    public bool Pin(string appId)
    {
        if (!IsAppId(appId) || IsPinned(appId))
            return false;

        _pinned.Add(new PinnedApp(NewKey(), appId));
        _dismissedNew.Add(appId);
        return true;
    }

    /// <summary>
    /// Removes the app wherever it is pinned, including inside folders, then cleans up folders.
    /// False if it was not pinned.
    /// </summary>
    public bool Unpin(string appId)
    {
        if (!IsPinned(appId))
            return false;

        _pinned = CleanUp(Without(_pinned, id => Same(id, appId)));
        return true;
    }

    /// <summary>Removes a pinned folder and everything in it. False if there is no such folder.</summary>
    public bool UnpinFolder(Guid folderKey) =>
        _pinned.RemoveAll(e => e is PinnedFolder && e.Key == folderKey) > 0;

    /// <summary>
    /// Ungroups a pinned folder (DECISIONS 2026-10-14 "Ungroup a pinned folder"): the folder is replaced by its apps,
    /// in the folder's order, at the folder's place in the top level; the folder and its name are gone. Each app gets a
    /// new key. Apps that are hidden (missing from the latest scan) come out too, like every other pinned app. False if
    /// there is no such folder.
    /// </summary>
    public bool UngroupFolder(Guid folderKey)
    {
        var index = _pinned.FindIndex(e => e.Key == folderKey);
        if (index < 0 || _pinned[index] is not PinnedFolder folder)
            return false;

        var list = _pinned.ToList();
        list.RemoveAt(index);
        list.InsertRange(index, folder.Items.Select(id => (PinnedEntry)new PinnedApp(NewKey(), id)));
        _pinned = CleanUp(list);
        return true;
    }

    /// <summary>
    /// True if dropping <paramref name="source"/> onto the middle of <paramref name="targetKey"/>
    /// may merge. A folder never merges; an app dragged out of a folder can't merge back into its own
    /// folder; nothing merges onto itself. When false the UI offers only before/after (split at 50%).
    /// </summary>
    public bool CanMerge(DragSource source, Guid targetKey)
    {
        if (source.Key == targetKey || FindEntry(targetKey) is null)
            return false;
        return source.IsFromFolder || FindEntry(source.Key) is PinnedApp;
    }

    /// <summary>
    /// The drop position for a cursor at <paramref name="relativeX"/> (0 = the target tile's left
    /// edge, 1 = its right edge): left 28% before, right 28% after, middle 44% merge. When the drop
    /// can't merge (<see cref="CanMerge"/>), the tile splits at 50% into before/after.
    /// </summary>
    public static DropPosition PositionFor(double relativeX, bool canMerge)
    {
        if (canMerge && relativeX > 0.28 && relativeX < 0.72)
            return DropPosition.Merge;
        return relativeX < 0.5 ? DropPosition.Before : DropPosition.After;
    }

    /// <summary>
    /// Applies a drop onto the top-level entry <paramref name="targetKey"/> (handoff README, "What
    /// happens on drop"): take the item out of where it was (an app dragged out of a folder becomes
    /// a new grid entry with a new key); before/after inserts it next to the target; merging onto an
    /// app replaces the target with a new folder "Folder" holding [target, dragged]
    /// (<see cref="DropResult.CreatedFolderKey"/>); merging onto a folder appends the app unless it
    /// is already there. Folders are then cleaned up. An invalid drop (unknown source or target,
    /// dropping onto itself, a merge that <see cref="CanMerge"/> forbids) changes nothing.
    /// </summary>
    public DropResult Drop(DragSource source, Guid targetKey, DropPosition position)
    {
        if (position == DropPosition.Merge && !CanMerge(source, targetKey))
            return DropResult.NotApplied;

        var list = _pinned.ToList();
        PinnedEntry moving;
        if (source.IsFromFolder)
        {
            var folderIndex = list.FindIndex(e => e.Key == source.Key);
            if (folderIndex < 0 || list[folderIndex] is not PinnedFolder folder)
                return DropResult.NotApplied;
            var appId = folder.Items.FirstOrDefault(id => Same(id, source.AppId!));
            if (appId is null)
                return DropResult.NotApplied;

            list[folderIndex] = folder with { Items = folder.Items.Where(id => !Same(id, appId)).ToList() };
            moving = new PinnedApp(NewKey(), appId);
        }
        else
        {
            var sourceIndex = list.FindIndex(e => e.Key == source.Key);
            if (sourceIndex < 0 || source.Key == targetKey)
                return DropResult.NotApplied;

            moving = list[sourceIndex];
            list.RemoveAt(sourceIndex);
        }

        var targetIndex = list.FindIndex(e => e.Key == targetKey);
        if (targetIndex < 0)
            return DropResult.NotApplied;

        Guid? created = null;
        switch (position)
        {
            case DropPosition.Before:
                list.Insert(targetIndex, moving);
                break;
            case DropPosition.After:
                list.Insert(targetIndex + 1, moving);
                break;
            case DropPosition.Merge:
                // CanMerge guarantees an app is being dragged.
                var app = (PinnedApp)moving;
                if (list[targetIndex] is PinnedFolder targetFolder)
                {
                    if (!targetFolder.Items.Contains(app.AppId, AppIds.Comparer))
                        list[targetIndex] = targetFolder with { Items = [.. targetFolder.Items, app.AppId] };
                }
                else
                {
                    var newFolder = new PinnedFolder(NewKey(), PinnedFolder.DefaultName,
                        [((PinnedApp)list[targetIndex]).AppId, app.AppId]);
                    list[targetIndex] = newFolder;
                    created = newFolder.Key;
                }
                break;
            default:
                return DropResult.NotApplied;
        }

        _pinned = CleanUp(list);
        return new DropResult(true, created);
    }

    /// <summary>
    /// Applies a drop of an app from an open folder onto a sibling in the same folder (DECISIONS 2026-10-17 "Reorder apps
    /// inside a pinned folder"): the app moves before or after <paramref name="targetAppId"/> within the folder. The folder
    /// keeps its key and name, and a drop never nests or makes a folder, so <see cref="DropPosition.Merge"/> is refused.
    /// Hidden apps (missing from the latest scan) keep their place among the others. Not applied (no change) for a source
    /// that is not an app in a folder, an unknown folder or app, a target that is the app itself or not in that folder, or
    /// a drop that leaves the order as it was. With <paramref name="inventory"/>, "as it was" means the order of the apps
    /// it contains (what the panel shows): a drop that only moves the app across hidden apps changes nothing and isn't saved.
    /// </summary>
    public DropResult ReorderInFolder(DragSource source, string targetAppId, DropPosition position, AppInventory? inventory = null)
    {
        if (!source.IsFromFolder || position is not (DropPosition.Before or DropPosition.After) || Same(source.AppId!, targetAppId))
            return DropResult.NotApplied;
        var folderIndex = _pinned.FindIndex(e => e.Key == source.Key);
        if (folderIndex < 0 || _pinned[folderIndex] is not PinnedFolder folder)
            return DropResult.NotApplied;
        var appId = folder.Items.FirstOrDefault(id => Same(id, source.AppId!));
        if (appId is null || !folder.Items.Contains(targetAppId, AppIds.Comparer))
            return DropResult.NotApplied;

        var items = folder.Items.Where(id => !Same(id, appId)).ToList();
        var targetIndex = items.FindIndex(id => Same(id, targetAppId));
        items.Insert(position == DropPosition.Before ? targetIndex : targetIndex + 1, appId);
        if (items.SequenceEqual(folder.Items))
            return DropResult.NotApplied;
        if (inventory is not null && items.Where(inventory.Contains).SequenceEqual(folder.Items.Where(inventory.Contains)))
            return DropResult.NotApplied;

        var list = _pinned.ToList();
        list[folderIndex] = folder with { Items = items };
        _pinned = list;
        return new DropResult(true, null);
    }

    /// <summary>
    /// Applies a drop that hit no tile, e.g. empty space after the last tile or a gap in the Pinned section (DECISIONS
    /// 2026-10-14 "Drag feel in Pinned"): the item goes to the end of the top level. An app dragged out of a folder
    /// becomes a new grid entry (new key) and the folder is cleaned up (1 app left → that app in the folder's place,
    /// 0 → removed). A grid entry that is already last, or an unknown source, changes nothing.
    /// </summary>
    public DropResult DropAtEnd(DragSource source)
    {
        var list = _pinned.ToList();
        if (source.IsFromFolder)
        {
            var folderIndex = list.FindIndex(e => e.Key == source.Key);
            if (folderIndex < 0 || list[folderIndex] is not PinnedFolder folder)
                return DropResult.NotApplied;
            var appId = folder.Items.FirstOrDefault(id => Same(id, source.AppId!));
            if (appId is null)
                return DropResult.NotApplied;

            list[folderIndex] = folder with { Items = folder.Items.Where(id => !Same(id, appId)).ToList() };
            list.Add(new PinnedApp(NewKey(), appId));
        }
        else
        {
            var sourceIndex = list.FindIndex(e => e.Key == source.Key);
            if (sourceIndex < 0 || sourceIndex == list.Count - 1)
                return DropResult.NotApplied;

            var moving = list[sourceIndex];
            list.RemoveAt(sourceIndex);
            list.Add(moving);
        }

        _pinned = CleanUp(list);
        return new DropResult(true, null);
    }

    /// <summary>
    /// The pinned grid as the UI shows it: apps not in <paramref name="inventory"/> (uninstalled, or
    /// missing from the latest scan) are hidden, and a folder whose apps are all hidden is hidden.
    /// A folder with some hidden apps keeps its key and shows the rest, even if only one is left
    /// (its saved contents are unchanged). Use the keys with the operations above.
    /// </summary>
    public IReadOnlyList<PinnedEntry> VisiblePinned(AppInventory inventory)
    {
        var visible = new List<PinnedEntry>();
        foreach (var entry in _pinned)
        {
            switch (entry)
            {
                case PinnedApp app when inventory.Contains(app.AppId):
                    visible.Add(app);
                    break;
                case PinnedFolder folder:
                    var items = folder.Items.Where(inventory.Contains).ToList();
                    if (items.Count == folder.Items.Count)
                        visible.Add(folder);
                    else if (items.Count > 0)
                        visible.Add(folder with { Items = items });
                    break;
            }
        }

        return visible;
    }

    // ---- Newly installed -----------------------------------------------------------------------

    /// <summary>
    /// The Newly installed section: the inventory's apps that meet <see cref="IsNew"/>, newest first
    /// (by first-seen time, then display name), each with its date text.
    /// </summary>
    public IReadOnlyList<NewlyInstalledApp> NewlyInstalled(AppInventory inventory, TimeProvider clock) =>
        inventory.Apps
            .Where(app => IsNew(app, clock))
            .Select(app =>
            {
                var firstSeen = FirstSeenOf(app, clock);
                var days = DaysAgo(firstSeen, clock);
                return new NewlyInstalledApp(app, firstSeen, days, InstalledText(days));
            })
            .OrderByDescending(n => n.FirstSeen)
            .ThenBy(n => DisplayName(n.App), StringComparer.CurrentCultureIgnoreCase)
            .ToList();

    /// <summary>
    /// The Newly installed rule (DECISIONS "first-seen date" and "Step 4 product details"): first
    /// seen less than 4 local calendar days ago, never launched from Otto Start, and never pinned
    /// (<see cref="DismissedNew"/>; unpinning does not bring it back). Also drives the All list's
    /// "New" tag.
    /// </summary>
    public bool IsNew(AppEntry app, TimeProvider clock) =>
        DaysAgo(FirstSeenOf(app, clock), clock) < NewlyInstalledDays
        && !IsLaunched(app.AppId)
        && !_dismissedNew.Contains(app.AppId)
        && !IsPinned(app.AppId);

    /// <summary>An app counts as new for this many local calendar days (0–3).</summary>
    public const int NewlyInstalledDays = 4;

    /// <summary>
    /// Local calendar days from <paramref name="firstSeen"/> to now, in the clock's time zone
    /// (today's date minus that date, not 24-hour periods). Never negative.
    /// </summary>
    public static int DaysAgo(DateTimeOffset firstSeen, TimeProvider clock)
    {
        var zone = clock.LocalTimeZone;
        var today = TimeZoneInfo.ConvertTime(clock.GetUtcNow(), zone).Date;
        var day = TimeZoneInfo.ConvertTime(firstSeen, zone).Date;
        return Math.Max(0, (today - day).Days);
    }

    /// <summary>"Installed today" (0), "Installed yesterday" (1), "Installed N days ago".</summary>
    public static string InstalledText(int daysAgo) => daysAgo switch
    {
        <= 0 => "Installed today",
        1 => "Installed yesterday",
        _ => $"Installed {daysAgo} days ago",
    };

    /// <summary>The stored first-seen date; before the first <see cref="Reconcile"/>, min(install date, now).</summary>
    private DateTimeOffset FirstSeenOf(AppEntry app, TimeProvider clock) =>
        _firstSeen.TryGetValue(app.AppId, out var date) ? date : Earlier(app.InstallDate, clock.GetUtcNow());

    // ---- Inventory reconciliation --------------------------------------------------------------

    /// <summary>
    /// Brings the state up to date with a scan (DECISIONS "first-seen date" and "Uninstall cleanup
    /// only after a 24-hour grace period"):
    /// <list type="bullet">
    /// <item>Every app in the scan gets a first-seen date, min(install date, now), if it has none,
    /// and loses its missing-since mark (it is back). This happens for incomplete scans too.</item>
    /// <item>Complete scans only: every other appId the state knows (first-seen, renames, launched,
    /// dismissed-new, pinned, missing-since) is marked missing at now if not yet marked; one missing for at least
    /// <see cref="UninstallGracePeriod"/> is purged — its pins (then folder cleanup), rename, launched
    /// and dismissed-new marks, first-seen and missing-since are removed. An incomplete scan never marks or purges.</item>
    /// </list>
    /// </summary>
    public ReconcileResult Reconcile(AppInventory inventory, TimeProvider clock)
    {
        var now = clock.GetUtcNow();
        var changed = false;
        var present = new HashSet<string>(AppIds.Comparer);
        foreach (var app in inventory.Apps)
        {
            present.Add(app.AppId);
            if (!IsAppId(app.AppId))
                continue;
            if (_firstSeen.TryAdd(app.AppId, Earlier(app.InstallDate, now).ToUniversalTime()))
                changed = true;
            changed |= _missingSince.Remove(app.AppId);
        }

        if (!inventory.IsComplete)
            return new ReconcileResult(changed, []);

        var purged = new List<string>();
        foreach (var appId in KnownAppIds())
        {
            if (present.Contains(appId))
                continue;
            if (!_missingSince.TryGetValue(appId, out var since))
            {
                _missingSince[appId] = now.ToUniversalTime();
                changed = true;
            }
            else if (now - since >= UninstallGracePeriod)
            {
                purged.Add(appId);
            }
        }

        if (purged.Count > 0)
        {
            Purge(purged);
            changed = true;
        }

        return new ReconcileResult(changed, purged);
    }

    private List<string> KnownAppIds()
    {
        var known = new HashSet<string>(AppIds.Comparer);
        known.UnionWith(_firstSeen.Keys);
        known.UnionWith(_renames.Keys);
        known.UnionWith(_launched);
        known.UnionWith(_dismissedNew);
        known.UnionWith(_missingSince.Keys);
        known.UnionWith(PinnedAppIds());
        return known.ToList();
    }

    /// <summary>Every pinned appId, top level and inside folders.</summary>
    private IEnumerable<string> PinnedAppIds() =>
        _pinned.SelectMany(e => e switch
        {
            PinnedApp app => [app.AppId],
            PinnedFolder folder => folder.Items,
            _ => [],
        });

    private void Purge(IReadOnlyCollection<string> appIds)
    {
        var set = new HashSet<string>(appIds, AppIds.Comparer);
        foreach (var appId in set)
        {
            _renames.Remove(appId);
            _launched.Remove(appId);
            _dismissedNew.Remove(appId);
            _firstSeen.Remove(appId);
            _missingSince.Remove(appId);
        }

        _pinned = CleanUp(Without(_pinned, set.Contains));
    }

    // ---- Helpers -------------------------------------------------------------------------------

    /// <summary>The entries with the matching apps taken out, top level and inside folders (not cleaned up).</summary>
    private static IEnumerable<PinnedEntry> Without(IEnumerable<PinnedEntry> entries, Func<string, bool> remove) =>
        entries
            .Where(e => !(e is PinnedApp app && remove(app.AppId)))
            .Select(e => e is PinnedFolder folder ? folder with { Items = folder.Items.Where(id => !remove(id)).ToList() } : e);

    /// <summary>
    /// Folder cleanup (prototype <c>normalize</c>, plus the invariants it assumes): blank appIds are
    /// dropped; an appId already pinned earlier in the grid is dropped (first wins); a folder left with
    /// 1 app becomes that app (new key) in the same spot; an empty folder is removed; an empty or
    /// repeated key gets a new one.
    /// </summary>
    private static List<PinnedEntry> CleanUp(IEnumerable<PinnedEntry> entries)
    {
        var apps = new HashSet<string>(AppIds.Comparer);
        var keys = new HashSet<Guid>();
        var result = new List<PinnedEntry>();
        foreach (var entry in entries)
        {
            var kept = entry switch
            {
                PinnedApp app => IsAppId(app.AppId) && apps.Add(app.AppId) ? app : null,
                PinnedFolder folder => CleanUpFolder(folder, apps),
                _ => null,
            };
            if (kept is null)
                continue;
            if (kept.Key == Guid.Empty || !keys.Add(kept.Key))
            {
                kept = kept with { Key = NewKey() };
                keys.Add(kept.Key);
            }

            result.Add(kept);
        }

        return result;
    }

    private static PinnedEntry? CleanUpFolder(PinnedFolder folder, HashSet<string> pinnedApps)
    {
        var items = folder.Items.Where(id => IsAppId(id) && pinnedApps.Add(id)).ToList();
        return items.Count switch
        {
            0 => null,
            1 => new PinnedApp(NewKey(), items[0]),
            _ => folder with { Items = items.AsReadOnly() },
        };
    }

    private static string CleanFolderName(string? name)
    {
        var trimmed = name?.Trim() ?? "";
        if (trimmed.Length == 0)
            return PinnedFolder.DefaultName;
        if (!IsTooLong(trimmed))
            return trimmed;

        var runes = trimmed.EnumerateRunes().Take(MaxNameLength);
        return string.Concat(runes.Select(r => r.ToString())).TrimEnd();
    }

    private static bool IsTooLong(string name) => name.EnumerateRunes().Count() > MaxNameLength;

    private static bool IsValidName(string name) => name.Length > 0 && IsWellFormed(name) && !IsTooLong(name);

    /// <summary>Not blank, and valid UTF-16 (see the class remarks on invalid appIds).</summary>
    private static bool IsAppId(string? appId) => !string.IsNullOrWhiteSpace(appId) && IsWellFormed(appId);

    /// <summary>False if the text has an unpaired surrogate.</summary>
    private static bool IsWellFormed(string text)
    {
        for (var i = 0; i < text.Length; i++)
        {
            if (char.IsHighSurrogate(text[i]) && i + 1 < text.Length && char.IsLowSurrogate(text[i + 1]))
                i++;
            else if (char.IsSurrogate(text[i]))
                return false;
        }

        return true;
    }

    private static bool Same(string a, string b) => AppIds.Comparer.Equals(a, b);

    private static DateTimeOffset Earlier(DateTimeOffset a, DateTimeOffset b) => a < b ? a : b;

    private static Guid NewKey() => Guid.NewGuid();
}
