using OttoStart.Host;

namespace OttoStart;

/// <summary>
/// Entry point. Handles the command-line switches and the single-instance check before any WPF start-up,
/// so a second launch (a click on the taskbar pin while Otto Start runs) signals and exits in a few
/// milliseconds of runtime start-up.
/// <list type="bullet">
/// <item><c>--register-startup</c> / <c>--unregister-startup</c>: write or remove the HKCU Run value
/// (DECISIONS 2026-10-13) and exit (code 0, or 1 on failure).</item>
/// <item><c>--icon-dump &lt;dir&gt; ...</c>: the step 6 debugging aid (see <see cref="App"/>).</item>
/// <item>No switch: the resident app, or signal the running one.</item>
/// </list>
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        var log = new Logger(Logger.DefaultPath);
        if (args.Length == 1 && args[0] is "--register-startup" or "--unregister-startup")
        {
            var registration = new StartupRegistration(new RegistryRunKey(), Environment.ProcessPath!);
            var ok = args[0] == "--register-startup" ? registration.Register(log) : registration.Unregister(log);
            return ok ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "--icon-dump")
            return RunApp(null, log);

        using var instance = SingleInstance.TryAcquire();
        if (instance is null)
        {
            log.Info("Already running: signalled the running instance, exiting");
            return 0;
        }

        return RunApp(instance, log);
    }

    private static int RunApp(SingleInstance? instance, Logger log)
    {
        var app = new App { Instance = instance, Log = log };
        // App.xaml has no content yet, so WPF generates no InitializeComponent. When App.xaml gets
        // resources (step 8 theme), call app.InitializeComponent() here, as the generated Main would.
        return app.Run();
    }
}
