using System.Collections.Concurrent;
using System.Globalization;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using System.Xml.Linq;
using OttoStart.Core.Inventory;

namespace OttoStart.Icons;

/// <summary>
/// Loads a packaged app's dark-theme logo (<c>altform-unplated</c>) straight from its install folder.
/// When Windows is in light mode the shell returns the <c>altform-lightunplated</c> logo, drawn for a
/// light background (e.g. ChatGPT's is black), which is wrong on our always-dark panel. Only apps that
/// ship a light variant are affected, so only they are handled here; everything else goes through the shell.
/// </summary>
internal static class PackagedLogo
{
    private const string Unplated = "altform-unplated";
    private const string LightUnplated = "altform-lightunplated";

    /// <summary>Logo files larger than this are not loaded (real ones are a few KB).</summary>
    internal const long MaxFileBytes = 1024 * 1024;

    /// <summary>Logos wider or taller than this are not decoded (the largest target size is 256).</summary>
    internal const int MaxPixels = 1024;

    /// <summary>InstallFolder + "!" + app id → the Square44x44Logo path from the manifest (null: none).</summary>
    private static readonly ConcurrentDictionary<string, string?> LogoPaths = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>
    /// The app's dark-theme unplated logo at the smallest target size ≥ <paramref name="pixelSize"/> (else
    /// the largest), or null if the app has no light-theme variant, or the file is unsafe, too big, or can't
    /// be read; the caller then uses the shell's image. Never throws.
    /// </summary>
    public static BitmapSource? TryLoadDark(AppEntry app, int pixelSize)
    {
        try
        {
            var path = FindDarkLogo(app, pixelSize);
            return path is null ? null : Load(path);
        }
        catch (Exception)
        {
            // Anything a manifest, a path, or an image decoder can throw (OverflowException,
            // FileFormatException, COMException, ...) just means "use the shell's image".
            return null;
        }
    }

    internal static string? FindDarkLogo(AppEntry app, int pixelSize)
    {
        if (app.InstallFolder is not { Length: > 0 } installFolder || !IsLocalFolder(installFolder))
            return null;
        var bang = app.AppId.IndexOf('!');
        if (bang < 0)
            return null;

        var appPart = app.AppId[(bang + 1)..];
        var logo = LogoPaths.GetOrAdd(installFolder + "!" + appPart, _ => ReadLogoPath(installFolder, appPart));
        if (logo is null)
            return null;

        var full = ContainedPath(installFolder, logo);
        if (full is null)
            return null;
        var dir = Path.GetDirectoryName(full);
        if (dir is null || !Directory.Exists(dir))
            return null;

        var baseName = Path.GetFileNameWithoutExtension(full);
        var extension = Path.GetExtension(full);
        foreach (var folder in CandidateFolders(dir))
        {
            var files = Directory.GetFiles(folder, baseName + ".*" + extension);
            var qualified = files.Select(f => (Path: f, Qualifiers: Qualifiers(f, baseName, extension))).ToList();
            if (!qualified.Any(f => f.Qualifiers.Contains(LightUnplated)))
                continue;

            var sizes = qualified
                .Where(f => f.Qualifiers.Count == 2 && f.Qualifiers.Contains(Unplated))
                .Select(f => (f.Path, Size: TargetSize(f.Qualifiers)))
                .Where(f => f.Size > 0)
                .OrderBy(f => f.Size)
                .ToList();
            if (sizes.Count == 0)
                return null;

            return sizes.FirstOrDefault(f => f.Size >= pixelSize).Path ?? sizes[^1].Path;
        }

        return null;
    }

