using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using static OttoStart.Interop.NativeMethods;
using NativePoint = OttoStart.Interop.NativeMethods.Point;
using NativeSize = OttoStart.Interop.NativeMethods.Size;

namespace OttoStart.Panel;

/// <summary>
/// The copy of the dragged icon that follows the cursor while a Pinned drag runs (DECISIONS 2026-10-14 "Drag feel in
/// Pinned"), anywhere on screen, not only over the panel. A plain Win32 layered popup (WS_EX_LAYERED | TRANSPARENT |
/// NOACTIVATE | TOOLWINDOW | TOPMOST) drawn with UpdateLayeredWindow: click-through, so the drop target under the cursor
/// is found as if it weren't there; never activated, so the panel keeps the foreground; and in physical pixels, so it
/// needs no WPF layout or DPI-change handling. The icon is rendered for the scale of the monitor under the cursor, and
/// rendered again when the cursor reaches a monitor with another scale. UI thread; created per drag, disposed at its end.
/// </summary>
internal sealed class DragFollower : IDisposable
{
    private const string ClassName = "OttoStart.DragFollower";
    private static bool _registered;

    private readonly Visual _icon;
    private readonly System.Windows.Point _grab;
    private readonly System.Windows.Size _size;
    private IntPtr _hwnd;
    private IntPtr _dc;
    private IntPtr _bitmap;
    private IntPtr _oldBitmap;
    private double _scale;
    private (int Width, int Height) _pixels;
    private bool _shown;

    private DragFollower(FrameworkElement icon, System.Windows.Point grab)
    {
        _icon = icon;
        _grab = grab;
        _size = icon.RenderSize;
    }

    /// <summary>The window's current constant alpha (0–255).</summary>
    public byte Alpha { get; private set; }

    /// <summary>
    /// Creates the follower for <paramref name="icon"/> (the dragged tile's icon), grabbed at <paramref name="grab"/> (DIPs
    /// from its top-left), and shows it under the cursor. Null if the window can't be created (the drag works without it).
    /// </summary>
    public static DragFollower? Start(FrameworkElement icon, System.Windows.Point grab)
    {
        if (icon.RenderSize.Width <= 0 || icon.RenderSize.Height <= 0)
            return null;
        var follower = new DragFollower(icon, grab);
        if (!follower.Create())
        {
            follower.Dispose();
            return null;
        }

        follower.Update(true);
        return follower;
    }

    /// <summary>Moves the follower to the cursor; dimmed unless <paramref name="overPinned"/>.</summary>
    public void Update(bool overPinned)
    {
        if (_hwnd == IntPtr.Zero || !GetCursorPos(out var cursor))
            return;
        var scale = ScaleAt(cursor);
        var alpha = FollowerPlacement.Alpha(overPinned);
        var (x, y) = FollowerPlacement.TopLeft(cursor.X, cursor.Y, _grab.X, _grab.Y, scale);
        var at = new NativePoint { X = x, Y = y };
        var blend = new BlendFunction { BlendOp = AcSrcOver, SourceConstantAlpha = alpha, AlphaFormat = AcSrcAlpha };

        if (Math.Abs(scale - _scale) > 0.001)
        {
            if (!Render(scale))
                return;
            var size = new NativeSize(_pixels.Width, _pixels.Height);
            var source = new NativePoint();
            UpdateLayeredWindow(_hwnd, IntPtr.Zero, ref at, ref size, _dc, ref source, 0, ref blend, UlwAlpha);
        }
        else
        {
            MoveLayeredWindow(_hwnd, IntPtr.Zero, ref at, IntPtr.Zero, IntPtr.Zero, IntPtr.Zero, 0, ref blend, UlwAlpha);
        }

        Alpha = alpha;
        if (!_shown)
        {
            ShowWindow(_hwnd, SwShowNoActivate);
            _shown = true;
        }
    }

    public void Dispose()
    {
        if (_hwnd != IntPtr.Zero)
        {
            DestroyWindow(_hwnd);
            _hwnd = IntPtr.Zero;
        }

        ReleaseBitmap();
        if (_dc != IntPtr.Zero)
        {
            DeleteDC(_dc);
            _dc = IntPtr.Zero;
        }
    }

