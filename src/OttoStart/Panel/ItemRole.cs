namespace OttoStart.Panel;

/// <summary>The UI Automation control type a <see cref="NavButton"/> reports (handoff "Accessibility").</summary>
public enum ItemRole
{
    Button,

    /// <summary>A tile or cell in a list (pinned grid, open folder, Newly installed, search results).</summary>
    ListItem,

    /// <summary>A row of the All tree.</summary>
    TreeItem,
}
