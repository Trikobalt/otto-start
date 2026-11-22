using System.Drawing;
using Forms = System.Windows.Forms;

namespace OttoStart.Host;

/// <summary>
/// The notification-area icon with "Settings..." and "Exit" items (DECISIONS 2026-10-12 "Quit via system tray icon").
/// WinForms <see cref="Forms.NotifyIcon"/>: part of the Windows Desktop runtime we already ship with,
/// no extra package. Its messages are pumped by the WPF dispatcher. Create and dispose on the UI thread;
/// dispose removes the icon from the tray at once.
/// </summary>
public sealed class TrayIcon : IDisposable
{
    private readonly Forms.NotifyIcon _icon;
    private readonly Forms.ContextMenuStrip _menu;
    private readonly Icon? _ownedIcon;

    public TrayIcon(Action onSettings, Action onExit)
    {
        _menu = new Forms.ContextMenuStrip();
        _menu.Items.Add("Settings…", null, (_, _) => onSettings());
        _menu.Items.Add("Exit", null, (_, _) => onExit());
        _ownedIcon = Environment.ProcessPath is { } exe ? TryExtractIcon(exe) : null;
        _icon = new Forms.NotifyIcon
        {
            Icon = _ownedIcon ?? SystemIcons.Application,
            Text = "Otto Start",
            ContextMenuStrip = _menu,
            Visible = true,
        };
    }

    public void Dispose()
    {
        _icon.Visible = false;
        _icon.Dispose();
        _menu.Dispose();
        _ownedIcon?.Dispose();
    }

    private static Icon? TryExtractIcon(string path)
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
}
