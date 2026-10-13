using System.Windows;

namespace OttoStart.Panel;

/// <summary>
/// Click or drag (step 12, pure): a left press on a draggable tile becomes a drag once the mouse has moved at least the
/// system drag distance (<see cref="SystemParameters.MinimumHorizontalDragDistance"/> /
/// <see cref="SystemParameters.MinimumVerticalDragDistance"/>) with the button still held; a release before that is a
/// plain click (the tile's own Button handles it). A started drag is reported once.
/// </summary>
public sealed class DragGesture
{
    private Point _start;
    private object? _source;
    private bool _started;

    /// <summary>A press is armed and no drag has started from it yet.</summary>
    public bool IsArmed => _source is not null && !_started;

    /// <summary>A left press at <paramref name="at"/> on <paramref name="source"/>.</summary>
    public void Press(Point at, object source)
    {
        _start = at;
        _source = source;
        _started = false;
    }

    /// <summary>
    /// The mouse moved to <paramref name="at"/>. Returns the pressed source when the drag starts now (at most once per
    /// press), else null. A move with the button up forgets the press (its release happened where we didn't see it).
    /// </summary>
    public object? Move(Point at, bool buttonDown, double minHorizontal, double minVertical)
    {
        if (_source is null || _started)
            return null;
        if (!buttonDown)
        {
            Reset();
            return null;
        }

        if (!Exceeds(_start, at, minHorizontal, minVertical))
            return null;
        _started = true;
        return _source;
    }

    /// <summary>The button was released, or the drag finished.</summary>
    public void Reset()
    {
        _source = null;
        _started = false;
    }

    /// <summary>WPF's rule: a drag starts when either axis has moved at least its minimum distance.</summary>
    public static bool Exceeds(Point start, Point at, double minHorizontal, double minVertical) =>
        Math.Abs(at.X - start.X) >= minHorizontal || Math.Abs(at.Y - start.Y) >= minVertical;
}
