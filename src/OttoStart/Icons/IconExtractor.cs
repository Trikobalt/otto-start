using System.Runtime.InteropServices;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OttoStart.Core.Inventory;
using OttoStart.Interop;

namespace OttoStart.Icons;

/// <summary>
/// Gets an app's icon from the shell as a frozen <see cref="BitmapSource"/>. Call on an STA thread.
/// </summary>
internal static class IconExtractor
{
    /// <summary>
    /// Flags for shortcut (.lnk/.url) items: the icon only (never a thumbnail of the target), resized
    /// by the shell to the requested size. The shell item's image has no shortcut arrow overlay.
    /// </summary>
    private const uint ShortcutFlags = NativeMethods.SiigbfResizeToFit | NativeMethods.SiigbfIconOnly;

    /// <summary>
    /// Flags for packaged apps (shell:AppsFolder\&lt;AUMID&gt;): the same. Not SIIGBF_ICONBACKGROUND, which
    /// puts every logo on a Windows 10 style accent-blue plate. Without it, unplated logos come back
    /// transparent and apps that only ship plated logos keep their own plate colour, as in Start.
    /// </summary>
    private const uint PackagedFlags = NativeMethods.SiigbfResizeToFit | NativeMethods.SiigbfIconOnly;

    /// <summary>The shell parsing name whose image is the app's icon, or null if the app has none.</summary>
    public static string? SourceFor(AppEntry app) =>
        app.IsPackaged ? @"shell:AppsFolder\" + app.AppId : app.ShortcutPath;

    /// <summary>
    /// Smaller sizes tried, largest first, when the shell frames a small icon (see <see cref="IsFramed"/>):
    /// the usual frame sizes of legacy .ico resources.
    /// </summary>
    private static readonly int[] UnframedSizes = [48, 32, 16];

    /// <summary>
    /// The app's icon, normally <paramref name="pixelSize"/> square, or null if the shell has none for it.
    /// When the icon's largest frame is smaller than the request, the shell would draw it centred in a
    /// thin grey frame; the largest unframed size below the request is returned instead (smaller than
    /// <paramref name="pixelSize"/>; WPF scales it up). Never throws.
    /// </summary>
    public static BitmapSource? TryExtract(AppEntry app, int pixelSize)
    {
        var source = SourceFor(app);
        if (string.IsNullOrEmpty(source))
            return null;

        IShellItemImageFactory? factory = null;
        try
        {
            if (app.IsPackaged && PackagedLogo.TryLoadDark(app, pixelSize) is { } dark)
                return dark;

            var iid = NativeMethods.IShellItemImageFactoryGuid;
            NativeMethods.SHCreateItemFromParsingName(source, IntPtr.Zero, ref iid, out factory);
            var flags = app.IsPackaged ? PackagedFlags : ShortcutFlags;
            var image = GetImage(factory, pixelSize, flags);
            if (image is null || !IsFramed(image))
                return image is null ? null : ToBitmapSource(image);

            foreach (var size in UnframedSizes.Where(s => s < pixelSize))
            {
                var smaller = GetImage(factory, size, flags);
                if (smaller is not null && !IsFramed(smaller))
                    return ToBitmapSource(smaller);
            }

            return ToBitmapSource(image); // framed at every size: better than nothing
        }
        catch (Exception)
        {
            // Whatever the shell or a bitmap call throws, the caller falls back to the generic icon.
            return null;
        }
        finally
        {
            // Release on this (STA) thread rather than leaving it to the finalizer.
            if (factory is not null)
                Marshal.FinalReleaseComObject(factory);
        }
    }

    private static Pixels? GetImage(IShellItemImageFactory factory, int pixelSize, uint flags)
    {
        if (factory.GetImage(new NativeMethods.Size(pixelSize, pixelSize), flags, out var hbitmap) < 0 ||
            hbitmap == IntPtr.Zero)
            return null;

        try
        {
            return ReadHBitmap(hbitmap);
        }
        finally
        {
            NativeMethods.DeleteObject(hbitmap);
        }
    }

    /// <summary>
    /// The shell's generic application icon at <paramref name="pixelSize"/>, used when an app's own
    /// icon can't be read. Null only if even that fails.
    /// </summary>
    public static BitmapSource? TryGenericIcon(int pixelSize)
    {
        try
        {
            var info = new NativeMethods.StockIconInfo { CbSize = (uint)Marshal.SizeOf<NativeMethods.StockIconInfo>() };
            if (NativeMethods.SHGetStockIconInfo(NativeMethods.SiidApplication, NativeMethods.ShgsiIconLocation, ref info) < 0)
                return null;

            var size = (uint)pixelSize & 0xFFFF;
            if (NativeMethods.SHDefExtractIconW(info.SzPath, info.IIcon, 0, out var hicon, IntPtr.Zero, size) < 0 ||
                hicon == IntPtr.Zero)
                return null;

            try
            {
                var bitmap = Imaging.CreateBitmapSourceFromHIcon(hicon, System.Windows.Int32Rect.Empty,
                    BitmapSizeOptions.FromEmptyOptions());
                bitmap.Freeze();
                return bitmap;
            }
            finally
            {
                NativeMethods.DestroyIcon(hicon);
            }
        }
        catch (Exception)
        {
            return null;
        }
    }

    /// <summary>A 32bpp top-down BGRA pixel buffer.</summary>
    internal sealed record Pixels(int Width, int Height, byte[] Data);

