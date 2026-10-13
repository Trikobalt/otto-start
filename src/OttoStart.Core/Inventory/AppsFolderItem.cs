namespace OttoStart.Core.Inventory;

/// <summary>
/// One child of shell:AppsFolder. <see cref="ParsingName"/> is an AUMID for packaged apps
/// (<c>PackageFamilyName!AppId</c>); desktop entries have a path or a desktop AUMID instead.
/// </summary>
public sealed record AppsFolderItem(string ParsingName, string DisplayName);
