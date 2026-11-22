using OttoStart.Core.Settings;

namespace OttoStart.Panel;

/// <summary>One monitor as the panel sees it at open time: bounds, work area, its taskbar (if any), DPI scale.</summary>
public sealed record MonitorSnapshot(IntPtr Handle, PixelRect Bounds, PixelRect WorkArea, PixelRect? Taskbar, double Scale)
{
    public PanelGeometry Place(Settings? settings = null) => PanelPlacement.Compute(Bounds, WorkArea, Taskbar, Scale, settings);

    public override string ToString() =>
        $"monitor {Bounds}, work area {WorkArea}, taskbar {(Taskbar is { } t ? t.ToString() : "none")}, scale {Scale:0.##}";
}