    private bool Create()
    {
        var instance = GetModuleHandle(null);
        if (!_registered)
        {
            // No managed window procedure: DefWindowProc handles everything (the window never takes input).
            var wc = new WndClassEx
            {
                CbSize = (uint)Marshal.SizeOf<WndClassEx>(),
                LpfnWndProc = NativeLibrary.GetExport(NativeLibrary.Load("user32.dll"), "DefWindowProcW"),
                HInstance = instance,
                LpszClassName = ClassName,
            };
            // Fails only if the class exists already, and CreateWindowEx works then too.
            RegisterClassEx(ref wc);
            _registered = true;
        }

        _hwnd = CreateWindowEx(WsExLayered | WsExTransparent | WsExNoActivate | WsExToolWindow | WsExTopmost, ClassName,
            "Otto Start drag", WsPopup, 0, 0, 1, 1, IntPtr.Zero, IntPtr.Zero, instance, IntPtr.Zero);
        if (_hwnd == IntPtr.Zero)
            return false;
        _dc = CreateCompatibleDC(IntPtr.Zero);
        return _dc != IntPtr.Zero;
    }

    /// <summary>Renders the icon at <paramref name="scale"/> into a premultiplied 32-bit DIB selected into the memory DC.</summary>
    private bool Render(double scale)
    {
        var target = RenderIcon(_icon, _size, scale);
        var (width, height) = (target.PixelWidth, target.PixelHeight);

        var header = new BitmapInfoHeader
        {
            BiSize = (uint)Marshal.SizeOf<BitmapInfoHeader>(),
            BiWidth = width,
            BiHeight = -height, // top-down, like CopyPixels
            BiPlanes = 1,
            BiBitCount = 32,
        };
        var bitmap = CreateDIBSection(_dc, ref header, DibRgbColors, out var bits, IntPtr.Zero, 0);
        if (bitmap == IntPtr.Zero || bits == IntPtr.Zero)
        {
            if (bitmap != IntPtr.Zero)
                DeleteObject(bitmap);
            return false;
        }

        // Pbgra32 is premultiplied BGRA, which is what UpdateLayeredWindow's per-pixel alpha expects.
        target.CopyPixels(Int32Rect.Empty, bits, width * height * 4, width * 4);

        ReleaseBitmap();
        _bitmap = bitmap;
        _oldBitmap = SelectObject(_dc, bitmap);
        _pixels = (width, height);
        _scale = scale;
        return true;
    }

    /// <summary>
    /// The icon's layout box rendered at <paramref name="scale"/> (premultiplied BGRA, <see cref="FollowerPlacement.PixelSize"/>).
    /// RenderTargetBitmap draws an element at its offset in its parent (its margin, its spot in the tile), so the bitmap
    /// covers offset + size and is then cut to the icon's box. (A VisualBrush of the element renders nothing here.)
    /// </summary>
    internal static BitmapSource RenderIcon(Visual icon, System.Windows.Size size, double scale)
    {
        if (!(scale > 0))
            scale = 1;
        var offset = VisualTreeHelper.GetOffset(icon);
        var left = Math.Max(0, (int)Math.Round(offset.X * scale));
        var top = Math.Max(0, (int)Math.Round(offset.Y * scale));
        var (width, height) = FollowerPlacement.PixelSize(size.Width, size.Height, scale);
        var full = new RenderTargetBitmap(left + width, top + height, 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        full.Render(icon);
        var cut = new CroppedBitmap(full, new Int32Rect(left, top, width, height));
        cut.Freeze();
        return cut;
    }

    private void ReleaseBitmap()
    {
        if (_bitmap == IntPtr.Zero)
            return;
        if (_dc != IntPtr.Zero)
            SelectObject(_dc, _oldBitmap);
        DeleteObject(_bitmap);
        _bitmap = IntPtr.Zero;
    }

    private static double ScaleAt(NativePoint cursor)
    {
        try
        {
            var monitor = MonitorFromPoint(cursor, MonitorDefaultToNearest);
            if (GetDpiForMonitor(monitor, MdtEffectiveDpi, out var dpiX, out _) == 0 && dpiX > 0)
                return dpiX / 96.0;
        }
        catch (DllNotFoundException) { }
        catch (EntryPointNotFoundException) { }

        return 1;
    }
}
