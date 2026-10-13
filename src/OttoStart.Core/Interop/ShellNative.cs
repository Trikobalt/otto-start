using System.Runtime.InteropServices;

namespace OttoStart.Core.Interop;

internal static class ShellNative
{
    public const uint StgmRead = 0x00000000;
    public const uint SldfHasDarwinId = 0x00001000;
    public const uint SigdnNormalDisplay = 0x00000000;

    public static readonly Guid IShellItemGuid = typeof(IShellItem).GUID;

    // DllImport, not LibraryImport: the source generator cannot marshal built-in COM interfaces.
    [DllImport("shell32.dll", CharSet = CharSet.Unicode, PreserveSig = false)]
    public static extern void SHCreateItemFromParsingName(
        string pszPath,
        IntPtr pbc,
        ref Guid riid,
        [MarshalAs(UnmanagedType.Interface)] out IShellItem ppv);
}