    /// <summary>
    /// The manifest's relative logo path resolved inside <paramref name="installFolder"/>, or null if it
    /// is rooted (absolute, UNC, drive-relative) or escapes the folder (e.g. via "..\"). Checked before
    /// any file-system call, so a crafted manifest can't make us read elsewhere or touch a network share.
    /// </summary>
    internal static string? ContainedPath(string installFolder, string logo)
    {
        var relative = logo.Replace('/', '\\');
        if (!IsLocalFolder(installFolder) || Path.IsPathRooted(relative))
            return null;

        var root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(installFolder)) + "\\";
        var full = Path.GetFullPath(Path.Combine(root, relative));
        return full.StartsWith(root, StringComparison.OrdinalIgnoreCase) ? full : null;
    }

    /// <summary>A fully qualified drive path (not UNC or \\?\ device paths), so nothing reaches the network.</summary>
    internal static bool IsLocalFolder(string folder) =>
        Path.IsPathFullyQualified(folder) && !folder.StartsWith(@"\\", StringComparison.Ordinal) &&
        !folder.StartsWith("//", StringComparison.Ordinal);

    /// <summary>The logo's own folder, then its language subfolders (current UI language first).</summary>
    private static IEnumerable<string> CandidateFolders(string dir)
    {
        yield return dir;
        var culture = CultureInfo.CurrentUICulture.Name;
        foreach (var sub in Directory.GetDirectories(dir)
                     .OrderBy(d => string.Equals(Path.GetFileName(d), culture, StringComparison.OrdinalIgnoreCase) ? 0 : 1))
            yield return sub;
    }

    /// <summary>"AppList.targetsize-32_altform-unplated.png" → {"targetsize-32", "altform-unplated"} (lower case).</summary>
    private static HashSet<string> Qualifiers(string file, string baseName, string extension)
    {
        var name = Path.GetFileName(file);
        var middle = name.Substring(baseName.Length + 1, name.Length - baseName.Length - 1 - extension.Length);
        return new HashSet<string>(middle.ToLowerInvariant().Split('_'));
    }

    private static int TargetSize(HashSet<string> qualifiers)
    {
        var size = qualifiers.FirstOrDefault(q => q.StartsWith("targetsize-", StringComparison.Ordinal));
        return size is not null && int.TryParse(size["targetsize-".Length..], NumberStyles.None,
            CultureInfo.InvariantCulture, out var n) ? n : 0;
    }

    private static string? ReadLogoPath(string installFolder, string appPart)
    {
        var manifest = Path.Combine(installFolder, "AppxManifest.xml");
        if (!File.Exists(manifest))
            return null;

        var application = XDocument.Load(manifest).Descendants()
            .FirstOrDefault(e => e.Name.LocalName == "Application" &&
                                 string.Equals((string?)e.Attribute("Id"), appPart, StringComparison.OrdinalIgnoreCase));
        var visual = application?.Descendants().FirstOrDefault(e => e.Name.LocalName == "VisualElements");
        var logo = (string?)visual?.Attribute("Square44x44Logo");
        return string.IsNullOrWhiteSpace(logo) ? null : logo;
    }

    /// <summary>
    /// Decodes a logo file at 96 DPI as frozen Pbgra32, or null if the file is over
    /// <see cref="MaxFileBytes"/> or its declared size is over <see cref="MaxPixels"/> (read from the header
    /// before any pixels are decoded).
    /// </summary>
    internal static BitmapSource? Load(string path)
    {
        using var stream = File.OpenRead(path);
        if (stream.Length > MaxFileBytes)
            return null;

        var decoder = BitmapDecoder.Create(stream, BitmapCreateOptions.PreservePixelFormat, BitmapCacheOption.None);
        BitmapSource bitmap = decoder.Frames[0];
        if (bitmap.PixelWidth is < 1 or > MaxPixels || bitmap.PixelHeight is < 1 or > MaxPixels)
            return null;
        if (bitmap.Format != PixelFormats.Pbgra32)
            bitmap = new FormatConvertedBitmap(bitmap, PixelFormats.Pbgra32, null, 0);

        // Copy out at 96 DPI (the file's DPI varies) and detach from the decoder and stream.
        var stride = bitmap.PixelWidth * 4;
        var pixels = new byte[stride * bitmap.PixelHeight];
        bitmap.CopyPixels(pixels, stride, 0);
        var copy = BitmapSource.Create(bitmap.PixelWidth, bitmap.PixelHeight, 96, 96, PixelFormats.Pbgra32, null, pixels, stride);
        copy.Freeze();
        return copy;
    }
}
