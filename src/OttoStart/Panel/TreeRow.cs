namespace OttoStart.Panel;

/// <summary>
/// One visible row of the All tree, for <see cref="PanelNavigator"/>: a folder row (expanded or not), a child row (its
/// <see cref="Parent"/> is the index of its folder row) or an app without a folder (<see cref="Parent"/> −1).
/// </summary>
public readonly record struct TreeRow(bool IsFolder, bool IsExpanded, int Parent = -1);
