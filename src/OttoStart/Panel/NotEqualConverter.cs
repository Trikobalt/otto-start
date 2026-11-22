using System.Globalization;
using System.Windows.Data;

namespace OttoStart.Panel;

/// <summary>True while the first two bound values differ: a stepper button is enabled until its value reaches the end of the range.</summary>
public sealed class NotEqualConverter : IMultiValueConverter
{
    public static NotEqualConverter Instance { get; } = new();

    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        values.Length < 2 || !Equals(values[0], values[1]);

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
