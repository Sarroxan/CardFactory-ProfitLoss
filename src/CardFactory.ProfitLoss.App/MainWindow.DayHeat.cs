using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using CardFactory.ProfitLoss.App.ViewModels;

namespace CardFactory.ProfitLoss.App;

/// <summary>
/// Branch Performance › By hour on a single day (owner, 4 Dec 2026, concept D3 in BYHOUR4.png): each hour a heat
/// tile coloured by its P&amp;L against the ABV target - green above, red below, stronger the further off - nine
/// across (opening to 5pm on a normal day), later hours by scrolling. Clicking an hour shows its figures and what
/// it would take to break even. The same figures as the table it replaces (MainWindow.ByHour.cs): an hour's P&amp;L
/// is its sales − ABV target × its transactions, gift cards in (none without transactions); the day's P&amp;L is the
/// Reports tab's own (<see cref="MainViewModel.TotalProfitLoss"/>). Display only.
/// </summary>
public partial class MainWindow
{
    private const int DayHeatVisibleHours = 9;
    private const double DayHeatGap = 5;
    private string? _dayHeatSelected;
    private readonly Dictionary<string, Border> _dayHeatTiles = new();

    private static readonly Color DayHeatGreen = Color.FromRgb(0x35, 0xC4, 0x6F);
    private static readonly Color DayHeatRed = Color.FromRgb(0xE5, 0x5A, 0x64);
    private static readonly Brush DayHeatDarkGreen = new SolidColorBrush(Color.FromRgb(0x0B, 0x5A, 0x2B));
    private static readonly Brush DayHeatDarkRed = new SolidColorBrush(Color.FromRgb(0x8A, 0x1F, 0x28));

    private List<BranchHourlyRowViewModel> DayHeatHours() =>
        DataContext is MainViewModel vm
            ? vm.BranchHours.Where(h => h.Sales != 0m || h.Transactions != 0).ToList()
            : new List<BranchHourlyRowViewModel>();

    private static decimal DayHeatPl(BranchHourlyRowViewModel h, decimal target) =>
        h.Transactions > 0 ? h.Sales - target * h.Transactions : 0m;

    private static string Money(decimal v) => "£" + Math.Abs(v).ToString("N2", CultureInfo.CurrentCulture);
    private static string SignedMoney(decimal v) => (v >= 0m ? "+" : "−") + Money(v);
    private static string SignedWhole(decimal v) => (v >= 0m ? "+£" : "−£") + Math.Abs(Math.Round(v)).ToString("N0", CultureInfo.CurrentCulture);

    /// <summary>"09:00 - 10:00" → "9am – 10am".</summary>
    private static string HourSpan(string band)
    {
        var parts = band.Split('-');
        return parts.Length == 2 ? ShortHour(parts[0]) + " – " + ShortHour(parts[1]) : ShortHour(band);
    }

