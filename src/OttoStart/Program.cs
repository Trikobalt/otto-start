using System.Diagnostics;
using System.Security;
using System.Security.Principal;
using System.Windows;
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
/// <item><c>--open-menu [x,y]</c> (<see cref="OpenMenuSwitch"/>, only the taskbar launcher passes it): as no switch, and the
/// resident app opens the menu once ready. If Otto Start is already running, the signal toggles it as usual.</item>
/// </list>
/// </summary>
public static class Program
{
    [STAThread]
    public static int Main(string[] args)
    {
        using (var identity = WindowsIdentity.GetCurrent())
        {
            if (new WindowsPrincipal(identity).IsInRole(WindowsBuiltInRole.Administrator))
            {
                MessageBox.Show("Otto Start should not be run as administrator; start it normally.", "Otto Start",
                    MessageBoxButton.OK, MessageBoxImage.Warning);
                return 1;
            }
        }

        // Apps launched from the menu inherit this process's working folder when their shortcut has no "Start in".
        // Started by the launcher it is the install folder, which those apps would then keep open (and block upgrades).
        UseNeutralWorkingFolder();

        var log = new Logger(Logger.DefaultPath);
        if (args.Length == 1 && args[0] is "--register-startup" or "--unregister-startup")
        {
            var registration = new StartupRegistration(new RegistryRunKey(), Environment.ProcessPath!);
            var ok = args[0] == "--register-startup" ? registration.Register(log) : registration.Unregister(log);
            return ok ? 0 : 1;
        }

        if (args.Length >= 1 && args[0] == "--icon-dump")
            return RunApp(null, log);

        SingleInstance? acquired;
        try
        {
            acquired = SingleInstance.TryAcquire();
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or SecurityException)
        {
            log.Error("Access denied to Otto Start's single-instance objects", ex);
            return 1;
        }

        using var instance = acquired;
        if (instance is null)
        {
            // How long this process took from creation to the signal: part of the click-to-panel latency.
            log.Info($"Already running: signalled the running instance {ProcessAge()} ms after this process started, exiting");
            return 0;
        }

        // Read first: what had the foreground when the pin was clicked (StartupOpen skips the open if that changes).
        var foreground = Interop.NativeMethods.GetForegroundWindow();
        var openMenu = OpenMenuSwitch.TryParse(args, out var openAt);
        if (openMenu)
            log.Info($"Started by the launcher: the menu opens once ready{(openAt is { } p ? $" (click at {p.X},{p.Y})" : "")}");
        return RunApp(instance, log, openMenu, openAt, foreground);
    }

    private static int RunApp(SingleInstance? instance, Logger log, bool openMenu = false, (int X, int Y)? openAt = null,
        IntPtr foreground = default)
    {
        var app = new App { Instance = instance, Log = log, OpenMenuOnStart = openMenu, OpenMenuAt = openAt, ForegroundAtStart = foreground };
        // Loads App.xaml's resources (the theme), as WPF's generated Main would.
        app.InitializeComponent();
        return app.Run();
    }

    private static string ProcessAge()
    {
        try
        {
            using var self = Process.GetCurrentProcess();
            return ((DateTime.Now - self.StartTime).TotalMilliseconds).ToString("0");
        }
        catch (Exception e) when (e is InvalidOperationException or System.ComponentModel.Win32Exception or NotSupportedException)
        {
            return "?";
        }
    }

    /// <summary>Work from the user's profile folder (like a shortcut's default), never from the install folder.</summary>
    private static void UseNeutralWorkingFolder()
    {
        try
        {
            var profile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            if (System.IO.Directory.Exists(profile))
            {
                Environment.CurrentDirectory = profile;
            }
        }
        catch (Exception e) when (e is System.IO.IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            // Keep the inherited folder: only a later upgrade is affected.
        }
    }
}
