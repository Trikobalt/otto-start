using System.Text.Json;

namespace OttoStart.Core.State;

/// <summary>
/// state.json format: the handoff's <c>data-model.schema.json</c> without <c>allFoldersOpen</c>, plus
/// <c>dismissedNew</c> (appIds ever pinned) and <c>firstSeen</c> and <c>missingSince</c> (appId → ISO
/// 8601 UTC timestamp). Version 1.
/// </summary>
internal static class StateJson
{
    public const int CurrentVersion = 1;

    private static readonly JsonDocumentOptions ReadOptions = new()
    {
        AllowTrailingCommas = true,
        CommentHandling = JsonCommentHandling.Skip,
    };

    private static readonly JsonWriterOptions WriteOptions = new() { Indented = true };

    /// <summary>
    /// Parses a state file. Returns null when <paramref name="version"/> is newer than this build
    /// understands. Within a version-1 file, single bad entries (an unknown pinned type, a non-string
    /// appId, an unparseable date) are skipped; the <see cref="StartState"/> constructor then drops
    /// invalid values and cleans up the pinned list.
    /// </summary>
    /// <exception cref="JsonException">
    /// Not JSON, not an object, no valid version, or a top-level property of the wrong type.
    /// </exception>
    public static StartState? Parse(byte[] json, out int version)
    {
        // A hand-edited file may start with a UTF-8 byte order mark, which the parser rejects.
        var start = json.AsSpan().StartsWith((ReadOnlySpan<byte>)[0xEF, 0xBB, 0xBF]) ? 3 : 0;
        using var document = JsonDocument.Parse(json.AsMemory(start), ReadOptions);
        var root = document.RootElement;
        if (root.ValueKind != JsonValueKind.Object)
            throw new JsonException("state.json is not a JSON object.");
        if (!root.TryGetProperty("version", out var versionElement)
            || versionElement.ValueKind != JsonValueKind.Number
            || !versionElement.TryGetInt32(out version)
            || version < 1)
            throw new JsonException("state.json has no valid version.");
        if (version > CurrentVersion)
            return null;

        var pinned = new List<PinnedEntry>();
        if (Property(root, "pinned", JsonValueKind.Array) is { } pinnedArray)
        {
            foreach (var item in pinnedArray.EnumerateArray())
            {
                if (ReadEntry(item) is { } entry)
                    pinned.Add(entry);
            }
        }

        var renames = new List<KeyValuePair<string, string>>();
        if (Property(root, "renames", JsonValueKind.Object) is { } renamesObject)
        {
            foreach (var property in renamesObject.EnumerateObject())
            {
                if (property.Value.ValueKind == JsonValueKind.String)
                    renames.Add(new(property.Name, property.Value.GetString()!));
            }
        }

        var launched = Property(root, "launched", JsonValueKind.Array) is { } launchedArray
            ? Strings(launchedArray).ToList()
            : [];

        var dismissedNew = Property(root, "dismissedNew", JsonValueKind.Array) is { } dismissedArray
            ? Strings(dismissedArray).ToList()
            : [];

        return new StartState(pinned, renames, launched,
            Dates(Property(root, "firstSeen", JsonValueKind.Object)),
            Dates(Property(root, "missingSince", JsonValueKind.Object)),
            dismissedNew);
    }

