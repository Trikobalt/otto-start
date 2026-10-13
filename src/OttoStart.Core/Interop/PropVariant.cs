using System.Runtime.InteropServices;

namespace OttoStart.Core.Interop;

/// <summary>A PROPVARIANT. Only string values are read; always pass it to PropVariantClear afterwards.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PropVariant
{
    public const ushort VtLpwstr = 31;

    public ushort VarType;
    private ushort _reserved1;
    private ushort _reserved2;
    private ushort _reserved3;
    public IntPtr Value;
    private IntPtr _value2;

    /// <summary>The string value if this is a VT_LPWSTR, otherwise null.</summary>
    public readonly string? AsString() => VarType == VtLpwstr ? Marshal.PtrToStringUni(Value) : null;
}
