using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Controls;
using System.Windows.Interop;
using System.Windows.Media;
using OttoStart.ViewModels;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Panel;

/// <summary>
/// The panel window. View only: <see cref="PanelController"/> decides when it shows, hides and where it goes.
/// It is created once and never closed while the app runs (Alt+F4 hides it like Esc).
/// </summary>
public partial class PanelWindow : Window
{
    private readonly RightReleaseSwallow _rightRelease = new();

    public PanelWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => AddExtendedStyle(WsExToolWindow);
        // Every new query starts at the top of its results.
        SearchBox.TextChanged += (_, _) => SearchScroller.ScrollToVerticalOffset(0);
        PowerButton.Click += (_, _) => PowerClicked?.Invoke();
    }

    /// <summary>Esc in the panel (the controller closes an open popup first, then the panel).</summary>
    public event Action? EscapePressed;

    /// <summary>
    /// The right-click menu was asked for on an app surface or a pinned folder tile: the target view model (an
    /// <see cref="AppItemViewModel"/> or a <see cref="PinnedFolderViewModel"/>), its element, and whether it came from the
    /// keyboard (Menu key or Shift+F10) rather than a right-click.
    /// </summary>
    public event Action<object, UIElement, bool>? ItemMenuRequested;

    /// <summary>The power button was clicked.</summary>
    public event Action? PowerClicked;

    /// <summary>
    /// Set by the controller: closes an open popup and returns true, or returns false if none was open. A mouse press
    /// anywhere in the panel while a popup is open only closes the popup (the press does nothing else).
    /// </summary>
    public Func<bool>? DismissPopup { get; set; }

    /// <summary>Set by the controller: whether a popup is open (the body doesn't scroll under it).</summary>
    public Func<bool>? IsPopupOpen { get; set; }

    /// <summary>Alt+F4 or another close request: treated as a request to hide.</summary>
    public event Action? CloseRequested;

    /// <summary>Set when the app exits, so the window may really close.</summary>
    public bool AllowClose { get; set; }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    /// <summary>Sets the owner window before the handle exists (the shadow window, so the panel stays above it).</summary>
    public void SetOwner(IntPtr owner) => new WindowInteropHelper(this).Owner = owner;

    /// <summary>Puts keyboard focus into the search field (the field gets focus as soon as the menu opens).</summary>
    public bool FocusSearch()
    {
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
        SearchBox.CaretIndex = SearchBox.Text.Length;
        return SearchBox.IsKeyboardFocused;
    }

    /// <summary>The panel hides: forget a pending right-release swallow (that release may never reach the panel).</summary>
    public void ResetPointerState() => _rightRelease.Reset();

    /// <summary>Types <paramref name="text"/> into the search field at the caret (text typed while the power menu was open).</summary>
    public void TypeIntoSearch(string text)
    {
        FocusSearchKeepCaret();
        SearchBox.SelectedText = text;
        SearchBox.Select(SearchBox.SelectionStart + text.Length, 0);
    }

    private void FocusSearchKeepCaret()
    {
        SearchBox.Focus();
        Keyboard.Focus(SearchBox);
    }

    /// <summary>The menu closed: the next open starts at the top of the browse view (the All list keeps its folders open).</summary>
    public void ScrollBodyToTop() => BodyScroller.ScrollToVerticalOffset(0);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Handled)
            return;
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            EscapePressed?.Invoke();
        }
        else if (IsContextMenuKey(e) && KeyboardMenuTarget() is var (target, element))
        {
            e.Handled = true;
            ItemMenuRequested?.Invoke(target, element, true);
        }
    }

    protected override void OnPreviewMouseDown(MouseButtonEventArgs e)
    {
        base.OnPreviewMouseDown(e);
        var closedPopup = DismissPopup?.Invoke() == true;
        _rightRelease.OnPress(closedPopup, e.ChangedButton == MouseButton.Right);
        if (closedPopup)
            e.Handled = true;
    }

    protected override void OnPreviewMouseWheel(MouseWheelEventArgs e)
    {
        base.OnPreviewMouseWheel(e);
        if (IsPopupOpen?.Invoke() == true)
            e.Handled = true;
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        base.OnMouseRightButtonUp(e);
        if (_rightRelease.OnRightRelease())
        {
            // The press closed a popup; its release opens nothing.
            e.Handled = true;
            return;
        }

        if (!e.Handled && FindMenuTarget(e.OriginalSource as DependencyObject) is var (target, element))
        {
            e.Handled = true;
            ItemMenuRequested?.Invoke(target, element, false);
        }
    }

    /// <summary>The Menu key or Shift+F10 (F10 arrives as a system key).</summary>
    private static bool IsContextMenuKey(KeyEventArgs e) =>
        e.Key == Key.Apps ||
        ((e.Key == Key.F10 || (e.Key == Key.System && e.SystemKey == Key.F10)) && Keyboard.Modifiers == ModifierKeys.Shift);

    /// <summary>
    /// The keyboard's menu target: the focused app item (once step 13 makes items focusable), or, while the search field
    /// has focus and there are results, the first result (the one Enter launches). Null otherwise (the search field keeps
    /// its own Cut/Copy/Paste menu).
    /// </summary>
    private (object Target, UIElement Element)? KeyboardMenuTarget()
    {
        if (FindMenuTarget(Keyboard.FocusedElement as DependencyObject) is { } focused)
            return focused;
        if (Keyboard.FocusedElement == SearchBox && DataContext is PanelViewModel { IsSearch: true } panel &&
            panel.Search.Results.FirstOrDefault() is { } first &&
            Descendants(SearchScroller).OfType<Button>().FirstOrDefault(b => b.DataContext == first) is { } row)
            return (first, row);
        return null;
    }

    /// <summary>The app surface or pinned folder tile (a Button with that DataContext) at or above an element.</summary>
    private static (object Target, UIElement Element)? FindMenuTarget(DependencyObject? element)
    {
        while (element is not null and not Window)
        {
            if (element is Button { DataContext: AppItemViewModel or PinnedFolderViewModel } button)
                return (button.DataContext, button);
            element = element is Visual ? VisualTreeHelper.GetParent(element) : LogicalTreeHelper.GetParent(element);
        }

        return null;
    }

    private static IEnumerable<DependencyObject> Descendants(DependencyObject root)
    {
        var count = VisualTreeHelper.GetChildrenCount(root);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var nested in Descendants(child))
                yield return nested;
        }
    }

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        if (AllowClose)
            return;
        e.Cancel = true;
        CloseRequested?.Invoke();
    }

    private void AddExtendedStyle(int style)
    {
        var hwnd = Handle;
        var current = (long)GetWindowLongPtr(hwnd, GwlExStyle);
        SetWindowLongPtr(hwnd, GwlExStyle, (IntPtr)(current | (uint)style));
    }
}