    /// <summary>Copies a 32bpp HBITMAP's pixels, keeping its alpha. Does not delete the HBITMAP.</summary>
    internal static Pixels? ReadHBitmap(IntPtr hbitmap)
    {
        if (NativeMethods.GetObject(hbitmap, Marshal.SizeOf<NativeMethods.Bitmap>(), out var bm) == 0 ||
            bm.BmWidth <= 0 || bm.BmHeight == 0)
            return null;

        var width = bm.BmWidth;
        var height = Math.Abs(bm.BmHeight);
        var pixels = new byte[width * 4 * height];

        // GetDIBits with a negative height returns top-down rows whatever the DIB's own orientation,
        // and keeps the alpha byte of a 32bpp DIB section.
        var header = new NativeMethods.BitmapInfoHeader
        {
            BiSize = (uint)Marshal.SizeOf<NativeMethods.BitmapInfoHeader>(),
            BiWidth = width,
            BiHeight = -height,
            BiPlanes = 1,
            BiBitCount = 32,
        };
        var hdc = NativeMethods.GetDC(IntPtr.Zero);
        try
        {
            if (NativeMethods.GetDIBits(hdc, hbitmap, 0, (uint)height, pixels, ref header, NativeMethods.DibRgbColors) != height)
                return null;
        }
        finally
        {
            NativeMethods.ReleaseDC(IntPtr.Zero, hdc);
        }

        return new Pixels(width, height, pixels);
    }

    internal static BitmapSource ToBitmapSource(Pixels image)
    {
        var bitmap = BitmapSource.Create(image.Width, image.Height, 96, 96, FormatOf(image.Data), null,
            image.Data, image.Width * 4);
        bitmap.Freeze();
        return bitmap;
    }

    /// <summary>
    /// True if the shell drew a small icon centred in its "frame" (it does when the request is larger than
    /// the icon's largest frame). The frame's outer 1px edge (corners aside) is a uniform faint grey:
    /// alpha 1..0x40, R=G=B. Its shade changes with size: light (~0xA0) up to ~84 px, darker above,
    /// black from ~136 px, where the ring just inside turns a faint white. So: a light edge, or a darker
    /// edge with a faint white ring. A light edge may touch the icon itself (51 px around a 48 px icon).
    /// Real icons don't have such edges; a dark drop-shadow edge (e.g. TI Connect at 48 px) has no white ring.
    /// </summary>
    internal static bool IsFramed(Pixels image)
    {
        int w = image.Width, h = image.Height;
        if (w < 16 || h < 16)
            return false;

        if (!UniformGreyRing(image, 0, 0x40, 0, out var edgeGrey))
            return false;
        return edgeGrey >= 0x60 || UniformGreyRing(image, 1, 0x50, 0xE0, out _);
    }

    /// <summary>
    /// True if every pixel of the ring <paramref name="inset"/> px in from the bounds (3 px at each corner
    /// skipped) is grey (R=G=B, at least <paramref name="minGrey"/>) with alpha 1..<paramref name="maxAlpha"/>,
    /// and each side is uniform (alpha and grey vary by at most 0x10; the frame's bottom/right sides are
    /// darker than its top/left). <paramref name="grey"/> is the lowest grey seen.
    /// </summary>
    private static bool UniformGreyRing(Pixels image, int inset, int maxAlpha, int minGrey, out int grey)
    {
        const int corner = 3;
        int w = image.Width, h = image.Height;
        grey = 0xFF;
        int first = inset + corner, lastX = w - inset - corner, lastY = h - inset - corner;
        return Side(first, lastX, x => (x, inset), ref grey) &&
               Side(first, lastX, x => (x, h - 1 - inset), ref grey) &&
               Side(first, lastY, y => (inset, y), ref grey) &&
               Side(first, lastY, y => (w - 1 - inset, y), ref grey);

        bool Side(int from, int to, Func<int, (int X, int Y)> at, ref int lowestGrey)
        {
            int minA = 0xFF, maxA = 0, minG = 0xFF, maxG = 0;
            for (var n = from; n < to; n++)
            {
                var (x, y) = at(n);
                var i = (y * w + x) * 4;
                byte b = image.Data[i], g = image.Data[i + 1], r = image.Data[i + 2], a = image.Data[i + 3];
                if (a == 0 || a > maxAlpha || r != g || g != b || r < minGrey)
                    return false;
                minA = Math.Min(minA, a);
                maxA = Math.Max(maxA, a);
                minG = Math.Min(minG, r);
                maxG = Math.Max(maxG, r);
            }

            lowestGrey = Math.Min(lowestGrey, minG);
            return maxA - minA <= 0x10 && maxG - minG <= 0x10;
        }
    }

    /// <summary>
    /// The shell's alpha is not consistent: most icons come back with straight alpha, some (e.g. a few
    /// .exe icons with only large PNG frames) premultiplied. Any colour byte above its alpha proves
    /// straight alpha; otherwise the data is treated as premultiplied (for fully opaque or dark icons the
    /// two read the same or nearly so). An all-zero alpha channel (a bitmap without alpha) is made opaque.
    /// </summary>
    internal static PixelFormat FormatOf(byte[] pixels)
    {
        var anyAlpha = false;
        var straight = false;
        for (var i = 0; i < pixels.Length; i += 4)
        {
            var a = pixels[i + 3];
            if (a != 0)
                anyAlpha = true;
            if (pixels[i] > a || pixels[i + 1] > a || pixels[i + 2] > a)
                straight = true;
        }

        if (!anyAlpha)
        {
            for (var i = 3; i < pixels.Length; i += 4)
                pixels[i] = 0xFF;
            return PixelFormats.Bgr32;
        }

        return straight ? PixelFormats.Bgra32 : PixelFormats.Pbgra32;
    }
}
