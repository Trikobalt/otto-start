namespace OttoStart.Panel;

/// <summary>A screen rectangle in physical pixels (right and bottom exclusive, like Win32's RECT).</summary>
public readonly record struct PixelRect(int Left, int Top, int Right, int Bottom)
{
    public int Width => Right - Left;

    public int Height => Bottom - Top;

    public bool IsEmpty => Width <= 0 || Height <= 0;

    public static PixelRect FromSize(int left, int top, int width, int height) => new(left, top, left + width, top + height);

    /// <summary>The overlap of both rectangles (empty, with zero size, if they don't overlap).</summary>
    public PixelRect Intersect(PixelRect other)
    {
        var left = Math.Max(Left, other.Left);
        var top = Math.Max(Top, other.Top);
        var right = Math.Max(left, Math.Min(Right, other.Right));
        var bottom = Math.Max(top, Math.Min(Bottom, other.Bottom));
        return new PixelRect(left, top, right, bottom);
    }

    public PixelRect Inflate(int left, int top, int right, int bottom) =>
        new(Left - left, Top - top, Right + right, Bottom + bottom);

    public override string ToString() => $"({Left},{Top})-({Right},{Bottom}) {Width}x{Height}";
}
