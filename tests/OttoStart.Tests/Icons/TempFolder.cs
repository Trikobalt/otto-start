using System.IO;

namespace OttoStart.Tests.Icons;

/// <summary>A unique folder under %TEMP%\OttoStartTests, deleted on dispose.</summary>
public sealed class TempFolder : IDisposable
{
    public TempFolder() =>
        Path = Directory.CreateDirectory(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "OttoStartTests",
            Guid.NewGuid().ToString("N"))).FullName;

    public string Path { get; }

    public void Dispose()
    {
        try
        {
            Directory.Delete(Path, recursive: true);
        }
        catch (IOException)
        {
        }
    }
}
