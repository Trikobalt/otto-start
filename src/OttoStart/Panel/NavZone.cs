namespace OttoStart.Panel;

/// <summary>
/// The parts of the panel keyboard focus moves between (step 13 focus model, see <see cref="PanelNavigator"/>). The body
/// zones are listed in visual order.
/// </summary>
public enum NavZone
{
    /// <summary>The search field (focused on open).</summary>
    Search,

    /// <summary>The strip's Settings button (the strip is the last Tab stop group).</summary>
    StripSettings,

    /// <summary>The strip's "Windows Start menu" button.</summary>
    StripStart,

    /// <summary>The strip's Power button.</summary>
    Power,

    /// <summary>Pinned's "Show all" / "Show less" button (Tab only).</summary>
    ShowAll,

    /// <summary>The pinned grid (8 columns).</summary>
    Pinned,

    /// <summary>The open folder's "Close" button (Tab only).</summary>
    FolderClose,

    /// <summary>The open folder's grid (8 columns).</summary>
    Folder,

    /// <summary>The Newly installed grid (3 columns).</summary>
    NewlyInstalled,

    /// <summary>The All list's "Expand all" / "Collapse all" button (Tab only).</summary>
    ExpandAll,

    /// <summary>The All tree (folder rows, their children while expanded, then the apps without a folder).</summary>
    All,

    /// <summary>The search results list (instead of the browse zones while searching).</summary>
    Results,
}
