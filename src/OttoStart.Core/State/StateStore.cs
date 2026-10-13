using System.Text.Json;

namespace OttoStart.Core.State;

/// <summary>
/// Loads and saves state.json (default <c>%LOCALAPPDATA%\OttoStart\state.json</c>; tests pass a temp
/// path). Same threading rule as <see cref="StartState"/>: call from the UI thread.
/// <list type="bullet">
/// <item><b>Load never throws.</b> A missing file is empty state. A corrupt file, or one written by a
/// newer version, is moved aside as <c>state.json.bad-&lt;UTC timestamp&gt;</c> and the state starts
/// empty, so the next save cannot overwrite it silently. If state.json is missing but
/// <c>state.json.tmp</c> (a save that was interrupted before its final rename) parses, the state is
/// recovered from it.</item>
/// <item><b>A locked file is retried</b> a few times (about 1 s in all). If it still can't be read,
/// or a bad file can't be moved aside, the result is <see cref="StateLoadStatus.Unreadable"/> and
/// saving stays disabled (<see cref="CanSave"/>) until a later <see cref="Load"/> reads the file:
/// only a file that has been read may be overwritten. The app should call <see cref="Load"/> again
/// later (e.g. when a save returns false while <see cref="CanSave"/> is false, or when the menu
/// opens) and adopt the returned state once it is no longer Unreadable; changes made to the empty
/// placeholder state in the meantime are dropped in favour of the file's contents.</item>
/// <item><b>Saving is atomic.</b> The JSON is written to <c>state.json.tmp</c> and flushed, then
/// renamed over state.json in one step (<see cref="File.Move(string, string, bool)"/>, i.e.
/// <c>MoveFileEx(MOVEFILE_REPLACE_EXISTING)</c>). On failure the old file is intact, and the temp
/// file is deleted only while state.json exists, so the only copy is never deleted.</item>
/// </list>
/// </summary>
public sealed class StateStore
{
    private const int ReadAttempts = 5;

    private readonly TimeProvider _clock;
    private bool _saveDisabled;

    /// <param name="path">The state file.</param>
    /// <param name="clock">Names backups; defaults to the system clock.</param>
    public StateStore(string path, TimeProvider? clock = null)
    {
        FilePath = Path.GetFullPath(path);
        _clock = clock ?? TimeProvider.System;
    }

    /// <summary><c>%LOCALAPPDATA%\OttoStart\state.json</c> (overrides #7).</summary>
    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OttoStart", "state.json");

    public string FilePath { get; }

    private string TempPath => FilePath + ".tmp";

    /// <summary>Pause between attempts to read a locked file (tests shorten it).</summary>
    internal TimeSpan RetryDelay { get; init; } = TimeSpan.FromMilliseconds(250);

    /// <summary>
    /// False while the last <see cref="Load"/> returned <see cref="StateLoadStatus.Unreadable"/>: the
    /// existing file has not been read (or could not be moved aside), so it must not be overwritten.
    /// </summary>
    public bool CanSave => !_saveDisabled;

    public StateLoadResult Load()
    {
        var result = LoadOnce();
        for (var attempt = 1; result.Status == StateLoadStatus.Unreadable && attempt < ReadAttempts; attempt++)
        {
            Thread.Sleep(RetryDelay);
            result = LoadOnce();
        }

        _saveDisabled = result.Status == StateLoadStatus.Unreadable;
        return result;
    }

    /// <summary>
    /// Writes the state atomically. Returns false (and leaves the old file intact) if the write
    /// failed or saving is disabled (<see cref="CanSave"/>); it never throws for I/O errors.
    /// </summary>
    public bool Save(StartState state)
    {
        if (_saveDisabled)
            return false;

        var json = StateJson.Serialize(state);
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
            // Never delete the temp file if it might be the only copy.
            if (File.Exists(FilePath))
                TryDelete(TempPath);
            return false;
        }
    }

    private StateLoadResult LoadOnce()
    {
        byte[] bytes;
        try
        {
            bytes = File.ReadAllBytes(FilePath);
        }
        catch (Exception ex) when (ex is FileNotFoundException or DirectoryNotFoundException)
        {
            return RecoverFromTemp() ?? new StateLoadResult(new StartState(), StateLoadStatus.Missing);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Locked or denied: we don't know what is in it, so it must not be overwritten.
            return new StateLoadResult(new StartState(), StateLoadStatus.Unreadable);
        }

        var (state, problem) = Parse(bytes);
        if (state is not null)
            return new StateLoadResult(state, StateLoadStatus.Loaded);

        try
        {
            var backup = BackupPath();
            File.Move(FilePath, backup);
            return new StateLoadResult(new StartState(), problem, backup);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return new StateLoadResult(new StartState(), StateLoadStatus.Unreadable);
        }
    }

    /// <summary>
    /// state.json is missing: a save may have been interrupted after writing the temp file. Use it if
    /// it parses (and move it into place); otherwise ignore it (the next save overwrites it).
    /// </summary>
    private StateLoadResult? RecoverFromTemp()
    {
        try
        {
            if (Parse(File.ReadAllBytes(TempPath)).State is not { } state)
                return null;
            try
            {
                File.Move(TempPath, FilePath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // The state is in memory; the next save writes state.json.
            }

            return new StateLoadResult(state, StateLoadStatus.RecoveredFromTemp);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    /// <summary>The state, or null and why not (corrupt or newer version).</summary>
    private static (StartState? State, StateLoadStatus Problem) Parse(byte[] bytes)
    {
        try
        {
            return StateJson.Parse(bytes, out _) is { } state
                ? (state, StateLoadStatus.Loaded)
                : (null, StateLoadStatus.NewerVersion);
        }
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or ArgumentException)
        {
            // InvalidOperationException: a string the parser can't decode (e.g. an escaped lone
            // surrogate); ArgumentException covers decoder failures.
            return (null, StateLoadStatus.Corrupt);
        }
    }

    private string BackupPath()
    {
        var stem = $"{FilePath}.bad-{_clock.GetUtcNow():yyyyMMdd-HHmmss}";
        var path = stem;
        for (var n = 2; File.Exists(path); n++)
            path = $"{stem}-{n}";
        return path;
    }

    private static void TryDelete(string path)
    {
        try
        {
            File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A stale temp file is harmless: the next save recreates it.
        }
    }
}
