using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using CardFactory.ProfitLoss.App.ViewModels;

namespace CardFactory.ProfitLoss.App;

/// <summary>
/// Branch Performance › Performance (owner, 4 Dec 2026, concepts P1 + P2 in BRANCH7.png): the day as a
/// chart - Sales (a line), Transactions (bars) or ABV (a line against the ABV target) - beside the hours in
/// time order, each with its transactions and ABV. Pointing at an hour in either lights it up in both and
/// shows that hour's figures on the chart. Everything comes from <see cref="MainViewModel.BranchHours"/>
/// (Flooid's Branch Performance report); display only, nothing is worked out differently.
/// </summary>
public partial class MainWindow
{
    private enum BranchMetric { Sales, Transactions, Abv }

    private BranchMetric _branchMetric = BranchMetric.Sales;
    private string? _branchHover;
    private readonly Dictionary<string, Border> _branchListRows = new();
    private readonly Dictionary<string, Point> _branchChartPoints = new();
    private Border? _branchChartTip;

    private static readonly Brush ChartBlue = new SolidColorBrush(Color.FromRgb(0x00, 0x5B, 0xBB));
    private static readonly Brush ChartYellow = new SolidColorBrush(Color.FromRgb(0xFF, 0xC9, 0x07));
    private static readonly Brush ChartTrack = new SolidColorBrush(Color.FromRgb(0xEE, 0xF3, 0xFA));
    private static readonly Brush ChartGood = new SolidColorBrush(Color.FromRgb(0x1D, 0x8F, 0x4E));
    private static readonly Brush ChartBad = new SolidColorBrush(Color.FromRgb(0xC5, 0x3D, 0x46));
    private static readonly Brush HoverRow = new SolidColorBrush(Color.FromRgb(0xE3, 0xEC, 0xF7));

    private void BranchChartMetric_Click(object sender, RoutedEventArgs e)
    {
        _branchMetric = sender == BranchChartTransactionsButton ? BranchMetric.Transactions
                      : sender == BranchChartAbvButton ? BranchMetric.Abv
                      : BranchMetric.Sales;
        BranchChartSalesButton.Tag = _branchMetric == BranchMetric.Sales ? "Active" : null;
        BranchChartTransactionsButton.Tag = _branchMetric == BranchMetric.Transactions ? "Active" : null;
        BranchChartAbvButton.Tag = _branchMetric == BranchMetric.Abv ? "Active" : null;
        DrawBranchPerformance();
    }

    private void BranchChart_ViewModelChanged(string? property)
    {
        if (_branchDetail != BranchDetail.Performance) return;
        if (property is nameof(MainViewModel.BranchTotalSales) or nameof(MainViewModel.BranchTotalTransactions)
            or nameof(MainViewModel.BranchTotalUnits) or nameof(MainViewModel.AbvTarget)
            or nameof(MainViewModel.BranchBestHourText))
            QueueBranchDraw();
    }

    // The view model sets the totals before it has finished with the hours, so the drawing waits until
    // it is done (one redraw however many figures changed).
    private bool _branchDrawQueued;
    private void QueueBranchDraw()
    {
        if (_branchDrawQueued) return;
        _branchDrawQueued = true;
        Dispatcher.BeginInvoke(new Action(() => { _branchDrawQueued = false; DrawBranchPerformance(); }),
            System.Windows.Threading.DispatcherPriority.Background);
    }

    private void BranchChartCanvas_SizeChanged(object sender, SizeChangedEventArgs e) => DrawBranchChart();

    /// <summary>The hours with figures, in time order as the report lists them.</summary>
    private List<BranchHourlyRowViewModel> BranchChartHours() =>
        DataContext is MainViewModel vm
            ? vm.BranchHours.Where(h => h.Sales != 0m || h.Transactions != 0).ToList()
            : new List<BranchHourlyRowViewModel>();

    /// <summary>"09:00 - 10:00" → "9am"; anything else is shown as it is.</summary>
    internal static string ShortHour(string band)
    {
        var start = band.Split('-')[0].Trim();
        if (TimeSpan.TryParse(start, CultureInfo.InvariantCulture, out var t))
        {
            var h = t.Hours;
            return (h % 12 == 0 ? 12 : h % 12).ToString(CultureInfo.InvariantCulture) + (h < 12 ? "am" : "pm");
        }
        return start;
    }

    private void DrawBranchPerformance()
    {
        DrawBranchHourList();
        DrawBranchChart();
    }

