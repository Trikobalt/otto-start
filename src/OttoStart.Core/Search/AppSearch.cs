using System.Globalization;
using OttoStart.Core.Inventory;
using OttoStart.Core.State;

namespace OttoStart.Core.Search;

/// <summary>
/// App search (handoff README "Search results"): a trimmed, case-insensitive "contains" match on the
/// display name or the original name, across every app in the All list. Nothing else is searched.
/// <para>
/// <b>Matching</b> uses the <b>invariant</b> culture's <see cref="CompareInfo"/> with
/// <see cref="CompareOptions.IgnoreCase"/>, so English names match on every user culture (under
/// tr-TR, a current-culture compare would not match "int" with "Internet"). It is case-insensitive;
/// accents and full-/half-width forms are significant ("cafe" does not find "Café"). Being a
/// linguistic comparison, it also treats ligatures as their letters ("fi" finds the U+FB01 "fi" ligature) and skips
/// ignorable characters such as a soft hyphen; the prototype's <c>toLowerCase().includes()</c>
/// does neither.
/// </para>
/// <para>
/// <b>Order:</b> apps whose display name or original name starts with the query first, then the
/// other matches; each group A→Z by display name (current culture, ignore case), then by folder line,
/// then by appId, so the order is fully deterministic.
/// </para>
/// <para>
/// <b>Missing apps</b> (state for an appId that is not in the current inventory) are never found:
/// only the inventory's apps are searched. The inventory is already unique by appId, so each app
/// appears once. Call on the UI thread, like every <see cref="StartState"/> query.
/// </para>
/// </summary>
public static class AppSearch
{
    /// <summary>The folder line for apps without a folder.</summary>
    public const string NoFolderName = "Apps";

    private const CompareOptions MatchOptions = CompareOptions.IgnoreCase;

    /// <summary>The query with surrounding white space removed, or null when nothing is left (no search).</summary>
    public static string? NormalizeQuery(string? query)
    {
        var trimmed = query?.Trim();
        return string.IsNullOrEmpty(trimmed) ? null : trimmed;
    }

    /// <summary>True when the query is non-empty after trimming: the search view replaces the browse view.</summary>
    public static bool IsSearch(string? query) => NormalizeQuery(query) is not null;

    /// <summary>
    /// The matching apps in result order (see the class remarks). Empty when the query is empty after
    /// trimming (no search) or nothing matches.
    /// </summary>
    public static IReadOnlyList<SearchResult> Search(string? query, AppInventory inventory, StartState state)
    {
        var q = NormalizeQuery(query);
        if (q is null)
            return [];

        var compare = CultureInfo.InvariantCulture.CompareInfo;

        // A query made only of characters the collation ignores (e.g. a zero-width space) would
        // "contain"-match every name; treat it as matching nothing.
        if (compare.Compare(q, string.Empty, MatchOptions) == 0)
            return [];

        List<(SearchResult Result, bool Prefix)>? matches = null;
        foreach (var app in inventory.Apps)
        {
            var display = state.DisplayName(app);
            var renamed = !string.Equals(display, app.Name, StringComparison.Ordinal);

            // Index 0 = the name starts with the query (ranked first).
            var at = compare.IndexOf(display, q, MatchOptions);
            if (renamed && at != 0)
            {
                var atOriginal = compare.IndexOf(app.Name, q, MatchOptions);
                if (atOriginal >= 0 && (at < 0 || atOriginal == 0))
                    at = atOriginal;
            }

            if (at < 0)
                continue;
            var prefix = at == 0;

            matches ??= [];
            matches.Add((new SearchResult(app, display, app.FolderName ?? NoFolderName), prefix));
        }

        if (matches is null)
            return [];

        var names = StringComparer.Create(CultureInfo.CurrentCulture, ignoreCase: true);
        matches.Sort((a, b) =>
        {
            if (a.Prefix != b.Prefix)
                return a.Prefix ? -1 : 1;
            var byName = names.Compare(a.Result.DisplayName, b.Result.DisplayName);
            if (byName != 0)
                return byName;
            var byFolder = names.Compare(a.Result.FolderName, b.Result.FolderName);
            return byFolder != 0 ? byFolder : AppIds.Comparer.Compare(a.Result.App.AppId, b.Result.App.AppId);
        });

        var results = new SearchResult[matches.Count];
        for (var i = 0; i < results.Length; i++)
            results[i] = matches[i].Result;
        return results;
    }

    /// <summary>The results label: "No apps found", "1 app", or "N apps" (the UI shows it upper-case).</summary>
    public static string CountText(int count) => count switch
    {
        <= 0 => "No apps found",
        1 => "1 app",
        _ => $"{count} apps",
    };
}
