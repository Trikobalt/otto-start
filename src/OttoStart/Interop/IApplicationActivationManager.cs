using System.Runtime.InteropServices;

namespace OttoStart.Interop;

[ComImport]
[Guid("2e941141-7f97-4756-ba1d-9decde894a3d")]
[InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
internal interface IApplicationActivationManager
{
    /// <summary>Starts (or brings forward) a packaged app by AUMID. Returns an HRESULT.</summary>
    [PreserveSig]
    int ActivateApplication(
        [MarshalAs(UnmanagedType.LPWStr)] string appUserModelId,
        [MarshalAs(UnmanagedType.LPWStr)] string? arguments,
        uint options,
        out uint processId);

    // ActivateForFile and ActivateForProtocol follow in the vtable; not used.
}

/// <summary>CLSID_ApplicationActivationManager.</summary>
[ComImport]
[Guid("45BA127D-10A8-46EA-8AB7-56EA9078943C")]
internal class ApplicationActivationManager
{
}
