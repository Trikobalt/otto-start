namespace OttoStart.Panel;

/// <summary>
/// The Esc order (step 13; DECISIONS "Keyboard focus model"): an open popup closes first; otherwise a non-empty search is
/// cleared (back to the browse view, focus in the search field); otherwise the panel closes. Windows' Start also clears
/// its search before closing. During a drag Esc only cancels the drag (handled before this). Pure.
/// </summary>
public static class EscapeOrder
{
    public static EscapeAction Decide(bool popupOpen, string? searchText) =>
        popupOpen ? EscapeAction.ClosePopup
        : !string.IsNullOrEmpty(searchText) ? EscapeAction.ClearSearch
        : EscapeAction.ClosePanel;
}
