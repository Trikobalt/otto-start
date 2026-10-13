namespace OttoStart.ViewModels;

/// <summary>The 1 px line between groups of a popup menu.</summary>
public sealed class MenuSeparatorViewModel
{
    public static readonly MenuSeparatorViewModel Instance = new();

    private MenuSeparatorViewModel()
    {
    }
}
