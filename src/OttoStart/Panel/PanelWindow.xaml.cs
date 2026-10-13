using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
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
        PanelContent.SizeChanged += (_, _) => ClipToPanelShape();
        SourceInitialized += (_, _) => AddExtendedStyle(WsExToolWindow);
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

    /// <summary>Content (the body's scroll bar included) is cut to the panel's rounded corners.</summary>
    private void ClipToPanelShape()
    {
        var radius = PanelRadius;
        var geometry = new RectangleGeometry(new System.Windows.Rect(PanelContent.RenderSize), radius, radius);
        geometry.Freeze();
        PanelContent.Clip = geometry;
    }

    private double PanelRadius => TryFindResource("PanelRadius") is CornerRadius r ? r.TopLeft : 14;

    private void AddExtendedStyle(int style)
    {
        var hwnd = Handle;
        var current = (long)GetWindowLongPtr(hwnd, GwlExStyle);
        SetWindowLongPtr(hwnd, GwlExStyle, (IntPtr)(current | (uint)style));
    }
}
