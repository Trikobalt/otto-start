using System.ComponentModel;
using System.Windows;
using System.Windows.Interop;
using static OttoStart.Interop.NativeMethods;

namespace OttoStart.Panel;

/// <summary>Click-through, never-activated window that draws the panel's shadow (see ShadowWindow.xaml).</summary>
public partial class ShadowWindow : Window
{
    public ShadowWindow()
    {
        InitializeComponent();
        SourceInitialized += (_, _) =>
        {
            var hwnd = Handle;
            var current = (long)GetWindowLongPtr(hwnd, GwlExStyle);
            SetWindowLongPtr(hwnd, GwlExStyle,
                (IntPtr)(current | WsExTransparent | WsExNoActivate | WsExToolWindow | WsExLayered));
        };
    }

    /// <summary>Set when the app exits, so the window may really close.</summary>
    public bool AllowClose { get; set; }

    public IntPtr Handle => new WindowInteropHelper(this).Handle;

    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = !AllowClose;
    }
}
