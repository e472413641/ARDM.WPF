using System;
using System.Globalization;
using System.Linq;
using System.Windows;
using System.Windows.Data;

namespace ARDM.WPF.Converters
{
    public class TypeMatchVisibilityConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var type = value?.ToString()?.ToLowerInvariant() ?? string.Empty;
            var allowed = (parameter?.ToString() ?? string.Empty).Split('|');
            if (allowed.Contains(type)) return Visibility.Visible;
            if (allowed.Contains("default") && (type == "string" || string.IsNullOrEmpty(type))) return Visibility.Visible;
            return Visibility.Collapsed;
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
