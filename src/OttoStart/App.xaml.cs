using System.Globalization;
using System.IO;
using System.Windows;
using OttoStart.Icons;

namespace OttoStart;

public partial class App : Application
{
    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        // Hidden debugging aid: --icon-dump <dir> [--scale <dpi scale>] [--workers <n>] writes every app
        // icon as PNG (see IconDump) and exits.
        if (e.Args.Length >= 2 && e.Args[0] == "--icon-dump")
        {
            ShutdownMode = ShutdownMode.OnExplicitShutdown;
            var dir = e.Args[1];
            var exitCode = 0;
            try
            {
                var scale = double.Parse(Option(e.Args, "--scale") ?? "1", CultureInfo.InvariantCulture);
                var workers = Option(e.Args, "--workers") is { } w
                    ? int.Parse(w, CultureInfo.InvariantCulture)
                    : IconCache.DefaultWorkerCount;
                await IconDump.RunAsync(dir, scale, workers);
            }
            catch (Exception ex)
            {
                exitCode = 1;
                try
                {
                    Directory.CreateDirectory(dir);
                    File.WriteAllText(Path.Combine(dir, "error.txt"), ex.ToString());
                }
                catch (Exception) { }
            }

            Shutdown(exitCode);
            return;
        }

        new MainWindow().Show();
    }

    private static string? Option(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
