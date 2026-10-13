using System.Runtime.InteropServices;

namespace OttoStart.Core.Interop;

[ComImport]
[Guid("70629033-E363-4A28-A567-0DB78006E6D7")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IEnumShellItems
{
    /// <summary>S_OK (0) while items remain, S_FALSE (1) at the end.</summary>
    [PreserveSig]
    int Next(uint celt, [MarshalAs(UnmanagedType.Interface)] out IShellItem? rgelt, out uint pceltFetched);

    void Skip(uint celt);
    void Reset();
    void Clone(out IEnumShellItems ppenum);
}
