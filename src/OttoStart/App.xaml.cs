using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using OttoStart.Host;
using OttoStart.Icons;
using OttoStart.Panel;

namespace OttoStart;

public partial class App : Application
{
    /// <summary>Set by <see cref="Program"/>: this process is the single running instance (null for --icon-dump).</summary>
    internal SingleInstance? Instance { get; init; }

    internal Logger Log { get; init; } = new(Logger.DefaultPath);

    /// <summary>The resident host (null for --icon-dump).</summary>
    internal ResidentHost? Host { get; private set; }

    /// <summary>The menu panel, created hidden at start-up and toggled by the host (null for --icon-dump).</summary>
    internal PanelController? Panel { get; private set; }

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

        // The app lives in the tray until Exit; the panel window is created now (hidden) and only toggled.
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            Log.Error("Unhandled exception (terminating)", args.ExceptionObject as Exception);

        Host = new ResidentHost(Dispatcher, Instance, Log);
        Host.ExitRequested += () =>
        {
            Panel?.Dispose();
            Shutdown(0);
        };
        Host.Start();

        // After Host.Start (its session-end guard subclasses the WPF windows that exist at that point, and the
        // panel's windows need none of that). A signal that arrives meanwhile is queued on this dispatcher and
        // handled after OnStartup returns, by which time the handler is attached.
        var host = Host;
        Panel = new PanelController(host.ToggleGuard, Log, () => host.LastSignalTimestamp);
        Host.ToggleRequested += Panel.Toggle;
        Panel.WarmUp();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Panel?.Dispose();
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
