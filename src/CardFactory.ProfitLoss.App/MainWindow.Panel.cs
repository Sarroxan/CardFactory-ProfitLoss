using System.Windows;
using System.Windows.Controls;
using CardFactory.ProfitLoss.App.ViewModels;

namespace CardFactory.ProfitLoss.App;

/// <summary>
/// The side panel's day box (owner, 4 Dec 2026, concept SDE4): ‹ date ›, Today / Yesterday. Each
/// choice sets the period exactly as the calendar window does and then pulls it, like a new date
/// there. Week and "show the month" went with K1 (4 Dec 20:04): ranges are chosen in the calendar
/// (click the date).
/// </summary>
public partial class MainWindow
{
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

    /// <summary>Highlights Today / Yesterday for the period in force.
    /// Called when the view model's period changes and once at start-up.</summary>
    private void UpdatePanelDay()
    {
        if (DataContext is not MainViewModel viewModel || PanelTodayButton is null) return;

        var today = DateTime.Today;
        var day = (viewModel.SelectedDate ?? today).Date;
        PanelTodayButton.Tag = !viewModel.IsRangeMode && day == today ? "Active" : null;
        PanelYesterdayButton.Tag = !viewModel.IsRangeMode && day == today.AddDays(-1) ? "Active" : null;
    }
}
