namespace OttoStart.ViewModels;

/// <summary>A popup menu's rows: <see cref="MenuItemViewModel"/>s and <see cref="MenuSeparatorViewModel"/>s, in order.</summary>
public sealed class PopupMenuViewModel(IReadOnlyList<object> items)
{
    public IReadOnlyList<object> Items { get; } = items;

    /// <summary>The selectable rows, in order (separators left out).</summary>
    public IEnumerable<MenuItemViewModel> MenuItems => Items.OfType<MenuItemViewModel>();

    /// <summary>The item with this label, or null (tests and the view's keyboard handling).</summary>
    public MenuItemViewModel? Find(string label) => MenuItems.FirstOrDefault(i => i.Label == label);
}
