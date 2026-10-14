using OttoStart.ViewModels;

namespace OttoStart.Panel;

/// <summary>Keys the popup's menus care about.</summary>
public enum MenuKey
{
    Other,
    Up,
    Down,
    Enter,
    Space,

    /// <summary>Tab or Shift+Tab.</summary>
    Tab,
}

/// <summary>What the popup window does with a key or text.</summary>
public enum MenuInputAction
{
    /// <summary>Not a menu matter: normal WPF handling (rename box, Cancel/Save/Reset buttons).</summary>
    NotHandled,

    /// <summary>Consume it and do nothing.</summary>
    Swallow,

    /// <summary>Move keyboard focus to the next/previous enabled item (then report it with <see cref="MenuInput.FocusedByKeyboard"/>).</summary>
    Move,

    /// <summary>Run the focused item.</summary>
    Activate,

    /// <summary>Close the power menu and type the text into the search field.</summary>
    RouteToSearch,
}

/// <summary>
/// Keyboard and text rules for the popup menus (pure; DECISIONS 2026-10-13 "Power menu activation rules (safety)"). One
/// instance per popup window; <see cref="Opened"/> on every open.
/// <list type="bullet">
/// <item>Hovering never moves keyboard focus (<see cref="Hovered"/> deliberately does nothing; the hover look is
/// IsMouseOver styling).</item>
/// <item>Enter runs a menu item only if keyboard focus reached it by the keyboard (arrow keys, or the first item of a menu
/// opened from the keyboard): an item focused any other way (e.g. a mouse press released elsewhere) is not run.</item>
/// <item>Space never runs a menu item (Windows menus use Enter); in the power menu it is text like any other.</item>
/// <item>The power menu never opens with an item armed (<see cref="ShouldArmFirstItem"/>).</item>
/// <item>Any text typed while the power menu is open closes it and goes to the search field.</item>
/// <item>Tab and Shift+Tab do nothing in a menu (DECISIONS "Tab inside popup menus"): they would focus an item that looks
/// armed but isn't. In the rename form they move between its controls as usual.</item>
/// <item>A mouse click runs an item only when press and release are both on it (WPF Button, ClickMode Release).</item>
/// </list>
/// </summary>
public sealed class MenuInput(Func<bool> isPowerMenu)
{
    private MenuItemViewModel? _keyboardItem;

    /// <summary>The item keyboard focus was moved to by the keyboard, or null.</summary>
    public MenuItemViewModel? KeyboardItem => _keyboardItem;

    public void Opened() => _keyboardItem = null;

    /// <summary>
    /// Whether the first item may be focused (and armed for Enter) when the popup opens: only for a menu opened from the
    /// keyboard, and never for the power menu, whatever the caller says (the power menu always needs the arrow keys).
    /// </summary>
    public bool ShouldArmFirstItem(bool openedFromKeyboard) => openedFromKeyboard && !isPowerMenu();

    /// <summary>Keyboard focus was moved to <paramref name="item"/> by an arrow key (or a keyboard open).</summary>
    public void FocusedByKeyboard(MenuItemViewModel item) => _keyboardItem = item;

    /// <summary>The pointer is over an item: never moves keyboard focus and never arms Enter.</summary>
    public void Hovered(MenuItemViewModel item) => _ = item;

    /// <param name="focused">The DataContext of the element with keyboard focus (a <see cref="MenuItemViewModel"/> for a menu item).</param>
    public MenuInputAction KeyDown(MenuKey key, object? focused)
    {
        var item = focused as MenuItemViewModel;
        switch (key)
        {
            case MenuKey.Up:
            case MenuKey.Down:
                return focused is null || item is not null ? MenuInputAction.Move : MenuInputAction.NotHandled;
            case MenuKey.Enter:
                if (item is null)
                    return focused is null ? MenuInputAction.Swallow : MenuInputAction.NotHandled;
                return ReferenceEquals(item, _keyboardItem) && item.IsEnabled ? MenuInputAction.Activate : MenuInputAction.Swallow;
            case MenuKey.Tab:
                return focused is null || item is not null ? MenuInputAction.Swallow : MenuInputAction.NotHandled;
            case MenuKey.Space:
                // Never clicks a menu item. A handled key-down produces no text in WPF, so in the power menu the space is
                // routed here like any other text; elsewhere it is just swallowed.
                if (item is null && focused is not null)
                    return MenuInputAction.NotHandled;
                return isPowerMenu() ? MenuInputAction.RouteToSearch : MenuInputAction.Swallow;
            default:
                return MenuInputAction.NotHandled;
        }
    }

    public MenuInputAction Text(string text) =>
        isPowerMenu() && text.Any(c => !char.IsControl(c)) ? MenuInputAction.RouteToSearch : MenuInputAction.NotHandled;
}
