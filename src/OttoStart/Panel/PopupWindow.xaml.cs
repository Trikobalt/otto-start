using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using OttoStart.ViewModels;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Panel;

/// <summary>
/// The popup window (see PopupWindow.xaml). View only: <see cref="PopupController"/> decides when it shows and where.
/// Keyboard while it is open: Esc closes it (<see cref="EscapePressed"/>); in a menu Up/Down move between the enabled
/// items (cycling) and Enter runs the item they reached; Space never runs an item; text typed in the power menu goes to
/// the search field; Tab does nothing in a menu (rules in <see cref="MenuInput"/>). Hovering never moves keyboard focus. In the rename form Tab cycles
/// inside the popup and Enter saves.
/// Created once and never closed while the app runs.
/// </summary>
public partial class PopupWindow : Window
{
    public PopupWindow()
    {
        InitializeComponent();
        Input = new MenuInput(() => DataContext is PopupViewModel { IsPowerOpen: true });
        SourceInitialized += (_, _) =>
        {
            var hwnd = Handle;
            var current = (long)GetWindowLongPtr(hwnd, GwlExStyle);
            SetWindowLongPtr(hwnd, GwlExStyle, (IntPtr)(current | WsExToolWindow));
        };
    }

    /// <summary>Esc inside the popup.</summary>
    public event Action? EscapePressed;

    /// <summary>Text typed while the power menu was open (the controller closes it and types the text into the search field).</summary>
    public event Action<string>? TextRouted;

    /// <summary>The keyboard and text rules (DECISIONS "Power menu activation rules (safety)").</summary>
    public MenuInput Input { get; }

    /// <summary>Alt+F4 or another close request: treated like Esc.</summary>
    public event Action? CloseRequested;

    /// <summary>Set when the app exits, so the window may really close.</summary>
    public bool AllowClose { get; set; }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Sets the owner window before the handle exists.</summary>
    public void SetOwner(IntPtr owner) => new WindowInteropHelper(this).Owner = owner;

    /// <summary>
    /// Puts keyboard focus where the popup starts: the rename box with its text selected; the first enabled menu item
    /// when the menu was opened from the keyboard; otherwise the popup itself (no item highlighted until an arrow key or
    /// the mouse picks one, as in Windows menus).
    /// </summary>
    public void FocusInitial(bool firstItem)
    {
        UpdateLayout();
        Input.Opened();
        if (Descendants<TextBox>(Body).FirstOrDefault() is { } box)
        {
            box.Focus();
            box.SelectAll();
            return;
        }

        if (Input.ShouldArmFirstItem(firstItem) && MenuButtons().FirstOrDefault() is { } item)
        {
            item.Focus();
            if (item.DataContext is MenuItemViewModel menuItem)
                Input.FocusedByKeyboard(menuItem);
            return;
        }

        Focus();
    }

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled)
            return;
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            EscapePressed?.Invoke();
            return;
        }

        var key = e.Key switch
        {
            Key.Up => MenuKey.Up,
            Key.Down => MenuKey.Down,
            Key.Enter => MenuKey.Enter,
            Key.Space => MenuKey.Space,
            Key.Tab => MenuKey.Tab,
            _ => MenuKey.Other,
        };
        var focusedButton = FindMenuButton(Keyboard.FocusedElement as DependencyObject);
        switch (Input.KeyDown(key, FocusedForInput(focusedButton)))
        {
            case MenuInputAction.Move:
                e.Handled = MoveInMenu(key == MenuKey.Down ? 1 : -1);
                break;
            case MenuInputAction.Activate:
                e.Handled = true;
                focusedButton?.Command?.Execute(focusedButton.CommandParameter);
                break;
            case MenuInputAction.Swallow:
                e.Handled = true;
                break;
            case MenuInputAction.RouteToSearch:
                // Space in the power menu: a handled key-down yields no TextInput, so it is routed here.
                e.Handled = true;
                TextRouted?.Invoke(" ");
                break;
            case MenuInputAction.NotHandled when key == MenuKey.Enter && Keyboard.FocusedElement is Button { IsEnabled: true } button:
                // Rename popup buttons (Cancel, Save, Reset): Enter presses the focused one.
                e.Handled = true;
                button.Command?.Execute(button.CommandParameter);
                break;
        }
    }

    protected override void OnPreviewKeyUp(KeyEventArgs e)
    {
        base.OnPreviewKeyUp(e);
        // Space never clicks a menu item (its key-down is swallowed; this keeps a stray key-up from clicking either).
        if (e.Key == Key.Space && FindMenuButton(Keyboard.FocusedElement as DependencyObject) is not null)
            e.Handled = true;
    }

    /// <summary>Text typed while the power menu is open closes it and goes to the search field (<see cref="TextRouted"/>).</summary>
    protected override void OnPreviewTextInput(TextCompositionEventArgs e)
    {
        base.OnPreviewTextInput(e);
        if (e.Handled || Input.Text(e.Text) != MenuInputAction.RouteToSearch)
            return;
        e.Handled = true;
        TextRouted?.Invoke(e.Text);
    }

    /// <summary>What <see cref="MenuInput"/> sees as focused: the menu item, null for the popup itself, else the element.</summary>
    private object? FocusedForInput(Button? menuButton)
    {
        if (menuButton is not null)
            return menuButton.DataContext;
        var focused = Keyboard.FocusedElement;
        return focused is null || ReferenceEquals(focused, this) ? null : focused;
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (AllowClose)
            return;
        e.Cancel = true;
        CloseRequested?.Invoke();
    }

    private bool MoveInMenu(int step)
    {
        var items = MenuButtons().ToList();
        if (items.Count == 0)
            return false;
        var index = items.FindIndex(b => b.IsKeyboardFocused);
        var next = index < 0 ? (step > 0 ? 0 : items.Count - 1) : (index + step + items.Count) % items.Count;
        items[next].Focus();
        if (items[next].DataContext is MenuItemViewModel item)
            Input.FocusedByKeyboard(item);
        return true;
    }

    /// <summary>The enabled menu items, top to bottom.</summary>
    private IEnumerable<Button> MenuButtons() =>
        Descendants<Button>(Body).Where(b => b.DataContext is MenuItemViewModel && b.IsEnabled);

    private static Button? FindMenuButton(DependencyObject? element)
    {
        while (element is not null)
        {
            if (element is Button { DataContext: MenuItemViewModel } button)
                return button;
            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return null;
    }

    private static IEnumerable<T> Descendants<T>(DependencyObject root) where T : DependencyObject
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            if (child is T match)
                yield return match;
            foreach (var nested in Descendants<T>(child))
                yield return nested;
        }
    }
}
