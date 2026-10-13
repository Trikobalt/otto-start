using System.Runtime.InteropServices;

namespace OttoStart.Core.Interop;

/// <summary>The CLSID_ShellLink coclass. Cast an instance to <see cref="IShellLinkW"/>.</summary>
[ComImport]
[Guid("00021401-0000-0000-C000-000000000046")]
internal class ShellLink
{
}
