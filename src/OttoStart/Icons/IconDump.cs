using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using OttoStart.Core.Inventory;

namespace OttoStart.Icons;

/// <summary>
/// Debugging aid: <c>OttoStart.exe --icon-dump &lt;dir&gt; [--scale &lt;dpi scale&gt;] [--workers &lt;n&gt;]</c> loads every app's
/// icon at the design's four sizes through <see cref="IconCache"/>, writes each as a PNG plus contact
/// sheets on the panel colour (magnified 3×, nearest neighbour, so edges can be inspected), and writes
/// timings to timing.txt. Read-only apart from the output folder.
/// </summary>
internal static class IconDump
{
    private const int Zoom = 3;
    private const int Columns = 8;
    private const int PerSheet = 64;
    private static readonly Color Panel = Color.FromRgb(0x15, 0x1B, 0x26);

    public static async Task RunAsync(string dir, double scale, int workers)
    {
        Directory.CreateDirectory(dir);
        var log = new StringBuilder();
        var total = Stopwatch.StartNew();

        var scan = Stopwatch.StartNew();
        var inventory = await Task.Run(AppInventoryBuilder.ScanAll);
        var apps = inventory.Apps.ToList();
        log.AppendLine(CultureInfo.InvariantCulture,
            $"scan: {apps.Count} apps ({apps.Count(a => a.IsPackaged)} packaged) in {scan.ElapsedMilliseconds} ms; " +
            $"scale {scale}, {workers} worker(s)");

        // The first size runs cold (first shell/icon calls in the process); later sizes are warmer.
        using var cache = new IconCache(System.Windows.Threading.Dispatcher.CurrentDispatcher, workers);
        var sizes = IconCache.DipSizes.Reverse().Select(d => IconCache.PixelSize(d, scale)).Distinct().ToList();
        var results = new Dictionary<int, List<AppIcon>>();
        foreach (var size in sizes)
        {
            var (icons, wall, extractTotal) = await LoadAll(cache, apps, size);
            results[size] = icons;
            log.AppendLine(CultureInfo.InvariantCulture,
                $"{size}px: wall {wall.TotalMilliseconds:F0} ms, extraction sum {extractTotal.TotalMilliseconds:F0} ms, " +
                $"per icon {extractTotal.TotalMilliseconds / Math.Max(1, icons.Count):F1} ms; " +
                $"smaller than requested (unframed) {icons.Count(i => i.Image is BitmapSource b && b.PixelWidth < size)}, " +
                $"generic fallback {icons.Count(i => i.IsFallback)}, none {icons.Count(i => i.Image is null)}");
        }

        var largest = sizes[0];
        for (var i = 0; i < apps.Count; i++)
        {
            var icon = results[largest][i];
            if (icon.IsFallback || icon.Image is null)
                log.AppendLine(CultureInfo.InvariantCulture, $"fallback: {i} {apps[i].Name} ({IconExtractor.SourceFor(apps[i])})");
            else if (icon.Image is BitmapSource b && b.PixelWidth < largest)
                log.AppendLine(CultureInfo.InvariantCulture, $"unframed {b.PixelWidth}px: {i} {apps[i].Name}");
        }

        foreach (var (size, icons) in results)
        {
            var sizeDir = Path.Combine(dir, size.ToString(CultureInfo.InvariantCulture));
            Directory.CreateDirectory(sizeDir);
            for (var i = 0; i < icons.Count; i++)
            {
                if (icons[i].Image is BitmapSource bitmap)
                    SavePng(bitmap, Path.Combine(sizeDir, $"{i:D3}-{Safe(apps[i].Name)}.png"));
            }

            WriteSheets(dir, $"sheet-{size}", apps, icons.Select(i => i.Image).ToList(), size);
        }

        // Failure paths: a missing shortcut, a zero-byte one, and an AUMID that isn't installed.
        var broken = Path.Combine(dir, "broken.lnk");
        await File.WriteAllBytesAsync(broken, []);
        var bad = new[]
        {
            new AppEntry { AppId = "missing", Name = "missing", InstallDate = default, ShortcutPath = Path.Combine(dir, "missing.lnk") },
            new AppEntry { AppId = "broken", Name = "broken", InstallDate = default, ShortcutPath = broken },
            new AppEntry { AppId = "Nope.Nope_0000000000000!App", Name = "Nope", InstallDate = default, IsPackaged = true },
        }.ToList();
        var (badIcons, _, _) = await LoadAll(cache, bad, largest);
        foreach (var icon in badIcons)
            log.AppendLine(CultureInfo.InvariantCulture,
                $"failure check {icon.AppId}: fallback {icon.IsFallback}, image {(icon.Image as BitmapSource)?.PixelWidth.ToString(CultureInfo.InvariantCulture) ?? "none"}");

        var generic = IconExtractor.TryGenericIcon(largest);
        if (generic is not null)
            SavePng(generic, Path.Combine(dir, $"generic-{largest}.png"));

        log.AppendLine(CultureInfo.InvariantCulture, $"total incl. PNG writing: {total.ElapsedMilliseconds} ms");
        File.WriteAllText(Path.Combine(dir, "timing.txt"), log.ToString());
    }