    private void DrawDayHeat()
    {
        if (BranchDayHeatPanel is null || DataContext is not MainViewModel vm) return;
        DayHeatTiles.Children.Clear();
        _dayHeatTiles.Clear();
        DayHeatDetail.Children.Clear();
        DayHeatSummary.Children.Clear();

        var hours = DayHeatHours();
        var target = vm.AbvTarget;
        var note = hours.Count == 0 ? "No figures yet · Refresh to pull Branch Performance."
                 : target <= 0m ? "Set an ABV target to see the P&L hour by hour."
                 : null;
        DayHeatNote.Text = note ?? string.Empty;
        DayHeatNoteBox.Visibility = note is null ? Visibility.Collapsed : Visibility.Visible;
        if (note is not null) return;

        DayHeatRule.Text = "each hour: sales − ABV target £" + target.ToString("N2", CultureInfo.CurrentCulture) + " × transactions (gift cards in)";
        var largest = Math.Max(1m, hours.Max(h => Math.Abs(DayHeatPl(h, target))));

        // Start on the worst hour - the one worth looking at - unless one is already chosen.
        if (_dayHeatSelected is null || hours.All(h => h.TimeBand != _dayHeatSelected))
            _dayHeatSelected = hours.OrderBy(h => DayHeatPl(h, target)).First().TimeBand;

        var width = DayHeatTileWidth();
        foreach (var h in hours)
        {
            var pl = DayHeatPl(h, target);
            var strength = (double)(Math.Abs(pl) / largest);
            var colour = pl >= 0m ? DayHeatGreen : DayHeatRed;
            var alpha = (byte)Math.Round(255 * (0.15 + 0.8 * strength));

            var content = new StackPanel();
            content.Children.Add(new TextBlock
            {
                Text = ShortHour(h.TimeBand), FontFamily = new FontFamily("Arial"), FontSize = 11, FontWeight = FontWeights.Bold, Foreground = Res("CfInk"),
            });
            content.Children.Add(new TextBlock
            {
                Text = SignedWhole(pl), FontFamily = new FontFamily("Arial"), FontSize = 14, FontWeight = FontWeights.Bold,
                Foreground = pl >= 0m ? DayHeatDarkGreen : DayHeatDarkRed, Margin = new Thickness(0, 6, 0, 0),
            });

            var tile = new Border
            {
                Width = width, Height = 62, CornerRadius = new CornerRadius(10), Padding = new Thickness(7, 5, 5, 5),
                Margin = new Thickness(0, 0, DayHeatGap, 0), Cursor = Cursors.Hand, Child = content,
                Background = new SolidColorBrush(Color.FromArgb(alpha, colour.R, colour.G, colour.B)),
                BorderBrush = Res("CfDeepBlue"), ToolTip = HourSpan(h.TimeBand) + " · " + SignedMoney(pl),
            };
            var band = h.TimeBand;
            tile.MouseLeftButtonUp += (_, _) => { _dayHeatSelected = band; ShowDayHeatSelection(); };
            _dayHeatTiles[band] = tile;
            DayHeatTiles.Children.Add(tile);
        }

        ShowDayHeatSelection();
        DrawDayHeatSummary(hours, target);
        Dispatcher.BeginInvoke(new Action(UpdateDayHeatScroll), System.Windows.Threading.DispatcherPriority.Background);
    }

    /// <summary>Nine tiles fill the row; more than nine scroll.</summary>
    private double DayHeatTileWidth()
    {
        var view = DayHeatScroller.ActualWidth > 50 ? DayHeatScroller.ActualWidth : 900;
        return Math.Max(40, (view - (DayHeatVisibleHours - 1) * DayHeatGap) / DayHeatVisibleHours);
    }

    private void DayHeatScroller_SizeChanged(object sender, SizeChangedEventArgs e)
    {
        var width = DayHeatTileWidth();
        foreach (var tile in _dayHeatTiles.Values) tile.Width = width;
        UpdateDayHeatScroll();
    }

    private void ShowDayHeatSelection()
    {
        if (DataContext is not MainViewModel vm) return;
        foreach (var (band, tile) in _dayHeatTiles)
            tile.BorderThickness = new Thickness(band == _dayHeatSelected ? 3 : 0);

        DayHeatDetail.Children.Clear();
        var hour = DayHeatHours().FirstOrDefault(h => h.TimeBand == _dayHeatSelected);
        if (hour is null) return;
        var target = vm.AbvTarget;
        var pl = DayHeatPl(hour, target);

        var title = new TextBlock { VerticalAlignment = VerticalAlignment.Center };
        title.Inlines.Add(new Run(HourSpan(hour.TimeBand)) { FontFamily = (FontFamily)FindResource("CfTitleFont"), FontSize = 22, Foreground = Res("CfDeepBlue") });
        title.Inlines.Add(new Run("  " + SignedMoney(pl)) { FontFamily = new FontFamily("Arial"), FontSize = 18, FontWeight = FontWeights.Bold, Foreground = pl >= 0m ? ChartGood : ChartBad });
        DayHeatDetail.Children.Add(title);

        var stats = new UniformGrid { Columns = 4, Margin = new Thickness(0, 6, 0, 0) };
        void Stat(string label, string value, Brush? colour = null)
        {
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock { Text = label, FontFamily = new FontFamily("Arial"), FontSize = 9.5, FontWeight = FontWeights.Bold, Foreground = Res("CfMuted") });
            sp.Children.Add(new TextBlock { Text = value, FontFamily = new FontFamily("Arial"), FontSize = 15, FontWeight = FontWeights.Bold, Foreground = colour ?? Res("CfInk") });
            stats.Children.Add(sp);
        }
        Stat("SALES", Money(hour.Sales));
        Stat("TRANS.", hour.Transactions.ToString("N0", CultureInfo.CurrentCulture));
        Stat("ABV", Money(hour.Abv), hour.Transactions > 0 ? (hour.Abv >= target ? ChartGood : ChartBad) : null);
        Stat("UNITS", hour.Units.ToString("N0", CultureInfo.CurrentCulture));
        DayHeatDetail.Children.Add(stats);

