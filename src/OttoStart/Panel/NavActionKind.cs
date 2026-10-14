namespace OttoStart.Panel;

/// <summary>What a navigation key does (<see cref="NavOutcome"/>).</summary>
public enum NavActionKind
{
    /// <summary>Nothing (the key is left to the focused control, e.g. the caret keys in the search field).</summary>
    None,

    /// <summary>Move keyboard focus to <see cref="NavOutcome.Target"/>.</summary>
    Focus,

    /// <summary>Expand the All folder row at <see cref="NavOutcome.Target"/> (focus stays on it).</summary>
    Expand,

    /// <summary>Collapse the All folder row at <see cref="NavOutcome.Target"/> (focus stays on it).</summary>
    Collapse,
}
