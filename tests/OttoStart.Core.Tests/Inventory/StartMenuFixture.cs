using System.Runtime.InteropServices;
using System.Runtime.InteropServices.ComTypes;
using System.Text;
using OttoStart.Core.Interop;

namespace OttoStart.Core.Tests.Inventory;

/// <summary>Two fake Start Menu roots plus a targets folder in a temp dir, deleted on dispose.</summary>
public sealed class StartMenuFixture : IDisposable
{
    public StartMenuFixture()
    {
        Base = Path.Combine(Path.GetTempPath(), "OttoStartTests", Guid.NewGuid().ToString("N"));
        CommonRoot = Directory.CreateDirectory(Path.Combine(Base, "Common", "Programs")).FullName;
        UserRoot = Directory.CreateDirectory(Path.Combine(Base, "User", "Programs")).FullName;
        Targets = Directory.CreateDirectory(Path.Combine(Base, "Targets")).FullName;
    }

    /// <summary>Parsing name of "This PC": a shell item with no file-system path.</summary>
    public const string ThisPc = "::{20D04FE0-3AEA-1069-A2D8-08002B30309D}";

    public string Base { get; }
    public string CommonRoot { get; }
    public string UserRoot { get; }
    public string Targets { get; }

    public string[] Roots => [CommonRoot, UserRoot];

    /// <summary>Creates an empty file in the targets folder and returns its full path.</summary>
    public string Target(string name)
    {
        var path = Path.Combine(Targets, name);
        if (!File.Exists(path))
            File.WriteAllBytes(path, []);
        return path;
    }

    public string CreateLink(string root, string relativePath, string? target, string? arguments = null,
        string? iconPath = null, int iconIndex = 0, string? appUserModelId = null)
    {
        var path = Prepare(root, relativePath);
        var link = new ShellLink();
        try
        {
            var shellLink = (IShellLinkW)link;
            if (target is not null)
                shellLink.SetPath(target);
            if (arguments is not null)
                shellLink.SetArguments(arguments);
            if (iconPath is not null)
                shellLink.SetIconLocation(iconPath, iconIndex);
            if (appUserModelId is not null)
                SetAppUserModelId((IPropertyStore)link, appUserModelId);
            ((IPersistFile)link).Save(path, true);
        }
        finally
        {
            Marshal.FinalReleaseComObject(link);
        }

        return path;
    }

    /// <summary>Creates an MSI-advertised shortcut: a Darwin descriptor and no target path.</summary>
    public string CreateAdvertisedLink(string root, string relativePath,
        string darwinId = "{00000000-0000-0000-0000-000000000000}TestFeature>TestComponent")
    {
        var path = Prepare(root, relativePath);
        var link = new ShellLink();
        // EXP_DARWIN_LINK: DATABLOCK_HEADER (cbSize, dwSignature), CHAR[260], WCHAR[260].
        const int size = 8 + 260 + 520;
        var block = Marshal.AllocHGlobal(size);
        try
        {
            var bytes = new byte[size];
            BitConverter.GetBytes(size).CopyTo(bytes, 0);
            BitConverter.GetBytes(0xA0000006u).CopyTo(bytes, 4);
            Encoding.ASCII.GetBytes(darwinId).CopyTo(bytes, 8);
            Encoding.Unicode.GetBytes(darwinId).CopyTo(bytes, 8 + 260);
            Marshal.Copy(bytes, 0, block, size);

            var dataList = (IShellLinkDataList)link;
            dataList.AddDataBlock(block);
            dataList.GetFlags(out var flags);
            dataList.SetFlags(flags | ShellNative.SldfHasDarwinId);
            ((IPersistFile)link).Save(path, true);
        }
        finally
        {
            Marshal.FreeHGlobal(block);
            Marshal.FinalReleaseComObject(link);
        }

        return path;
    }

    public string WriteFile(string root, string relativePath, string content)
    {
        var path = Prepare(root, relativePath);
        File.WriteAllText(path, content);
        return path;
    }

    public string WriteBytes(string root, string relativePath, byte[] content)
    {
        var path = Prepare(root, relativePath);
        File.WriteAllBytes(path, content);
        return path;
    }

    public void Dispose()
    {
        // Extended-length paths keep names Win32 would otherwise trim (e.g. a trailing space).
        var root = @"\\?\" + Base;
        if (!Directory.Exists(root))
            return;
        foreach (var entry in Directory.EnumerateFileSystemEntries(root, "*", SearchOption.AllDirectories))
            File.SetAttributes(entry, File.GetAttributes(entry) & ~(FileAttributes.ReadOnly | FileAttributes.System | FileAttributes.Hidden));
        Directory.Delete(root, recursive: true);
    }

    /// <summary>Writes System.AppUserModel.ID into an unsaved link (fixtures only; the app never writes).</summary>
    private static void SetAppUserModelId(IPropertyStore store, string aumid)
    {
        var key = PropertyKey.AppUserModelId;
        var value = new PropVariant { VarType = PropVariant.VtLpwstr, Value = Marshal.StringToCoTaskMemUni(aumid) };
        try
        {
            store.SetValue(ref key, ref value);
            store.Commit();
        }
        finally
        {
            ShellNative.PropVariantClear(ref value);
        }
    }

    private static string Prepare(string root, string relativePath)
    {
        var path = Path.Combine(root, relativePath);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        return path;
    }
}
