using System.Globalization;
using System.Windows.Data;

namespace CardFactory.ProfitLoss.App.Converters;

/// <summary>Branch band (4 Dec 2026): Flooid's "14:00 - 15:00" shown as "2pm". Display only.</summary>
public sealed class ShortHourConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is string band && band.Contains(':') ? MainWindow.ShortHour(band) : value ?? string.Empty;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}
