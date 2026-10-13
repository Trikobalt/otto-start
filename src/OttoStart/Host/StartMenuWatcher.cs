using System.IO;

namespace OttoStart.Host;

/// <summary>
/// Watches the Start Menu roots (recursively) and calls <c>onChange</c> for any change that can affect
/// the inventory: a .lnk/.url created, deleted, renamed or rewritten, or a folder created, deleted or
/// renamed. Callbacks come on thread-pool threads, possibly many per user action; the owner debounces.
/// A watcher error (buffer overflow, root gone, network) also calls <c>onChange</c>, since events may
/// have been lost and only a full re-scan is safe; after a non-overflow error the watcher is restarted.
/// A root that doesn't exist is not watched (logged). Read-only, like everything else here.
/// </summary>
public sealed class StartMenuWatcher : IDisposable
{
    private readonly List<FileSystemWatcher> _watchers = [];
    private readonly Action _onChange;
    private readonly Logger _log;
    private bool _disposed;

    public StartMenuWatcher(IEnumerable<string> roots, Action onChange, Logger log)
    {
        _onChange = onChange;
        _log = log;
        foreach (var root in roots)
        {
            if (string.IsNullOrWhiteSpace(root) || !Directory.Exists(root))
            {
                _log.Warn($"Start Menu root not watched (missing): \"{root}\"");
                continue;
            }

            try
            {
                var watcher = new FileSystemWatcher(root)
                {
                    IncludeSubdirectories = true,
                    NotifyFilter = NotifyFilters.FileName | NotifyFilters.DirectoryName | NotifyFilters.LastWrite,
                    InternalBufferSize = 64 * 1024,
                };
                watcher.Created += OnEvent;
                watcher.Deleted += OnEvent;
                watcher.Changed += OnEvent;
                watcher.Renamed += OnEvent;
                watcher.Error += OnError;
                watcher.EnableRaisingEvents = true;
                _watchers.Add(watcher);
            }
            catch (Exception ex) when (ex is IOException or ArgumentException or UnauthorizedAccessException)
            {
                _log.Error($"Cannot watch \"{root}\"", ex);
            }
        }
    }

    /// <summary>The roots actually being watched.</summary>
    public IReadOnlyList<string> WatchedRoots => _watchers.Select(w => w.Path).ToList();

    /// <summary>
    /// Whether an event can change the inventory. Shortcut files (.lnk, .url) always; for Created and
    /// Renamed, also a path that is now a folder (a folder of shortcuts copied or moved in arrives as one
    /// event). Deleted (and the old name of a rename) can't be checked any more, so anything that is not a
    /// plain other file type counts, since it may have been a folder. Changed only for shortcut files
    /// (a folder's Changed just echoes changes to its files).
    /// </summary>
    public static bool IsRelevant(WatcherChangeTypes change, string path, string? oldPath, Func<string, bool> isDirectory)
    {
        if (IsShortcut(path) || (oldPath is not null && IsShortcut(oldPath)))
            return true;
        return change switch
        {
            WatcherChangeTypes.Changed => false,
            WatcherChangeTypes.Created => isDirectory(path),
            WatcherChangeTypes.Renamed => isDirectory(path) || MayBeFolder(oldPath),
            WatcherChangeTypes.Deleted => MayBeFolder(path),
            _ => false,
        };
    }

    public void Dispose()
    {
        _disposed = true;
        foreach (var watcher in _watchers)
        {
            watcher.EnableRaisingEvents = false;
            watcher.Dispose();
        }

        _watchers.Clear();
    }

    private static bool IsShortcut(string path) =>
        path.EndsWith(".lnk", StringComparison.OrdinalIgnoreCase) || path.EndsWith(".url", StringComparison.OrdinalIgnoreCase);

    /// <summary>A deleted path we can no longer look at: a folder unless it has a known non-shortcut file extension.</summary>
    private static bool MayBeFolder(string? path) =>
        path is not null && !IgnoredExtensions.Contains(Path.GetExtension(path));

    /// <summary>File types that are common in Start Menu folders but are never apps.</summary>
    private static readonly HashSet<string> IgnoredExtensions = new(StringComparer.OrdinalIgnoreCase)
    {
        ".ini", ".tmp", ".txt", ".pdf", ".chm", ".exe", ".appref-ms", ".htm", ".html", ".ico",
    };

    private void OnEvent(object sender, FileSystemEventArgs e)
    {
        if (_disposed)
            return;
        var oldPath = (e as RenamedEventArgs)?.OldFullPath;
        if (IsRelevant(e.ChangeType, e.FullPath, oldPath, Directory.Exists))
            _onChange();
    }

    private void OnError(object sender, ErrorEventArgs e)
    {
        if (_disposed)
            return;
        var watcher = (FileSystemWatcher)sender;
        var ex = e.GetException();
        if (ex is InternalBufferOverflowException)
        {
            _log.Warn($"Watcher buffer overflow on \"{watcher.Path}\"; full re-scan");
        }
        else
        {
            _log.Error($"Watcher error on \"{watcher.Path}\"; restarting it and re-scanning", ex);
            try
            {
                watcher.EnableRaisingEvents = false;
                watcher.EnableRaisingEvents = true;
            }
            catch (Exception restart) when (restart is IOException or ArgumentException or UnauthorizedAccessException
                                                or ObjectDisposedException)
            {
                _log.Error($"Watcher on \"{watcher.Path}\" could not be restarted", restart);
            }
        }

        _onChange();
    }
}
