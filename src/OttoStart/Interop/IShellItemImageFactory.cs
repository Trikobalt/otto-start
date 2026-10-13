using System.Runtime.InteropServices;

namespace OttoStart.Interop;

[ComImport]
[Guid("BCC18B79-BA16-442F-80C4-8A59C30C463B")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IShellItemImageFactory
{
    /// <summary>Returns a 32bpp DIB section in <paramref name="phbm"/>; the caller must DeleteObject it.</summary>
    [PreserveSig]
    int GetImage(NativeMethods.Size size, uint flags, out IntPtr phbm);
}
