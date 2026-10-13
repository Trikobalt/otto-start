using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Panel;

/// <summary>
/// The panel window. View only: <see cref="PanelController"/> decides when it shows, hides and where it goes.
/// It is created once and never closed while the app runs (Alt+F4 hides it like Esc).
/// </summary>
public partial class PanelWindow : Window
{
    public PanelWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) => AddExtendedStyle(WsExToolWindow);
        // Every new query starts at the top of its results.
        SearchBox.TextChanged += (_, _) => SearchScroller.ScrollToVerticalOffset(0);
    }

    /// <summary>Esc with nothing else to close (no popups exist yet; step 11 handles those first).</summary>
    public event Action? EscapePressed;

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

    /// <summary>The menu closed: the next open starts at the top of the browse view (the All list keeps its folders open).</summary>
    public void ScrollBodyToTop() => BodyScroller.ScrollToVerticalOffset(0);

    protected override void OnPreviewKeyDown(KeyEventArgs e)
    {
        base.OnPreviewKeyDown(e);
        if (e.Key == Key.Escape && !e.Handled)
        {
            e.Handled = true;
            EscapePressed?.Invoke();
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
