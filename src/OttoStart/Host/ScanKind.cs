namespace OttoStart.Host;

/// <summary>Which part of the inventory to re-scan.</summary>
[Flags]
public enum ScanKind
{
    None = 0,

    /// <summary>The Start Menu folders (.lnk/.url).</summary>
    Shortcuts = 1,

    /// <summary>Packaged apps (shell:AppsFolder + packages).</summary>
    Packaged = 2,

    All = Shortcuts | Packaged,
}
