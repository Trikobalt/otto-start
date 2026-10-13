namespace OttoStart.Panel;

/// <summary>One monitor as the panel sees it at open time: bounds, work area, its taskbar (if any), DPI scale.</summary>
public sealed record MonitorSnapshot(IntPtr Handle, PixelRect Bounds, PixelRect WorkArea, PixelRect? Taskbar, double Scale)
{
    public PanelGeometry Place() => PanelPlacement.Compute(Bounds, WorkArea, Taskbar, Scale);

    public override string ToString() =>
        $"monitor {Bounds}, work area {WorkArea}, taskbar {(Taskbar is { } t ? t.ToString() : "none")}, scale {Scale:0.##}";
}
