using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;
using PrinterDoctor.Models;

namespace PrinterDoctor.Converters;

public class StatusToBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is DiagnosticStatus status)
        {
            return status switch
            {
                DiagnosticStatus.Ok => new SolidColorBrush(Color.FromRgb(220, 252, 231)),      // #DCFCE7
                DiagnosticStatus.Warning => new SolidColorBrush(Color.FromRgb(254, 243, 199)), // #FEF3C7
                DiagnosticStatus.Error => new SolidColorBrush(Color.FromRgb(254, 226, 226)),   // #FEE2E2
                _ => new SolidColorBrush(Color.FromRgb(219, 234, 254))                         // #DBEAFE
            };
        }
        return Brushes.Transparent;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

public class StatusToForegroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        if (value is DiagnosticStatus status)
        {
            return status switch
            {
                DiagnosticStatus.Ok => new SolidColorBrush(Color.FromRgb(22, 101, 52)),        // #166534
                DiagnosticStatus.Warning => new SolidColorBrush(Color.FromRgb(146, 64, 14)),   // #92400E
                DiagnosticStatus.Error => new SolidColorBrush(Color.FromRgb(153, 27, 27)),     // #991B1B
                _ => new SolidColorBrush(Color.FromRgb(30, 64, 175))                           // #1E40AF
            };
        }
        return Brushes.Black;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
