namespace OttoStart.Tests.Theme;

/// <summary>
/// The test classes that load the theme XAML (Application.LoadComponent) run one at a time: loading the same BAML on
/// several STA threads at once made a test fail now and then (step 13 review fixes).
/// </summary>
[CollectionDefinition(Name)]
public sealed class ThemeLoading
{
    public const string Name = "Theme XAML loading";
}
