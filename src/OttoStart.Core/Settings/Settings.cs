namespace OttoStart.Core.Settings;

/// <summary>
/// The user's settings (round 3 handoff <c>settings.schema.json</c>, settings.json). Immutable; <see cref="Clamped"/>
/// forces every number into its range. <see cref="StartAtSignIn"/> is only a mirror: the Run value in the registry is
/// the truth (overrides round 3 #2).
/// </summary>
public sealed record Settings
{
    public const int MinColumns = 4;
    public const int MaxColumns = 8;
    public const int MinRows = 1;
    public const int MaxRows = 5;
    public const int MinHeightPercent = 50;
    public const int MaxHeightPercent = 90;
    public const int HeightPercentStep = 5;

    public static Settings Default { get; } = new();

    /// <summary>A lone Win press, Ctrl+Esc and a left-click on Start open Otto Start (R3 wires the effect).</summary>
    public bool ReplaceStartButton { get; init; }

    public bool StartAtSignIn { get; init; }

    /// <summary>Pinned grid columns, <see cref="MinColumns"/> to <see cref="MaxColumns"/>.</summary>
    public int PinnedColumns { get; init; } = 8;

    /// <summary>Most Pinned rows before "Show all", <see cref="MinRows"/> to <see cref="MaxRows"/>.</summary>
    public int PinnedRowsMax { get; init; } = 4;

    /// <summary>Panel height as a percentage of the work area, 50 to 90 in steps of 5.</summary>
    public int MenuHeightPercent { get; init; } = 75;

    public MenuPosition Position { get; init; } = MenuPosition.Left;

    /// <summary>Cells in the Newly installed row: floor(columns / 2).</summary>
    public int NewlyInstalledCells => PinnedColumns / 2;

    /// <summary>This settings object with every number in range (height rounded to the nearest step of 5).</summary>
    public Settings Clamped() => this with
    {
        PinnedColumns = Math.Clamp(PinnedColumns, MinColumns, MaxColumns),
        PinnedRowsMax = Math.Clamp(PinnedRowsMax, MinRows, MaxRows),
        MenuHeightPercent = ClampPercent(MenuHeightPercent),
        Position = Enum.IsDefined(Position) ? Position : MenuPosition.Left,
    };

    private static int ClampPercent(int value)
    {
        var clamped = Math.Clamp(value, MinHeightPercent, MaxHeightPercent);
        return (int)Math.Round(clamped / (double)HeightPercentStep, MidpointRounding.AwayFromZero) * HeightPercentStep;
    }
}
