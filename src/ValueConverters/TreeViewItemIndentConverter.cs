using System.Globalization;
using Avalonia.Data.Converters;

namespace ClassicDiagnostics.Avalonia.ValueConverters;

/// <summary>
///     Converts a TreeViewItem level plus indent size into a left margin.
///     Avalonia 12 ships <c>Avalonia.Controls.Converters.TreeViewItemIndentConverter</c>,
///     but Avalonia 11 does not, so the tool carries its own copy.
/// </summary>
internal class TreeViewItemIndentConverter : IMultiValueConverter
{
    public static TreeViewItemIndentConverter Instance { get; } = new();

    public object? Convert(IList<object?> values, Type targetType, object? parameter, CultureInfo culture)
    {
        if (values.Count > 1 && values[0] is int level && values[1] is double indent)
        {
            return new Thickness(indent * level, 0, 0, 0);
        }

        return new Thickness(0);
    }
}
