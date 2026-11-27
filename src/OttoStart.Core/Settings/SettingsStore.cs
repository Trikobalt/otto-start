using System.Text.Json;

namespace OttoStart.Core.Settings;

/// <summary>
/// Loads and saves settings.json (default <c>%LOCALAPPDATA%\OttoStart\settings.json</c>, round 3 overrides #1; tests pass a
/// temp path). Same approach as <see cref="State.StateStore"/>, but simpler because losing a setting is cheap:
/// <list type="bullet">
/// <item><b>Load never throws.</b> A missing, unreadable or corrupt file gives the defaults; a field that is missing or of
/// the wrong type falls back to its default; numbers are clamped (<see cref="Settings.Clamped"/>). A corrupt file is left
/// in place until the next save replaces it. An I/O error reading the file disables saves for this store.</item>
/// <item><b>Saving is atomic:</b> temp file, flushed, then renamed over settings.json. Returns false on an I/O error
/// (the old file stays intact); never throws for I/O errors.</item>
/// </list>
/// </summary>
public sealed class SettingsStore
{
    private const int Version = 1;

    private static readonly JsonWriterOptions WriterOptions = new() { Indented = true };
    private bool _readOnly;

    public SettingsStore(string path) => FilePath = Path.GetFullPath(path);

    /// <summary><c>%LOCALAPPDATA%\OttoStart\settings.json</c>.</summary>
    public static string DefaultPath =>
        Path.Combine(DataFolder.Path, "settings.json");

    public string FilePath { get; }

    private string TempPath => FilePath + ".tmp";

    public Settings Load()
    {
        try
        {
            return Parse(File.ReadAllBytes(FilePath));
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return Settings.Default;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _readOnly = true;
            return Settings.Default;
        }
    }

    public bool Save(Settings settings)
    {
        if (_readOnly)
            return false;

        var json = Serialize(settings.Clamped());
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
            using (var stream = new FileStream(TempPath, FileMode.Create, FileAccess.Write, FileShare.None))
            {
                stream.Write(json);
                stream.Flush(flushToDisk: true);
            }

            File.Move(TempPath, FilePath, overwrite: true);
            return true;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                File.Delete(TempPath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                // A stale temp file is harmless: the next save recreates it.
            }

            return false;
        }
    }

    /// <summary>The settings in <paramref name="bytes"/>; the defaults for anything missing, invalid or corrupt.</summary>
    public static Settings Parse(byte[] bytes)
    {
        try
        {
            using var doc = JsonDocument.Parse(bytes);
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
                return Settings.Default;
            var d = Settings.Default;
            return new Settings
            {
                ReplaceStartButton = Bool(root, "replaceStartButton", d.ReplaceStartButton),
                StartAtSignIn = Bool(root, "startAtSignIn", d.StartAtSignIn),
                PinnedColumns = Int(root, "pinnedColumns", d.PinnedColumns),
                PinnedRowsMax = Int(root, "pinnedRowsMax", d.PinnedRowsMax),
                MenuHeightPercent = Int(root, "menuHeightPercent", d.MenuHeightPercent),
                Position = root.TryGetProperty("position", out var p) && p.ValueKind == JsonValueKind.String
                    ? p.GetString()?.ToLowerInvariant() switch
                    {
                        "center" => MenuPosition.Center,
                        "left" => MenuPosition.Left,
                        _ => d.Position,
                    }
                    : d.Position,
            }.Clamped();
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        {
            return Settings.Default;
        }
    }

    /// <summary>One line for the log.</summary>
    public static string Describe(Settings s) =>
        $"replaceStartButton {s.ReplaceStartButton}, startAtSignIn {s.StartAtSignIn}, columns {s.PinnedColumns}, rows {s.PinnedRowsMax}, " +
        $"height {s.MenuHeightPercent} %, position {s.Position}";

    public static byte[] Serialize(Settings settings)
    {
        using var stream = new MemoryStream();
        using (var w = new Utf8JsonWriter(stream, WriterOptions))
        {
            w.WriteStartObject();
            w.WriteNumber("version", Version);
            w.WriteBoolean("replaceStartButton", settings.ReplaceStartButton);
            w.WriteBoolean("startAtSignIn", settings.StartAtSignIn);
            w.WriteNumber("pinnedColumns", settings.PinnedColumns);
            w.WriteNumber("pinnedRowsMax", settings.PinnedRowsMax);
            w.WriteNumber("menuHeightPercent", settings.MenuHeightPercent);
            w.WriteString("position", settings.Position == MenuPosition.Center ? "center" : "left");
            w.WriteEndObject();
        }

        return stream.ToArray();
    }

    private static bool Bool(JsonElement root, string name, bool fallback) =>
        root.TryGetProperty(name, out var v) && v.ValueKind is JsonValueKind.True or JsonValueKind.False ? v.GetBoolean() : fallback;

    /// <summary>An integer property; a number with a fraction or beyond int range is rounded or capped (then clamped).</summary>
    private static int Int(JsonElement root, string name, int fallback)
    {
        if (!root.TryGetProperty(name, out var v) || v.ValueKind != JsonValueKind.Number)
            return fallback;
        if (v.TryGetInt32(out var i))
            return i;
        var d = v.GetDouble();
        return d >= int.MaxValue ? int.MaxValue : d <= int.MinValue ? int.MinValue : (int)Math.Round(d);
    }
}
