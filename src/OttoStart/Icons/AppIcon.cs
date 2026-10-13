using System.ComponentModel;
using System.Windows.Media;

namespace OttoStart.Icons;

/// <summary>
/// One app's icon at one pixel size, for binding. <see cref="Image"/> is null while loading (show the
/// placeholder: a rounded square in Fill10 <c>#1AFFFFFF</c>), then becomes a frozen bitmap. Change
/// notifications are raised on the UI thread.
/// </summary>
public sealed class AppIcon : INotifyPropertyChanged
{
    internal AppIcon(string appId, int pixelSize)
    {
        AppId = appId;
        PixelSize = pixelSize;
    }

    public string AppId { get; }

    /// <summary>Size in device pixels (the DIP size × the DPI scale it was requested for).</summary>
    public int PixelSize { get; }

    /// <summary>The icon, or null until it has loaded.</summary>
    public ImageSource? Image { get; private set; }

    public bool IsLoaded => Image is not null;

    /// <summary>True when the app's own icon couldn't be read and the shell's generic app icon is shown.</summary>
    public bool IsFallback { get; private set; }

    public event PropertyChangedEventHandler? PropertyChanged;

    private int _requestVersion;

    /// <summary>The newest queued load; workers skip, and the UI thread ignores, results of older ones.</summary>
    internal int CurrentRequestVersion => Volatile.Read(ref _requestVersion);

    /// <summary>Called (UI thread) each time a load is queued.</summary>
    internal int NextRequestVersion() => Interlocked.Increment(ref _requestVersion);

    /// <summary>UI thread only.</summary>
    internal void SetImage(ImageSource? image, bool isFallback)
    {
        var wasLoaded = IsLoaded;
        Image = image;
        IsFallback = isFallback;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Image)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsFallback)));
        if (wasLoaded != IsLoaded)
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsLoaded)));
    }
}
