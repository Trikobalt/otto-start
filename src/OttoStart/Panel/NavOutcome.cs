namespace OttoStart.Panel;

/// <summary>The result of a navigation key (<see cref="PanelNavigator.Move"/>).</summary>
public readonly record struct NavOutcome(NavActionKind Kind, NavPosition Target)
{
    public static readonly NavOutcome None = new(NavActionKind.None, default);

    public static NavOutcome FocusOn(NavPosition target) => new(NavActionKind.Focus, target);
}
