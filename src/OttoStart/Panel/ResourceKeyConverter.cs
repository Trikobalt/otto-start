using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace OttoStart.Panel;

/// <summary>Looks a resource key (e.g. a glyph key from <c>Theme/Glyphs.xaml</c>) up in the application's resources.</summary>
public sealed class ResourceKeyConverter : IValueConverter
{
    public object? Convert(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        value is string key ? Application.Current?.TryFindResource(key) : null;

    public object ConvertBack(object? value, Type targetType, object? parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
