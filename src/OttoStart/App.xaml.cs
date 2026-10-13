using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using OttoStart.Host;
using OttoStart.Icons;

namespace OttoStart;

public partial class App : Application
{
    /// <summary>Set by <see cref="Program"/>: this process is the single running instance (null for --icon-dump).</summary>
    internal SingleInstance? Instance { get; init; }

    internal Logger Log { get; init; } = new(Logger.DefaultPath);

    /// <summary>The resident host (null for --icon-dump). Step 8 attaches the panel to it.</summary>
    internal ResidentHost? Host { get; private set; }

    protected override async void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        ShutdownMode = ShutdownMode.OnExplicitShutdown;

        // Hidden debugging aid: --icon-dump <dir> [--scale <dpi scale>] [--workers <n>] writes every app
        // icon as PNG (see IconDump) and exits.
        if (e.Args.Length >= 2 && e.Args[0] == "--icon-dump")
        {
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

        if (Instance is null)
        {
            Shutdown(1);
            return;
        }

        // No window yet: the panel arrives in step 8. The app lives in the tray until Exit.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled exception (terminating)", args.ExceptionObject as Exception);

        Host = new ResidentHost(Dispatcher, Instance, Log);
        Host.ExitRequested += () => Shutdown(0);
        Host.ToggleRequested += () => { /* step 8: show or hide the panel */ };
        Host.Start();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Host?.Dispose();
        base.OnExit(e);
    }

    /// <summary>A bug in a handler must not end the resident app: log it and keep running.</summary>
    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        Log.Error("Unhandled exception on the UI thread", e.Exception);
        e.Handled = true;
    }

    private static string? Option(string[] args, string name)
    {
        var i = Array.IndexOf(args, name);
        return i >= 0 && i + 1 < args.Length ? args[i + 1] : null;
    }
}
