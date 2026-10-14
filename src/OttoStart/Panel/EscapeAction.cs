namespace OttoStart.Panel;

/// <summary>What Esc does in the panel (<see cref="EscapeOrder"/>).</summary>
public enum EscapeAction
{
    /// <summary>Close the open popup (the panel stays).</summary>
    ClosePopup,

    /// <summary>Clear the search text and put focus back in the search field (the panel stays).</summary>
    ClearSearch,

    /// <summary>Close the panel.</summary>
    ClosePanel,
}
