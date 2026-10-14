namespace OttoStart.Panel;

/// <summary>Where keyboard focus is: a zone and the item's index in it (0 for the search field and single buttons).</summary>
public readonly record struct NavPosition(NavZone Zone, int Index)
{
    public static readonly NavPosition Search = new(NavZone.Search, 0);
    public static readonly NavPosition Power = new(NavZone.Power, 0);
}
