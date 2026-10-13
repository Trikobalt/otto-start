using System.Globalization;
using System.IO;
using System.Security.AccessControl;
using System.Text;

namespace OttoStart.Host;

/// <summary>
/// Tiny append-only log (default <c>%LOCALAPPDATA%\OttoStart\log.txt</c>). One line per entry with a
/// local timestamp and the process id. When the file reaches <see cref="MaxBytes"/> it is renamed to
/// <c>log.1.txt</c> (replacing the previous one) and a new file is started. Thread-safe; never throws.
/// </summary>
public sealed class Logger
{
    /// <summary>Roll-over size: 1 MB.</summary>
    public const long DefaultMaxBytes = 1024 * 1024;

    private readonly object _lock = new();
    private readonly int _pid = Environment.ProcessId;

    public Logger(string path, long maxBytes = DefaultMaxBytes)
    {
        FilePath = path;
        MaxBytes = maxBytes;
    }

    public static string DefaultPath =>
        Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "OttoStart", "log.txt");

    public string FilePath { get; }

    public long MaxBytes { get; }

    /// <summary>The rolled-over file: <c>log.1.txt</c> next to <c>log.txt</c>.</summary>
    public string RolledPath =>
        Path.Combine(Path.GetDirectoryName(FilePath) ?? "", Path.GetFileNameWithoutExtension(FilePath) + ".1" + Path.GetExtension(FilePath));

    public void Info(string message) => Write("INFO", message);

    public void Warn(string message) => Write("WARN", message);

    /// <summary>Logs an error; the exception is written in full (type, message, HRESULT, stack, inner exceptions).</summary>
    public void Error(string message, Exception? exception = null) =>
        Write("ERROR", exception is null ? message : $"{message}: {exception}");

    private void Write(string level, string message)
    {
        try
        {
            var line = string.Create(CultureInfo.InvariantCulture,
                $"{DateTimeOffset.Now:yyyy-MM-dd HH:mm:ss.fff zzz} [{_pid}] {level} {message}{Environment.NewLine}");
            var bytes = Encoding.UTF8.GetBytes(line);
            lock (_lock)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(FilePath))!);
                RollIfFull(bytes.Length);
                // Append-only access: Windows then writes every block at the current end of the file, so
                // another Otto Start process (a second instance) logging at the same moment can't
                // overwrite this line. FileShare.ReadWrite | Delete: the file can be read or rolled while open.
                using var stream = new FileInfo(FilePath).Create(FileMode.OpenOrCreate, FileSystemRights.AppendData,
                    FileShare.ReadWrite | FileShare.Delete, 4096, FileOptions.None, null);
                stream.Write(bytes);
            }
        }
        catch (Exception)
        {
            // Logging must never take the app down.
        }
    }

    private void RollIfFull(int incoming)
    {
        try
        {
            var info = new FileInfo(FilePath);
            if (info.Exists && info.Length > 0 && info.Length + incoming > MaxBytes)
                File.Move(FilePath, RolledPath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Keep appending to the current file; the next write tries again.
        }
    }
}
