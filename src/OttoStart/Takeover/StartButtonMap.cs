using OttoStart.Panel;

namespace OttoStart.Takeover;

/// <summary>
/// Where the taskbars and their Start buttons are (physical screen pixels, the coordinates low-level mouse hooks report
/// to a per-monitor DPI aware process). Immutable: the locator publishes a new map, the hook thread only reads it.
/// </summary>
public sealed class StartButtonMap
{
    public static StartButtonMap Empty { get; } = new([], []);

    public StartButtonMap(IReadOnlyList<PixelRect> taskbars, IReadOnlyList<PixelRect> startButtons)
    {
        Taskbars = taskbars;
        StartButtons = startButtons;
    }

    public IReadOnlyList<PixelRect> Taskbars { get; }

    public IReadOnlyList<PixelRect> StartButtons { get; }

    public bool IsOnStartButton(int x, int y) => Contains(StartButtons, x, y);

    public bool IsOnTaskbar(int x, int y) => Contains(Taskbars, x, y);

    /// <summary>Same rectangles in the same order.</summary>
    public bool SameAs(StartButtonMap other) =>
        Taskbars.SequenceEqual(other.Taskbars) && StartButtons.SequenceEqual(other.StartButtons);

    public override string ToString() =>
        $"Start button(s) {(StartButtons.Count == 0 ? "none" : string.Join(", ", StartButtons))}; taskbar(s) {string.Join(", ", Taskbars)}";

    /// <summary>Right and bottom exclusive, like RECT.</summary>
    private static bool Contains(IReadOnlyList<PixelRect> rects, int x, int y)
    {
        foreach (var r in rects)
        {
            if (x >= r.Left && x < r.Right && y >= r.Top && y < r.Bottom)
                return true;
        }

        return false;
    }
}