    private static async Task<(List<AppIcon> Icons, TimeSpan Wall, TimeSpan ExtractTotal)> LoadAll(
        IconCache cache, List<AppEntry> apps, int size)
    {
        var pending = new HashSet<AppIcon>();
        var done = new TaskCompletionSource();
        var extractTotal = TimeSpan.Zero;
        void OnLoaded(AppIcon icon, TimeSpan elapsed)
        {
            if (!pending.Remove(icon))
                return;
            extractTotal += elapsed;
            if (pending.Count == 0)
                done.TrySetResult();
        }

        cache.Loaded += OnLoaded;
        var wall = Stopwatch.StartNew();
        var icons = apps.Select(a => cache.Get(a, size)).ToList();
        pending.UnionWith(icons.Where(i => !i.IsLoaded));
        if (pending.Count == 0)
            done.TrySetResult();
        await done.Task;
        cache.Loaded -= OnLoaded;
        return (icons, wall.Elapsed, extractTotal);
    }

    private static void WriteSheets(string dir, string name, List<AppEntry> apps, List<ImageSource?> images, int size)
    {
        var cell = (size + 8) * Zoom;
        const int label = 14;
        var typeface = new Typeface("Segoe UI");
        for (var page = 0; page * PerSheet < images.Count; page++)
        {
            var count = Math.Min(PerSheet, images.Count - page * PerSheet);
            var rows = (count + Columns - 1) / Columns;
            var visual = new DrawingVisual();
            using (var dc = visual.RenderOpen())
            {
                dc.DrawRectangle(new SolidColorBrush(Panel), null, new Rect(0, 0, Columns * cell, rows * (cell + label)));
                for (var n = 0; n < count; n++)
                {
                    var index = page * PerSheet + n;
                    var x = n % Columns * cell;
                    var y = n / Columns * (cell + label);
                    if (images[index] is { } image)
                    {
                        var group = new DrawingGroup();
                        RenderOptions.SetBitmapScalingMode(group, BitmapScalingMode.NearestNeighbor);
                        group.Children.Add(new ImageDrawing(image, new Rect(x + 4 * Zoom, y + 4 * Zoom, size * Zoom, size * Zoom)));
                        dc.DrawDrawing(group);
                    }

                    var text = new FormattedText($"{index} {apps[index].Name}", CultureInfo.InvariantCulture,
                        FlowDirection.LeftToRight, typeface, 10, Brushes.Gainsboro, 1.0)
                    { MaxTextWidth = cell - 4, MaxLineCount = 1, Trimming = TextTrimming.CharacterEllipsis };
                    dc.DrawText(text, new Point(x + 2, y + cell));
                }
            }

            var target = new RenderTargetBitmap(Columns * cell, rows * (cell + label), 96, 96, PixelFormats.Pbgra32);
            target.Render(visual);
            SavePng(target, Path.Combine(dir, $"{name}-p{page + 1}.png"));
        }
    }

    private static void SavePng(BitmapSource bitmap, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap.Format == PixelFormats.Pbgra32
            ? new FormatConvertedBitmap(bitmap, PixelFormats.Bgra32, null, 0)
            : bitmap));
        using var stream = File.Create(path);
        encoder.Save(stream);
    }

    private static string Safe(string name)
    {
        var invalid = Path.GetInvalidFileNameChars();
        var safe = new string(name.Select(c => invalid.Contains(c) ? '_' : c).ToArray());
        return safe.Length > 40 ? safe[..40] : safe;
    }
}
