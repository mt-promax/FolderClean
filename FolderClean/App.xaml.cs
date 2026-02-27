using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace FolderClean;

public partial class App : Application
{
}

/// <summary>
/// Converts bool to Visibility with inverse logic: true → Collapsed, false → Visible.
/// Used for elements that should be hidden when IsDeleting=true (e.g. delete buttons
/// that are replaced by a Cancel delete button while deletion is running).
/// </summary>
public class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
