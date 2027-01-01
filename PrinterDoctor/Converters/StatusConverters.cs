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
                DiagnosticStatus.Ok => new SolidColorBrush(Color.FromRgb(230, 255, 230)),      // Classic light green
                DiagnosticStatus.Warning => new SolidColorBrush(Color.FromRgb(255, 250, 205)), // Classic lemon/cream
                DiagnosticStatus.Error => new SolidColorBrush(Color.FromRgb(255, 228, 225)),   // Classic pale red
                _ => new SolidColorBrush(Color.FromRgb(230, 240, 255))                         // Classic pale blue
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
                DiagnosticStatus.Ok => new SolidColorBrush(Color.FromRgb(0, 112, 0)),          // Classic Green
                DiagnosticStatus.Warning => new SolidColorBrush(Color.FromRgb(140, 75, 0)),    // Classic Amber/Brown
                DiagnosticStatus.Error => new SolidColorBrush(Color.FromRgb(185, 0, 0)),       // Classic Crimson
                _ => new SolidColorBrush(Color.FromRgb(0, 0, 139))                             // Classic Navy
            };
        }
        return Brushes.Black;
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