        // What it would take, in pence per customer - the hour's own ABV against the target.
        var message = new TextBlock { FontFamily = new FontFamily("Arial"), FontSize = 11, Foreground = Res("CfInk"), TextWrapping = TextWrapping.Wrap };
        if (hour.Transactions <= 0)
        {
            message.Text = "No customers counted in this hour.";
        }
        else
        {
            var gap = Math.Abs(target - hour.Abv);
            var amount = gap < 1m ? Math.Round(gap * 100m).ToString("0", CultureInfo.InvariantCulture) + "p" : Money(gap);
            var customers = hour.Transactions.ToString("N0", CultureInfo.CurrentCulture);
            if (hour.Abv < target)
            {
                message.Inlines.Add("To break even this hour: about ");
                message.Inlines.Add(new Run(amount + " more") { FontWeight = FontWeights.Bold });
                message.Inlines.Add($" on each of its {customers} customers ({Money(hour.Abv)} → {Money(target)}).");
            }
            else
            {
                message.Inlines.Add("Above target: ");
                message.Inlines.Add(new Run(amount + " more") { FontWeight = FontWeights.Bold });
                message.Inlines.Add($" than the target on each of its {customers} customers ({Money(hour.Abv)} vs {Money(target)}).");
            }
        }
        DayHeatDetail.Children.Add(new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(0xFF, 0xF6, 0xD6)), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 6, 10, 6), Margin = new Thickness(0, 10, 0, 0), Child = message,
        });
    }

    private void DrawDayHeatSummary(List<BranchHourlyRowViewModel> hours, decimal target)
    {
        if (DataContext is not MainViewModel vm) return;
        var counted = hours.Where(h => h.Transactions > 0).ToList();
        void Line(string label, string value, Brush colour)
        {
            var g = new Grid { Height = 30 };
            g.Children.Add(new TextBlock { Text = label, FontFamily = new FontFamily("Arial"), FontSize = 12, Foreground = Res("CfMuted"), VerticalAlignment = VerticalAlignment.Center });
            g.Children.Add(new TextBlock
            {
                Text = value, FontFamily = new FontFamily("Arial"), FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = colour,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            });
            DayHeatSummary.Children.Add(new Border { Child = g, BorderBrush = Res("CfLineSoft"), BorderThickness = new Thickness(0, 0, 0, 1) });
        }

        if (counted.Count > 0)
        {
            var best = counted.OrderByDescending(h => DayHeatPl(h, target)).First();
            var worst = counted.OrderBy(h => DayHeatPl(h, target)).First();
            Line("Best hour", ShortHour(best.TimeBand) + " · " + SignedMoney(DayHeatPl(best, target)), ChartGood);
            Line("Worst hour", ShortHour(worst.TimeBand) + " · " + SignedMoney(DayHeatPl(worst, target)), ChartBad);
        }
        var giftCards = vm.TotalGiftCards;
        Line("Gift cards", giftCards > 0m ? "−" + Money(giftCards) : "£0.00", Res("CfInk"));
        Line(vm.IsRangeMode ? "Period P&L" : "Day P&L", SignedMoney(vm.TotalProfitLoss), vm.TotalProfitLoss >= 0m ? ChartGood : ChartBad);

        // As the table did: if Flooid's hour report and till report disagree, say by how much.
        var difference = hours.Sum(h => DayHeatPl(h, target)) - giftCards - vm.TotalProfitLoss;
        if (Math.Abs(difference) >= 0.01m)
            DayHeatSummary.Children.Add(new TextBlock
            {
                Text = $"The hours and the Reports page differ by {Money(difference)} - Flooid's hour report and till report don't quite match.",
                FontFamily = new FontFamily("Arial"), FontSize = 10, Foreground = Res("CfMuted"), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 6, 0, 0),
            });
    }

    // ---- Scrolling past 5pm: the buttons, the mouse wheel and the thin bar. ----

    private void DayHeatEarlier_Click(object sender, RoutedEventArgs e) =>
        DayHeatScroller.ScrollToHorizontalOffset(Math.Max(0, DayHeatScroller.HorizontalOffset - DayHeatScroller.ViewportWidth));

    private void DayHeatLater_Click(object sender, RoutedEventArgs e) =>
        DayHeatScroller.ScrollToHorizontalOffset(DayHeatScroller.HorizontalOffset + DayHeatScroller.ViewportWidth);

    private void DayHeatScroller_PreviewMouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (DayHeatScroller.ScrollableWidth <= 0) return;
        DayHeatScroller.ScrollToHorizontalOffset(DayHeatScroller.HorizontalOffset - e.Delta);
        e.Handled = true;
    }

    private void DayHeatScroller_ScrollChanged(object sender, ScrollChangedEventArgs e) => UpdateDayHeatScroll();

    private void UpdateDayHeatScroll()
    {
        if (DayHeatScroller is null) return;
        var scrollable = DayHeatScroller.ScrollableWidth > 0.5;
        var atStart = DayHeatScroller.HorizontalOffset <= 0.5;
        var atEnd = DayHeatScroller.HorizontalOffset >= DayHeatScroller.ScrollableWidth - 0.5;

        DayHeatEarlierButton.IsEnabled = scrollable && !atStart;
        DayHeatLaterButton.IsEnabled = scrollable && !atEnd;
        DayHeatEarlierButton.Tag = DayHeatEarlierButton.IsEnabled ? "Active" : null;
        DayHeatLaterButton.Tag = DayHeatLaterButton.IsEnabled ? "Active" : null;
        DayHeatEarlierButton.Opacity = DayHeatEarlierButton.IsEnabled ? 1 : 0.45;
        DayHeatLaterButton.Opacity = DayHeatLaterButton.IsEnabled ? 1 : 0.45;

        // "later: 6pm–9pm ›" names the hours waiting off to the right.
        var hours = DayHeatHours();
        var step = DayHeatTileWidth() + DayHeatGap;
        var firstHidden = (int)Math.Ceiling((DayHeatScroller.HorizontalOffset + DayHeatScroller.ViewportWidth - 1) / step);
        DayHeatLaterButton.Content = scrollable && !atEnd && firstHidden < hours.Count
            ? "later: " + ShortHour(hours[firstHidden].TimeBand) + "–" + ShortHour(hours[^1].TimeBand) + " ›"
            : "later ›";

        DayHeatTrack.Visibility = scrollable ? Visibility.Visible : Visibility.Collapsed;
        if (scrollable && DayHeatScroller.ExtentWidth > 0 && DayHeatTrack.ActualWidth > 0)
        {
            var track = DayHeatTrack.ActualWidth;
            DayHeatThumb.Width = track * DayHeatScroller.ViewportWidth / DayHeatScroller.ExtentWidth;
            Canvas.SetLeft(DayHeatThumb, track * DayHeatScroller.HorizontalOffset / DayHeatScroller.ExtentWidth);
        }
    }
}