    public static byte[] Serialize(StartState state)
    {
        using var stream = new MemoryStream();
        using (var writer = new Utf8JsonWriter(stream, WriteOptions))
        {
            writer.WriteStartObject();
            writer.WriteNumber("version", CurrentVersion);

            writer.WriteStartArray("pinned");
            foreach (var entry in state.Pinned)
            {
                writer.WriteStartObject();
                writer.WriteString("key", entry.Key.ToString("D"));
                switch (entry)
                {
                    case PinnedApp app:
                        writer.WriteString("type", "app");
                        writer.WriteString("appId", app.AppId);
                        break;
                    case PinnedFolder folder:
                        writer.WriteString("type", "folder");
                        writer.WriteString("name", folder.Name);
                        writer.WriteStartArray("items");
                        foreach (var appId in folder.Items)
                            writer.WriteStringValue(appId);
                        writer.WriteEndArray();
                        break;
                }

                writer.WriteEndObject();
            }

            writer.WriteEndArray();

            writer.WriteStartObject("renames");
            foreach (var (appId, name) in state.Renames.OrderBy(r => r.Key, StringComparer.Ordinal))
                writer.WriteString(appId, name);
            writer.WriteEndObject();

            writer.WriteStartArray("launched");
            foreach (var appId in state.Launched.Order(StringComparer.Ordinal))
                writer.WriteStringValue(appId);
            writer.WriteEndArray();

            writer.WriteStartArray("dismissedNew");
            foreach (var appId in state.DismissedNew.Order(StringComparer.Ordinal))
                writer.WriteStringValue(appId);
            writer.WriteEndArray();

            WriteDates(writer, "firstSeen", state.FirstSeen);
            WriteDates(writer, "missingSince", state.MissingSince);
            writer.WriteEndObject();
        }

        return stream.ToArray();
    }

    /// <summary>The property if present and of the expected kind; null if absent or JSON null.</summary>
    private static JsonElement? Property(JsonElement root, string name, JsonValueKind kind)
    {
        if (!root.TryGetProperty(name, out var value) || value.ValueKind == JsonValueKind.Null)
            return null;
        if (value.ValueKind != kind)
            throw new JsonException($"state.json: \"{name}\" is not a JSON {kind}.");
        return value;
    }

    private static PinnedEntry? ReadEntry(JsonElement item)
    {
        if (item.ValueKind != JsonValueKind.Object)
            return null;

        // A missing or invalid key becomes Guid.Empty, which cleanup replaces with a new key.
        var key = item.TryGetProperty("key", out var keyElement)
                  && keyElement.ValueKind == JsonValueKind.String
                  && Guid.TryParse(keyElement.GetString(), out var parsed)
            ? parsed
            : Guid.Empty;
        var type = item.TryGetProperty("type", out var typeElement) && typeElement.ValueKind == JsonValueKind.String
            ? typeElement.GetString()
            : null;

        if (type == "app")
        {
            return item.TryGetProperty("appId", out var appId) && appId.ValueKind == JsonValueKind.String
                ? new PinnedApp(key, appId.GetString()!)
                : null;
        }

        if (type == "folder")
        {
            if (!item.TryGetProperty("items", out var items) || items.ValueKind != JsonValueKind.Array)
                return null;
            var name = item.TryGetProperty("name", out var nameElement) && nameElement.ValueKind == JsonValueKind.String
                ? nameElement.GetString()!
                : PinnedFolder.DefaultName;
            // Folders can't contain folders: non-string items are dropped.
            return new PinnedFolder(key, name, Strings(items).ToList());
        }

        return null;
    }

    private static IEnumerable<string> Strings(JsonElement array) =>
        array.EnumerateArray().Where(e => e.ValueKind == JsonValueKind.String).Select(e => e.GetString()!);

    private static List<KeyValuePair<string, DateTimeOffset>> Dates(JsonElement? map)
    {
        var dates = new List<KeyValuePair<string, DateTimeOffset>>();
        if (map is not { } element)
            return dates;
        foreach (var property in element.EnumerateObject())
        {
            if (property.Value.ValueKind == JsonValueKind.String && property.Value.TryGetDateTimeOffset(out var date))
                dates.Add(new(property.Name, date));
        }

        return dates;
    }

    private static void WriteDates(Utf8JsonWriter writer, string name, IReadOnlyDictionary<string, DateTimeOffset> dates)
    {
        writer.WriteStartObject(name);
        foreach (var (appId, date) in dates.OrderBy(d => d.Key, StringComparer.Ordinal))
            writer.WriteString(appId, date.ToUniversalTime());
        writer.WriteEndObject();
    }
}
