using System.Globalization;
using System.Windows.Data;
using System.Windows.Media;

namespace CardFactory.ProfitLoss.App.Converters;

/// <summary>
/// Team dashboard L2 (owner, 4 Dec 2026): the ring beside Team Sales. Turns actual and target into
/// the dash of an Ellipse's stroke so the ring fills to the share of the target reached (full at
/// 100% or more). The parameter is the ring's circumference in stroke widths. Display only.
/// </summary>
public sealed class TargetRingDashConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture)
    {
        var circumference = double.TryParse(parameter as string, NumberStyles.Float, CultureInfo.InvariantCulture, out var c) ? c : 26;
        var ratio = TargetMaths.Ratio(values) is { } r ? Math.Clamp(r, 0d, 1d) : 0d;
        // A dash of 0 still draws a dot with some caps; Flat caps and a tiny dash show nothing.
        return new DoubleCollection { Math.Max(0.0001, ratio * circumference), circumference * 2 };
    }

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

/// <summary>The ring's middle: "106%" of target, or "—" with no target yet. Display only.</summary>
public sealed class TargetPercentConverter : IMultiValueConverter
{
    public object Convert(object[] values, Type targetType, object parameter, CultureInfo culture) =>
        TargetMaths.Ratio(values) is { } r ? Math.Floor(r * 100).ToString("0", CultureInfo.InvariantCulture) + "%" : "—";

    public object[] ConvertBack(object value, Type[] targetTypes, object parameter, CultureInfo culture) =>
        throw new NotSupportedException();
}

internal static class TargetMaths
{
    public static double? Ratio(object[] values)
    {
        if (values.Length < 2) return null;
        var actual = ToDouble(values[0]);
        var target = ToDouble(values[1]);
        if (target is not > 0 || actual is null) return null;
        return Math.Max(0d, actual.Value / target.Value);
    }

    private static double? ToDouble(object? value) => value switch
    {
        decimal d => (double)d,
        double d => d,
        int i => i,
        float f => f,
        _ => null,
    };
}
