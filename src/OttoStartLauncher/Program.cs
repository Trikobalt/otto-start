using OttoStart.Host;

namespace OttoStartLauncher;

/// <summary>
/// Entry point of <c>OttoStartLauncher.exe</c>, the program Otto pins to the taskbar. It toggles the running Otto Start, or
/// starts <c>OttoStart.exe</c> from its own folder. No arguments; the exit code says what happened
/// (<see cref="Launcher"/>). Never throws.
/// </summary>
internal static class Program
{
    private static int Main()
    {
        try
        {
            return Launcher.Run(InstanceNames.DefaultPrefix, AppContext.BaseDirectory, Launcher.StartProcess);
        }
        catch (Exception)
        {
            return Launcher.Failed;
        }
    }
}
