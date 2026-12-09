using System.Globalization;
using System.Windows;
using System.Windows.Data;

namespace PTICA;

// Класс StringToVisibilityConverter: конвертер строки в видимость WPF.
public sealed class StringToVisibilityConverter : IValueConverter
{
    // Функция Convert: выполняет значимую функцию компонента.
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        => string.IsNullOrEmpty(value as string) ? Visibility.Collapsed : Visibility.Visible;

    // Функция ConvertBack: выполняет значимую функцию компонента.
    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        => throw new NotSupportedException();
}
