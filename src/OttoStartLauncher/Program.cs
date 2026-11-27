using OttoStart.Host;

namespace OttoStartLauncher;

/// <summary>
/// Entry point of <c>OttoStartLauncher.exe</c>, the program Otto pins to the taskbar. It toggles the running Otto Start, or
/// starts <c>OttoStart.exe</c> from its own folder so that it opens the menu. No arguments; the exit code says what happened
/// (<see cref="Launcher"/>). Never throws.
/// </summary>
internal static class Program
{
    private static int Main()
    {
        try
        {
            return Launcher.Run(InstanceNames.DefaultPrefix, AppContext.BaseDirectory, Launcher.StartProcess, Launcher.CursorPosition,
                new Logger(Logger.DefaultPath));
        }
        catch (Exception)
        {
            return Launcher.Failed;
        }
    }
}
