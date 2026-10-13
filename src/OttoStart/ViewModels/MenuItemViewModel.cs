using System.Windows.Input;

namespace OttoStart.ViewModels;

/// <summary>
/// One row of a popup menu (right-click or power menu): a Fluent glyph (<see cref="GlyphKey"/> is its key in
/// <c>Theme/Glyphs.xaml</c>), a label, and the command. A disabled item is shown dimmed and does nothing.
/// </summary>
public sealed class MenuItemViewModel(string glyphKey, string label, Action execute, bool isEnabled = true)
{
    public string GlyphKey { get; } = glyphKey;

    public string Label { get; } = label;

    public bool IsEnabled { get; } = isEnabled;

    public ICommand Command { get; } = new RelayCommand(() =>
    {
        if (isEnabled)
            execute();
    });
}
