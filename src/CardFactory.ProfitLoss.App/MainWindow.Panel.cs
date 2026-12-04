using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using CardFactory.ProfitLoss.App.Infrastructure;
using CardFactory.ProfitLoss.App.ViewModels;

namespace CardFactory.ProfitLoss.App;

/// <summary>
/// The side panel's day box (owner, 4 Dec 2026, concept SDE4): ‹ date ›, Today / Yesterday /
/// Week, and the month on request ("show the month", remembered between runs). Each choice sets
/// the period exactly as the calendar window does and then pulls it, like a new date there.
/// Ranges other than this week are still chosen in the calendar (click the date).
/// </summary>
public partial class MainWindow
{
    private DateTime _panelMonth = new(DateTime.Today.Year, DateTime.Today.Month, 1);
    private bool _panelMonthReady;

    private static string PanelMonthOpenPath => Path.Combine(AppFiles.Folder, "panel-month-open.txt");

    private (string, DateTime?, DateTime?) CurrentPeriod(MainViewModel viewModel) =>
        (viewModel.HistoricalTargetMode, viewModel.RangeStartDate?.Date, viewModel.SelectedDate?.Date);

    private async Task UseDayAsync(DateTime day)
    {
        if (DataContext is not MainViewModel viewModel) return;
        if (day.Date > DateTime.Today) return;
        var before = CurrentPeriod(viewModel);
        viewModel.HistoricalTargetMode = "Daily";
        viewModel.SelectedDate = day.Date;
        await PullNewPeriodAsync(before);
    }

    private async void PanelPreviousDay_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) return;
        await UseDayAsync((viewModel.SelectedDate ?? DateTime.Today).Date.AddDays(-1));
    }

    private async void PanelNextDay_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) return;
        await UseDayAsync((viewModel.SelectedDate ?? DateTime.Today).Date.AddDays(1));
    }

    private async void PanelToday_Click(object sender, RoutedEventArgs e) => await UseDayAsync(DateTime.Today);

    private async void PanelYesterday_Click(object sender, RoutedEventArgs e) => await UseDayAsync(DateTime.Today.AddDays(-1));

    /// <summary>Monday to today, as the calendar's This week (on a Monday it is just today).</summary>
    private async void PanelWeek_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) return;
        var today = DateTime.Today;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        if (monday == today) { await UseDayAsync(today); return; }
        var before = CurrentPeriod(viewModel);
        viewModel.HistoricalTargetMode = "Date Range";
        viewModel.RangeStartDate = monday;
        viewModel.SelectedDate = today;
        await PullNewPeriodAsync(before);
    }

    private void PanelMonthToggle_Click(object sender, RoutedEventArgs e)
    {
        var open = PanelMonth.Visibility != Visibility.Visible;
        ShowPanelMonth(open);
        try
        {
            Directory.CreateDirectory(AppFiles.Folder);
            File.WriteAllText(PanelMonthOpenPath, open ? "1" : "0");
        }
        catch
        {
            // Not remembered this time; the panel still opens and closes.
        }
    }

    private void ShowPanelMonth(bool open)
    {
        PanelMonth.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        PanelMonthToggle.Content = open ? "▴ hide the month" : "▾ show the month";
        if (open) DrawPanelMonth();
    }

    private void PanelMonthBack_Click(object sender, RoutedEventArgs e)
    {
        _panelMonth = _panelMonth.AddMonths(-1);
        DrawPanelMonth();
    }

    private void PanelMonthOn_Click(object sender, RoutedEventArgs e)
    {
        var next = _panelMonth.AddMonths(1);
        if (next > DateTime.Today) return;   // nothing to pull in the future
        _panelMonth = next;
        DrawPanelMonth();
    }

    /// <summary>Highlights Today / Yesterday / Week and the chosen day for the period in force.
    /// Called when the view model's period changes and once at start-up.</summary>
    private void UpdatePanelDay()
    {
        if (DataContext is not MainViewModel viewModel || PanelTodayButton is null) return;

        if (!_panelMonthReady)
        {
            _panelMonthReady = true;
            var open = false;
            try { open = File.Exists(PanelMonthOpenPath) && File.ReadAllText(PanelMonthOpenPath).Trim() == "1"; }
            catch { open = false; }
            ShowPanelMonth(open);
        }

        var today = DateTime.Today;
        var day = (viewModel.SelectedDate ?? today).Date;
        var monday = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));
        var isWeek = viewModel.IsRangeMode && viewModel.RangeStartDate?.Date == monday && day == today;
        PanelTodayButton.Tag = !viewModel.IsRangeMode && day == today ? "Active" : null;
        PanelYesterdayButton.Tag = !viewModel.IsRangeMode && day == today.AddDays(-1) ? "Active" : null;
        PanelWeekButton.Tag = isWeek ? "Active" : null;

        var month = new DateTime(day.Year, day.Month, 1);
        if (month != _panelMonth) _panelMonth = month;
        if (PanelMonth.Visibility == Visibility.Visible) DrawPanelMonth();
    }

    /// <summary>The month as a grid of day buttons, Monday first. The chosen day (or the days of a
    /// chosen range) yellow; days after today can't be picked.</summary>
    private void DrawPanelMonth()
    {
        if (DataContext is not MainViewModel viewModel) return;
        PanelMonthTitle.Text = _panelMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
        PanelMonthDays.Children.Clear();

        var end = (viewModel.SelectedDate ?? DateTime.Today).Date;
        var start = viewModel.IsRangeMode && viewModel.RangeStartDate is { } s ? s.Date : end;
        var style = (Style)FindResource("PanelDayButtonStyle");

        var lead = ((int)_panelMonth.DayOfWeek + 6) % 7;
        for (var i = 0; i < lead; i++)
            PanelMonthDays.Children.Add(new Button { Style = style, Tag = "Blank", Height = 22, Margin = new Thickness(1) });

        var days = DateTime.DaysInMonth(_panelMonth.Year, _panelMonth.Month);
        for (var d = 1; d <= days; d++)
        {
            var date = new DateTime(_panelMonth.Year, _panelMonth.Month, d);
            var button = new Button
            {
                Style = style,
                Content = d.ToString(CultureInfo.InvariantCulture),
                Height = 22,
                Margin = new Thickness(1),
                Background = System.Windows.Media.Brushes.Transparent,
                Tag = date >= start && date <= end ? "Picked" : null,
                IsEnabled = date <= DateTime.Today,
                Opacity = date <= DateTime.Today ? 1.0 : 0.35,
            };
            button.Click += async (_, _) => await UseDayAsync(date);
            PanelMonthDays.Children.Add(button);
        }
    }
}
