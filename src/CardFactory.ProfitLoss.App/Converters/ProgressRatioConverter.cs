using System.Globalization;
using System.Windows.Data;

namespace CardFactory.ProfitLoss.App.Converters;

/// <summary>
/// Team dashboard cards (4 Dec 2026): how far the actual figure is towards its target, 0 to 1,
/// for the yellow bar's width. No target (or nothing yet) gives an empty bar. Display only -
/// no figure is worked out differently.
/// </summary>
public sealed class ProgressRatioConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        if (values.Length < 2) return 0d;
        var actual = ToDouble(values[0]);
        var target = ToDouble(values[1]);
        if (target is not > 0 || actual is null) return 0d;
        return Math.Clamp(actual.Value / target.Value, 0d, 1d);
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();

    private static double? ToDouble(object? value) => value switch
    {
        decimal d => (double)d,
        double d => d,
        int i => i,
        float f => f,
        _ => null,
    };
}
