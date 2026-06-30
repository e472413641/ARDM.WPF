using System;
using System.Globalization;
using System.Windows.Data;

namespace ARDM.WPF.Infrastructure
{
    public class LocConverter : IValueConverter
    {
        public static readonly LocConverter Instance = new LocConverter();

        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            var key = parameter as string;
            return string.IsNullOrEmpty(key)
                ? string.Empty
                : LocalizationManager.Instance.Get(key);
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
