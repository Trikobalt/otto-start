using System.Runtime.InteropServices;

namespace OttoStart.Core.Interop;

[StructLayout(LayoutKind.Sequential)]
internal struct PropertyKey(Guid fmtid, uint pid)
{
    public Guid FormatId = fmtid;
    public uint PropertyId = pid;

    /// <summary>PKEY_AppUserModel_ID (System.AppUserModel.ID).</summary>
    public static readonly PropertyKey AppUserModelId = new(new Guid("9F4C2855-9F79-4B39-A8D0-E1D42DE1D5F3"), 5);
}
