using System.Runtime.InteropServices;

namespace OttoStart.Core.Interop;

internal static class ShellNative
{
    public const uint StgmRead = 0x00000000;
    public const uint SldfHasDarwinId = 0x00001000;
    public const uint SigdnNormalDisplay = 0x00000000;
    public const uint SigdnParentRelativeParsing = 0x80018001;
    public const uint KfFlagDefault = 0x00000000;

    public static readonly Guid IShellItemGuid = typeof(IShellItem).GUID;
    public static readonly Guid IEnumShellItemsGuid = typeof(IEnumShellItems).GUID;

    /// <summary>FOLDERID_AppsFolder: shell:AppsFolder, the app list the Start menu shows.</summary>
    public static readonly Guid FolderIdAppsFolder = new("1E87508D-89C2-42F0-8A7E-645A0F50CA58");

    /// <summary>BHID_EnumItems: binds a folder item to an <see cref="IEnumShellItems"/>.</summary>
    public static readonly Guid BhidEnumItems = new("94F60519-2850-4924-AA5A-D15E84868039");

    // DllImport, not LibraryImport: the source generator cannot marshal built-in COM interfaces.
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    public static extern void SHCreateItemFromParsingName(
        string pszPath,
        IntPtr pbc,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

    [DllImport("shell32.dll", PreserveSig = false)]
    public static extern void SHGetKnownFolderItem(
        ref Guid rfid,
        uint flags,
        IntPtr hToken,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);

    [DllImport("ole32.dll")]
    public static extern int PropVariantClear(ref PropVariant pvar);
}
