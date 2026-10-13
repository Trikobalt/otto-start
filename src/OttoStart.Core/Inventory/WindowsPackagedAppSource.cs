using System.Runtime.InteropServices;
using OttoStart.Core.Interop;
using Windows.Management.Deployment;

namespace OttoStart.Core.Inventory;

/// <summary>
/// Reads shell:AppsFolder (IShellItem enumeration) and the current user's packages
/// (WinRT <see cref="PackageManager"/>). Read-only: only queries, never installs or registers.
/// Never throws: any failure (AppsFolder unavailable, enumeration broken off, an unreadable item,
/// package query failed, a package unreadable mid-update) returns what was read, marked incomplete.
/// </summary>
public sealed class WindowsPackagedAppSource : IPackagedAppSource
{
    private const int SFalse = 1;

    public ScanResult<AppsFolderItem> GetAppsFolderItems()
    {
        var items = new List<AppsFolderItem>();
        var complete = false;
        IShellItem? folder = null;
        IEnumShellItems? enumerator = null;
        try
        {
            var folderId = ShellNative.FolderIdAppsFolder;
            var itemIid = ShellNative.IShellItemGuid;
            ShellNative.SHGetKnownFolderItem(ref folderId, ShellNative.KfFlagDefault, IntPtr.Zero, ref itemIid, out folder);

            var bhid = ShellNative.BhidEnumItems;
            var enumIid = ShellNative.IEnumShellItemsGuid;
            folder.BindToHandler(IntPtr.Zero, ref bhid, ref enumIid, out var enumPtr);
            try
            {
                enumerator = (IEnumShellItems)Marshal.GetObjectForIUnknown(enumPtr);
            }
            finally
            {
                Marshal.Release(enumPtr);
            }

            var itemsComplete = true;
            int hr;
            while ((hr = enumerator.Next(1, out var child, out var fetched)) == 0 && fetched == 1 && child is not null)
            {
                try
                {
                    var parsingName = GetName(child, ShellNative.SigdnParentRelativeParsing);
                    if (!string.IsNullOrEmpty(parsingName))
                        items.Add(new AppsFolderItem(parsingName, GetName(child, ShellNative.SigdnNormalDisplay) ?? ""));
                }
                catch (COMException)
                {
                    // Keep enumerating, but this item may be an installed app we could not read.
                    itemsComplete = false;
                }
                finally
                {
                    Marshal.FinalReleaseComObject(child);
                }
            }

            // S_FALSE is the normal end; a failure HRESULT means the enumeration broke off.
            complete = itemsComplete && hr is 0 or SFalse;
        }
        catch (Exception ex) when (ex is COMException or InvalidCastException)
        {
            // AppsFolder unavailable (e.g. no shell); report what was read as incomplete.
        }
        finally
        {
            if (enumerator is not null)
                Marshal.FinalReleaseComObject(enumerator);
            if (folder is not null)
                Marshal.FinalReleaseComObject(folder);
        }

        return new ScanResult<AppsFolderItem>(items, complete);
    }

    public ScanResult<PackageInfo> GetPackages()
    {
        var packages = new List<PackageInfo>();
        var complete = true;
        try
        {
            // An empty user SID means the current user, which needs no elevation.
            foreach (var package in new PackageManager().FindPackagesForUserWithPackageTypes(string.Empty, PackageTypes.Main))
            {
                try
                {
                    if (package.IsFramework || package.IsResourcePackage || package.IsBundle)
                        continue;
                    packages.Add(new PackageInfo(package.Id.FamilyName, package.InstalledDate, GetInstallFolder(package)));
                }
                catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or IOException
                                               or ArgumentException or InvalidOperationException)
                {
                    // A package being removed or updated mid-scan. Skip it, but it may still be installed.
                    complete = false;
                }
            }
        }
        catch (Exception ex) when (ex is COMException or UnauthorizedAccessException or InvalidOperationException)
        {
            // Package store unavailable (e.g. the deployment service is busy); report what was read.
            complete = false;
        }

        return new ScanResult<PackageInfo>(packages, complete);
    }

    private static string? GetInstallFolder(Windows.ApplicationModel.Package package)
    {
        try
        {
            var path = package.InstalledPath;
            return string.IsNullOrEmpty(path) ? null : path;
        }
        catch (Exception ex) when (ex is COMException or IOException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    private static string? GetName(IShellItem item, uint sigdn)
    {
        item.GetDisplayName(sigdn, out var namePtr);
        try
        {
            return Marshal.PtrToStringUni(namePtr);
        }
        finally
        {
            Marshal.FreeCoTaskMem(namePtr);
        }
    }
}
