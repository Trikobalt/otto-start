using Microsoft.Win32;

namespace OttoStart.Host;

/// <summary>The real <c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c> key.</summary>
public sealed class RegistryRunKey : IRunKey
{
    public const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
    public const string ApprovalKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\Run";

    public string? GetValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(name) as string;
    }

    public void SetValue(string name, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        key.SetValue(name, value, RegistryValueKind.String);
    }

    public void DeleteValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    public byte[]? GetApproval(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(ApprovalKeyPath);
        return key?.GetValue(name) as byte[];
    }

    public void DeleteApproval(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(ApprovalKeyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }
}