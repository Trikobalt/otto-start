using System.Globalization;
using System.Runtime.InteropServices;
using System.Text;
using OttoStart.Core.Interop;

namespace OttoStart.Core.Inventory;

/// <summary>Reads .lnk and .url files. Read-only: never resolves, saves, or touches the file.</summary>
internal static class ShortcutReader
{
    private const int BufferSize = 4096;

    /// <summary>Reads a .lnk file; null if it is missing, locked, or corrupt.</summary>
    public static ShortcutInfo? ReadLink(string path)
    {
        object? link = null;
        try
        {
            link = new ShellLink();
            ((System.Runtime.InteropServices.ComTypes.IPersistFile)link).Load(path, (int)ShellNative.StgmRead);
            var shellLink = (IShellLinkW)link;

            ((IShellLinkDataList)link).GetFlags(out var flags);
            var advertised = (flags & ShellNative.SldfHasDarwinId) != 0;

            // An advertised (MSI) shortcut's "path" is the installer's icon file, not the app,
            // so it never counts as a target.
            string? target = null;
            if (!advertised)
            {
                var buffer = new StringBuilder(BufferSize);
                shellLink.GetPath(buffer, buffer.Capacity, IntPtr.Zero, 0);
                target = NullIfEmpty(buffer.ToString());

                // No path and no shell item (e.g. a zero-byte file loads as an empty link):
                // nothing to launch. Shell-item links such as "This PC" have an ID list but no path.
                if (target is null && !HasIdList(shellLink))
                    return null;
            }

            var args = new StringBuilder(BufferSize);
            shellLink.GetArguments(args, args.Capacity);

            var icon = new StringBuilder(BufferSize);
            shellLink.GetIconLocation(icon, icon.Capacity, out var iconIndex);
            var iconPath = NullIfEmpty(icon.ToString());

            return new ShortcutInfo(
                target,
                NullIfEmpty(args.ToString().Trim()),
                Url: null,
                iconPath is null ? null : Environment.ExpandEnvironmentVariables(iconPath),
                iconIndex,
                advertised,
                ReadAppUserModelId(link));
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException or InvalidCastException)
        {
            return null;
        }
        finally
        {
            if (link is not null)
                Marshal.FinalReleaseComObject(link);
        }
    }

    /// <summary>Reads a .url internet shortcut; null if unreadable or it has no URL.</summary>
    public static ShortcutInfo? ReadUrl(string path)
    {
        string[] lines;
        try
        {
            lines = File.ReadAllLines(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return null;
        }

        string? url = null, iconFile = null;
        var iconIndex = 0;
        var inSection = false;
        foreach (var raw in lines)
        {
            var line = raw.Trim();
            if (line.StartsWith('['))
            {
                inSection = line.Equals("[InternetShortcut]", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            var eq = line.IndexOf('=');
            if (!inSection || eq <= 0)
                continue;

            var key = line[..eq].Trim();
            var value = line[(eq + 1)..].Trim();
            if (key.Equals("URL", StringComparison.OrdinalIgnoreCase))
                url ??= NullIfEmpty(value);
            else if (key.Equals("IconFile", StringComparison.OrdinalIgnoreCase))
                iconFile ??= NullIfEmpty(value);
            else if (key.Equals("IconIndex", StringComparison.OrdinalIgnoreCase) &&
                     int.TryParse(value, CultureInfo.InvariantCulture, out var index))
                iconIndex = index;
        }

        if (url is null)
            return null;

        return new ShortcutInfo(
            TargetPath: null,
            Arguments: null,
            url,
            iconFile is null ? null : Environment.ExpandEnvironmentVariables(iconFile),
            iconIndex,
            IsAdvertised: false);
    }

    /// <summary>
    /// The shell's display name for a file or folder. Honors desktop.ini localized names
    /// (e.g. dfrgui.lnk shows as "Defragment and Optimize Drives") and hides the extension.
    /// Returns <paramref name="fallback"/> if the shell cannot name the path (missing, renamed,
    /// inaccessible, or a name the shell parses differently, such as a trailing space).
    /// </summary>
    public static string GetDisplayName(string path, string fallback)
    {
        IShellItem? item = null;
        try
        {
            var iid = ShellNative.IShellItemGuid;
            ShellNative.SHCreateItemFromParsingName(path, IntPtr.Zero, ref iid, out item);
            item.GetDisplayName(ShellNative.SigdnNormalDisplay, out var namePtr);
            try
            {
                var name = Marshal.PtrToStringUni(namePtr);
                if (!string.IsNullOrWhiteSpace(name))
                    return name;
            }
            finally
            {
                Marshal.FreeCoTaskMem(namePtr);
            }
        }
        catch (Exception ex) when (ex is COMException or ArgumentException or IOException or UnauthorizedAccessException)
        {
            // Use the fallback.
        }
        finally
        {
            if (item is not null)
                Marshal.FinalReleaseComObject(item);
        }

        return fallback;
    }

    /// <summary>
    /// The link's System.AppUserModel.ID property, or null if it has none. Read through the loaded
    /// link's <see cref="IPropertyStore"/>; only GetValue is called, never SetValue or Commit.
    /// </summary>
    private static string? ReadAppUserModelId(object link)
    {
        if (link is not IPropertyStore store)
            return null;

        var key = PropertyKey.AppUserModelId;
        try
        {
            store.GetValue(ref key, out var value);
            try
            {
                var id = value.AsString()?.Trim();
                return string.IsNullOrEmpty(id) ? null : id;
            }
            finally
            {
                ShellNative.PropVariantClear(ref value);
            }
        }
        catch (COMException)
        {
            // No property store data; the link is still usable without an AUMID.
            return null;
        }
    }

    private static bool HasIdList(IShellLinkW link)
    {
        link.GetIDList(out var pidl);
        if (pidl == IntPtr.Zero)
            return false;
        Marshal.FreeCoTaskMem(pidl);
        return true;
    }

    private static string? NullIfEmpty(string value) => value.Length == 0 ? null : value;
}
