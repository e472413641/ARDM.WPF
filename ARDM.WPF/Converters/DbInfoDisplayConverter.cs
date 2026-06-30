using System;
using System.Globalization;
using System.Windows.Data;
using ARDM.Core.Models;

namespace ARDM.WPF.Converters
{
    public class DbInfoDisplayConverter : IMultiValueConverter
    {
        public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
        {
            if (values == null || values.Length == 0 || !(values[0] is DbInfo db))
                return string.Empty;

            return string.IsNullOrEmpty(db.CustomName)
                ? Infrastructure.LocalizationManager.Instance.Format("DbKeysFormat", db.Index, db.Keys)
                : Infrastructure.LocalizationManager.Instance.Format("DbCustomKeysFormat", db.CustomName, db.Keys);
        }

        public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
            throw new NotSupportedException();
    }
}