    private void DrawBranchHourList()
    {
        if (BranchHourList is null || DataContext is not MainViewModel vm) return;
        BranchHourList.Children.Clear();
        _branchListRows.Clear();
        var hours = BranchChartHours();
        if (hours.Count == 0) return;

        var maxSales = Math.Max(1m, hours.Max(h => h.Sales));
        var maxTrans = Math.Max(1, hours.Max(h => h.Transactions));
        var maxAbv = Math.Max(0.01m, hours.Max(h => h.Abv));
        var target = vm.AbvTarget;
        Brush AbvBrush(decimal abv) => target > 0m ? (abv >= target ? ChartGood : ChartBad) : Res("CfInk");

        foreach (var h in hours)
        {
            var best = h.Sales == maxSales;
            var (fraction, main, mainBrush) = _branchMetric switch
            {
                BranchMetric.Transactions => ((double)h.Transactions / maxTrans, h.Transactions.ToString("N0", CultureInfo.CurrentCulture), Res("CfInk")),
                BranchMetric.Abv => ((double)(h.Abv / maxAbv), "£" + h.Abv.ToString("N2", CultureInfo.CurrentCulture), AbvBrush(h.Abv)),
                _ => ((double)(h.Sales / maxSales), "£" + h.Sales.ToString("N2", CultureInfo.CurrentCulture), Res("CfInk")),
            };

            var grid = new Grid { Height = 30 };   // about ten hours fit without scrolling
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(50) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(66) });

