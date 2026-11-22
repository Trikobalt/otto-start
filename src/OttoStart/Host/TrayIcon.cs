using System.Drawing;
using System.Runtime.InteropServices;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace OttoStart.Host;

/// <summary>
/// The notification-area icon with "Settings..." and "Exit" items (DECISIONS 2026-10-12 "Quit via system tray icon").
/// WinForms <see cref="Forms.NotifyIcon"/>: part of the Windows Desktop runtime we already ship with,
/// no extra package. Its messages are pumped by the WPF dispatcher. Create and dispose on the UI thread;
/// dispose removes the icon from the tray at once.
/// <para>The glyph follows the taskbar (icons handoff 2026-11-22): white on a dark taskbar, dark on a light one,
/// loaded at the system small-icon size so Windows uses the frame drawn for it. <see cref="Refresh"/> re-checks
/// both (the host calls it on theme, high-contrast and display changes).</para>
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private const string PersonalizeKey = @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize";

    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu;
    private Icon? _ownedIcon;
    private (bool Light, int Size) _current;

    public TrayIcon(Action onSettings, Action onExit)
    {
        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add("Settings…", null, (_, _) => onSettings());
        _menu.Items.Add("Exit", null, (_, _) => onExit());
        _current = (LightTaskbar(), SmallIconSize());
        _ownedIcon = TryLoad(_current.Light, _current.Size);
        _icon = new Forms.NotifyIcon
        {
            Icon = _ownedIcon ?? SystemIcons.Application,
            Text = "Otto Start",
            ContextMenuStrip = _menu,
            Visible = true,
        };
    }

    /// <summary>Swaps the icon if the taskbar's light/dark look or the small-icon size changed.</summary>
    public void Refresh()
    {
        var wanted = (LightTaskbar(), SmallIconSize());
        if (wanted == _current)
        {
            return;
        }

        var next = TryLoad(wanted.Item1, wanted.Item2);
        if (next is null)
        {
            return;
        }

        _icon.Icon = next;
        _ownedIcon?.Dispose();
        _ownedIcon = next;
        _current = wanted;
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _ownedIcon?.Dispose();
    }

    /// <summary>
    /// True when the taskbar is light, so the tray needs the dark glyph. In high contrast the theme's window colour
    /// decides; otherwise <c>SystemUsesLightTheme</c> (missing = dark taskbar).
    /// </summary>
    internal static bool LightTaskbar()
    {
        if (System.Windows.SystemParameters.HighContrast)
        {
            var c = System.Windows.SystemColors.WindowColor;
            return (0.2126 * c.R) + (0.7152 * c.G) + (0.0722 * c.B) > 128;
        }

        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(PersonalizeKey);
            return key?.GetValue("SystemUsesLightTheme") is int value && value == 1;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>The tray's icon size: the small-icon metric at the system DPI (16 at 100 %, 20 at 125 %, ...).</summary>
    private static int SmallIconSize()
    {
        try
        {
            var size = GetSystemMetricsForDpi(SmCxSmIcon, GetDpiForSystem());
            return size > 0 ? size : 16;
        }
        catch (Exception)
        {
            return 16;
        }
    }

    /// <summary>Light taskbar = dark glyph file, and the other way round.</summary>
    internal static string ResourceName(bool lightTaskbar) =>
        lightTaskbar ? "Assets/OttoStart-tray-dark.ico" : "Assets/OttoStart-tray-light.ico";

    internal static Icon? TryLoad(bool lightTaskbar, int size)
    {
        try
        {
            var info = System.Windows.Application.GetResourceStream(
                new Uri($"pack://application:,,,/OttoStart;component/{ResourceName(lightTaskbar)}", UriKind.Absolute));
            if (info is null)
            {
                return null;
            }

            using var stream = info.Stream;
            return new Icon(stream, new Size(size, size));
        }
        catch (Exception)
        {
            return Environment.ProcessPath is { } exe ? TryExtract(exe) : null;
        }
    }

    private static Icon? TryExtract(string path)
    {
        try
        {
            return Icon.ExtractAssociatedIcon(path);
        }
        catch (Exception)
        {
            return null;
        }
    }

    private const int SmCxSmIcon = 49;

    [DllImport("user32.dll")]
    private static extern int GetSystemMetricsForDpi(int index, uint dpi);

    [DllImport("user32.dll")]
    private static extern uint GetDpiForSystem();
}
