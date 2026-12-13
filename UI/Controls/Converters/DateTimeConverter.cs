using Core.Librarys;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Media;

namespace UI.Controls.Converters
{
    [ValueConversion(typeof(object), typeof(string))]
    public class DateTimeConverter : IValueConverter
    {
        public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
        {
            if (!(value is DateTime))
            {
                return L10n.T("参数错误", "Invalid");
            }
            var dateTime = (DateTime)value;
            string pre = L10n.FormatDate(dateTime);
            if (dateTime.Date == DateTime.Now.Date)
            {
                pre = L10n.T("今天", "Today");
            }
            else if (dateTime.Date == DateTime.Now.Date.AddDays(-1).Date)
            {
                pre = L10n.T("昨天", "Yesterday");
            }

            return L10n.IsEnglish ? $"{pre} {dateTime:HH:00}" : $"{pre} {dateTime:HH点}";
        }

        public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture)
        {
            throw new NotImplementedException();
        }
    }
}