            var label = new TextBlock
            {
                Text = (best ? "★ " : "") + ShortHour(h.TimeBand), FontFamily = new FontFamily("Arial"), FontSize = 11.5,
                FontWeight = FontWeights.Bold, Foreground = Res("CfInk"), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 0, 0),
            };
            grid.Children.Add(label);

            var middle = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(4, 0, 6, 0) };
            var track = new Border { Height = 8, CornerRadius = new CornerRadius(4), Background = ChartTrack, ClipToBounds = true };
            var fill = new Border
            {
                CornerRadius = new CornerRadius(4), Background = best ? ChartYellow : ChartBlue, HorizontalAlignment = HorizontalAlignment.Left,
                RenderTransformOrigin = new Point(0, 0.5), RenderTransform = new ScaleTransform(Math.Clamp(fraction, 0.02, 1), 1),
            };
            track.Child = fill;
            middle.Children.Add(track);

            // The second line: the two figures the chart isn't showing in the main column.
            var second = new TextBlock { FontFamily = new FontFamily("Arial"), FontSize = 9.5, Foreground = Res("CfMuted"), Margin = new Thickness(0, 1, 0, 0) };
            var sales = "£" + h.Sales.ToString("N2", CultureInfo.CurrentCulture);
            var trans = h.Transactions.ToString("N0", CultureInfo.CurrentCulture) + " trans";
            var abv = new System.Windows.Documents.Run("£" + h.Abv.ToString("N2", CultureInfo.CurrentCulture)) { FontWeight = FontWeights.Bold, Foreground = AbvBrush(h.Abv) };
            switch (_branchMetric)
            {
                case BranchMetric.Transactions:
                    second.Inlines.Add(sales + " · ABV "); second.Inlines.Add(abv); break;
                case BranchMetric.Abv:
                    second.Inlines.Add(sales + " · " + trans); break;
                default:
                    second.Inlines.Add(trans + " · ABV "); second.Inlines.Add(abv); break;
            }
            middle.Children.Add(second);
            Grid.SetColumn(middle, 1);
            grid.Children.Add(middle);

            var value = new TextBlock
            {
                Text = main, FontFamily = new FontFamily("Arial"), FontSize = 11.5, FontWeight = FontWeights.Bold, Foreground = mainBrush,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0),
            };
            Grid.SetColumn(value, 2);
            grid.Children.Add(value);

            var row = new Border
            {
                Child = grid, BorderBrush = Res("CfLineSoft"), BorderThickness = new Thickness(0, 0, 0, 1), CornerRadius = new CornerRadius(6),
                Background = RowBackground(h.TimeBand, best), Cursor = Cursors.Hand,
            };
            var band = h.TimeBand;
            row.MouseEnter += (_, _) => SetBranchHover(band);
            row.MouseLeave += (_, _) => SetBranchHover(null);
            _branchListRows[band] = row;
            BranchHourList.Children.Add(row);
        }
    }

    private Brush RowBackground(string band, bool best)
    {
        if (band == _branchHover) return HoverRow;
        if (!best) return Brushes.Transparent;
        return new LinearGradientBrush(Color.FromRgb(0xFF, 0xF6, 0xD6), Colors.White, new Point(0, 0), new Point(1, 0)) { };
    }

    private void DrawBranchChart()
    {
        if (BranchChartCanvas is null || DataContext is not MainViewModel vm) return;
        var canvas = BranchChartCanvas;
        canvas.Children.Clear();
        _branchChartPoints.Clear();
        _branchChartTip = null;
        var hours = BranchChartHours();
        var width = canvas.ActualWidth;
        var height = canvas.ActualHeight;
        if (hours.Count == 0 || width < 50 || height < 60) return;

        const double left = 26, right = 26, top = 24, bottom = 22;
        var plotW = width - left - right;
        var plotH = height - top - bottom;
        var n = hours.Count;
        double X(int i) => n == 1 ? left + plotW / 2 : left + i * plotW / (n - 1);
        var target = vm.AbvTarget;
        var topSales = hours.Max(h => h.Sales);

        // Value range for the chosen measure. ABV is drawn between a little under the lowest hour (or the
        // target) and a little over the highest, so differences of pence show.
        double Value(BranchHourlyRowViewModel h) => _branchMetric switch
        {
            BranchMetric.Transactions => h.Transactions,
            BranchMetric.Abv => (double)h.Abv,
            _ => (double)h.Sales,
        };
        var values = hours.Select(Value).ToList();
        double lo = 0, hi = Math.Max(1, values.Max());
        if (_branchMetric == BranchMetric.Abv)
        {
            var all = values.Concat(target > 0m ? new[] { (double)target } : Array.Empty<double>()).ToList();
            lo = Math.Max(0, all.Min() - 0.4);
            hi = all.Max() + 0.3;
        }
        double Y(double v) => top + plotH - (v - lo) / Math.Max(0.0001, hi - lo) * plotH;

        TextBlock Label(string text, Brush brush, double size = 10.5, bool bold = true) => new()
        {
            Text = text, FontFamily = new FontFamily("Arial"), FontSize = size, Foreground = brush,
            FontWeight = bold ? FontWeights.Bold : FontWeights.Normal,
        };
        void Centre(UIElement e, double x, double y)
        {
            e.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            Canvas.SetLeft(e, x - e.DesiredSize.Width / 2);
            Canvas.SetTop(e, y);
            canvas.Children.Add(e);
        }

        // Hour labels along the bottom.
        for (var i = 0; i < n; i++) Centre(Label(ShortHour(hours[i].TimeBand), Res("CfMuted"), 10, false), X(i), height - 16);

        if (_branchMetric == BranchMetric.Abv && target > 0m)
        {
            var ty = Y((double)target);
            canvas.Children.Add(new Line
            {
                X1 = 4, X2 = width - 4, Y1 = ty, Y2 = ty, Stroke = ChartYellow, StrokeThickness = 2, StrokeDashArray = new DoubleCollection { 4, 3 },
            });
            var tl = Label("ABV target £" + target.ToString("N2", CultureInfo.CurrentCulture), new SolidColorBrush(Color.FromRgb(0x8A, 0x6A, 0x00)), 10);
            Canvas.SetLeft(tl, 6); Canvas.SetTop(tl, ty + 3);
            canvas.Children.Add(tl);
        }

        if (_branchMetric == BranchMetric.Transactions)
        {
            var barW = Math.Min(44, plotW / Math.Max(1, n) * 0.6);
            for (var i = 0; i < n; i++)
            {
                var y = Y(values[i]);
                var bar = new Rectangle
                {
                    Width = barW, Height = Math.Max(2, top + plotH - y), RadiusX = 5, RadiusY = 5,
                    Fill = hours[i].Sales == topSales ? ChartYellow : ChartBlue,
                };
                Canvas.SetLeft(bar, X(i) - barW / 2); Canvas.SetTop(bar, y);
                canvas.Children.Add(bar);
                Centre(Label(hours[i].Transactions.ToString("N0", CultureInfo.CurrentCulture), Res("CfInk")), X(i), y - 15);
                _branchChartPoints[hours[i].TimeBand] = new Point(X(i), y);
            }
        }
        else
        {
            var points = new PointCollection(Enumerable.Range(0, n).Select(i => new Point(X(i), Y(values[i]))));
            if (_branchMetric == BranchMetric.Sales && n > 1)
            {
                var area = new PointCollection(points) { new Point(X(n - 1), top + plotH), new Point(X(0), top + plotH) };
                canvas.Children.Add(new Polygon
                {
                    Points = area,
                    Fill = new LinearGradientBrush(Color.FromArgb(0x4D, 0x00, 0x5B, 0xBB), Color.FromArgb(0x00, 0x00, 0x5B, 0xBB), 90),
                });
            }
            canvas.Children.Add(new Polyline { Points = points, Stroke = ChartBlue, StrokeThickness = 3, StrokeLineJoin = PenLineJoin.Round });
            for (var i = 0; i < n; i++)
            {
                var h = hours[i];
                var good = target <= 0m || h.Abv >= target;
                var dotFill = _branchMetric == BranchMetric.Abv ? (good ? ChartGood : ChartBad)
                            : h.Sales == topSales ? ChartYellow : Res("CfDeepBlue");
                var r = h.Sales == topSales && _branchMetric == BranchMetric.Sales ? 6 : 4.5;
                var dot = new Ellipse { Width = r * 2, Height = r * 2, Fill = dotFill, Stroke = Brushes.White, StrokeThickness = 2 };
                Canvas.SetLeft(dot, points[i].X - r); Canvas.SetTop(dot, points[i].Y - r);
                canvas.Children.Add(dot);
                var text = _branchMetric == BranchMetric.Abv
                    ? "£" + h.Abv.ToString("N2", CultureInfo.CurrentCulture)
                    : "£" + h.Sales.ToString("N0", CultureInfo.CurrentCulture);
                Centre(Label(text, _branchMetric == BranchMetric.Abv ? (good ? ChartGood : ChartBad) : Res("CfInk")), points[i].X, points[i].Y - 19);
                _branchChartPoints[h.TimeBand] = points[i];
            }
        }

        // Invisible columns over each hour: pointing at one lights it up here and in the list.
        var slot = n == 1 ? plotW : plotW / (n - 1);
        for (var i = 0; i < n; i++)
        {
            var band = hours[i].TimeBand;
            var hit = new Rectangle { Width = slot, Height = height, Fill = Brushes.Transparent, Cursor = Cursors.Hand };
            Canvas.SetLeft(hit, X(i) - slot / 2); Canvas.SetTop(hit, 0);
            hit.MouseEnter += (_, _) => SetBranchHover(band);
            hit.MouseLeave += (_, _) => SetBranchHover(null);
            canvas.Children.Add(hit);
        }

        _branchChartTip = new Border
        {
            Background = Res("CfInk"), CornerRadius = new CornerRadius(8), Padding = new Thickness(10, 6, 10, 6),
            IsHitTestVisible = false, Visibility = Visibility.Collapsed,
        };
        canvas.Children.Add(_branchChartTip);
        UpdateBranchHover();
    }

    private void SetBranchHover(string? band)
    {
        if (_branchHover == band) return;
        _branchHover = band;
        UpdateBranchHover();
    }

    /// <summary>Lights the pointed-at hour in the list and shows its figures on the chart. Moves and
    /// recolours what is there already - nothing is redrawn under the mouse.</summary>
    private void UpdateBranchHover()
    {
        var hours = BranchChartHours();
        var topSales = hours.Count == 0 ? 0m : hours.Max(h => h.Sales);
        foreach (var h in hours)
            if (_branchListRows.TryGetValue(h.TimeBand, out var row)) row.Background = RowBackground(h.TimeBand, h.Sales == topSales);

        if (_branchChartTip is null || BranchChartCanvas is null) return;
        var hour = hours.FirstOrDefault(h => h.TimeBand == _branchHover);
        if (hour is null || !_branchChartPoints.TryGetValue(hour.TimeBand, out var p))
        {
            _branchChartTip.Visibility = Visibility.Collapsed;
            return;
        }

        var text = new StackPanel();
        text.Children.Add(new TextBlock
        {
            Text = ShortHour(hour.TimeBand) + " · £" + hour.Sales.ToString("N2", CultureInfo.CurrentCulture),
            Foreground = Brushes.White, FontFamily = new FontFamily("Arial"), FontSize = 11, FontWeight = FontWeights.Bold,
        });
        text.Children.Add(new TextBlock
        {
            Text = hour.Transactions.ToString("N0", CultureInfo.CurrentCulture) + " trans · ABV £" + hour.Abv.ToString("N2", CultureInfo.CurrentCulture)
                 + " · AUB " + hour.Aub.ToString("N2", CultureInfo.CurrentCulture),
            Foreground = new SolidColorBrush(Color.FromRgb(0xD6, 0xE4, 0xF5)), FontFamily = new FontFamily("Arial"), FontSize = 10.5, Margin = new Thickness(0, 2, 0, 0),
        });
        _branchChartTip.Child = text;
        _branchChartTip.Visibility = Visibility.Visible;
        _branchChartTip.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var w = _branchChartTip.DesiredSize.Width;
        var x = Math.Clamp(p.X - w / 2, 0, Math.Max(0, BranchChartCanvas.ActualWidth - w));
        var y = p.Y + 14;
        if (y + _branchChartTip.DesiredSize.Height > BranchChartCanvas.ActualHeight - 18) y = p.Y - 24 - _branchChartTip.DesiredSize.Height;
        Canvas.SetLeft(_branchChartTip, x);
        Canvas.SetTop(_branchChartTip, Math.Max(0, y));
    }
}
