using System.Globalization;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;

namespace CardFactory.ProfitLoss.App.Views;

/// <summary>
/// The report date picker. K1 (owner, 4 Dec 2026): no Single day / Date range tabs. Click a day
/// for that day, or a first and a last day for a range, then "Use dates". Today and Yesterday
/// are used straight away. Days after today can't be picked.
/// </summary>
public partial class ThemedDatePickerWindow : Window
{
    private DateTime _displayMonth;
    private DateTime? _first;
    private DateTime? _last;
    private DateTime _quickDay;
    private bool _quick;

    public ThemedDatePickerWindow(DateTime selectedDate, DateTime? rangeStart, bool rangeMode)
    {
        InitializeComponent();
        var selected = selectedDate.Date;
        if (rangeMode && rangeStart is { } start && start.Date < selected)
        {
            _first = start.Date;
            _last = selected;
        }
        else
        {
            _first = selected;
            _last = selected;
        }
        _displayMonth = new DateTime(selected.Year, selected.Month, 1);

        Loaded += (_, _) => { UpdateRangeSummary(); RenderCalendar(); };
    }

    private DateTime FirstDay => _quick ? _quickDay : _first ?? DateTime.Today;
    private DateTime LastDay => _quick ? _quickDay : _last ?? _first ?? DateTime.Today;

    /// <summary>True when more than one day was chosen.</summary>
    public bool IsRange => LastDay > FirstDay;

    /// <summary>The day, or the last day of the range.</summary>
    public DateTime SelectedDate => LastDay;

    /// <summary>The first day of the range (only when <see cref="IsRange"/>).</summary>
    public DateTime? RangeStart => IsRange ? FirstDay : null;

    private void UpdateRangeSummary()
    {
        UseDatesButton.IsEnabled = _first is not null;
        UseDatesButton.Opacity = _first is not null ? 1.0 : 0.5;

        if (_first is { } start && _last is { } end)
        {
            var days = (end - start).Days + 1;
            RangeSummaryText.Text = days == 1
                ? $"{start:ddd d MMM} · 1 day"
                : $"{start:ddd d} – {end:ddd d MMM} · {days} days";
        }
        else if (_first is { } first)
        {
            RangeSummaryText.Text = $"From {first:ddd d MMM} - pick the last day, or Use dates for just this day";
        }
        else
        {
            RangeSummaryText.Text = "Pick a day";
        }
    }

    private void RenderCalendar()
    {
        MonthTitleText.Text = _displayMonth.ToString("MMMM yyyy", CultureInfo.CurrentCulture);
        NextMonthButton.IsEnabled = _displayMonth.AddMonths(1) <= DateTime.Today;
        NextMonthButton.Opacity = NextMonthButton.IsEnabled ? 1.0 : 0.35;
        DaysGrid.Children.Clear();

        var first = _displayMonth;
        var mondayIndex = ((int)first.DayOfWeek + 6) % 7;
        var start = first.AddDays(-mondayIndex);

        for (var i = 0; i < 42; i++)
        {
            var date = start.AddDays(i);
            var button = new Button
            {
                Content = date.Day.ToString(CultureInfo.InvariantCulture),
                CommandParameter = date,
                Style = (Style)FindResource("CalendarDayButtonStyle"),
                IsEnabled = date <= DateTime.Today,
            };

            if (date == _first || date == _last)
                button.Tag = "Selected";
            else if (_first is { } s && _last is { } e && date > s && date < e)
                button.Tag = "InRange";
            else if (date == DateTime.Today)
                button.Tag = "Today";
            else if (date.Month != _displayMonth.Month)
                button.Tag = "Other";

            button.Click += Day_Click;
            DaysGrid.Children.Add(button);
        }
    }

    private void Day_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button { CommandParameter: DateTime date }) return;
        date = date.Date;

        // First click starts a new choice; a second click on a later day ends the range (on an
        // earlier day it starts again from there). Once both are set, a click starts again.
        if (_first is null || _last is not null || date < _first)
        {
            _first = date;
            _last = null;
        }
        else
        {
            _last = date;
        }

        UpdateRangeSummary();
        RenderCalendar();
    }

    private void UseDates_Click(object sender, RoutedEventArgs e)
    {
        if (_first is null) return;
        _last ??= _first;   // one day picked: just that day
        DialogResult = true;
        Close();
    }

    private void UseQuickDay(DateTime day)
    {
        _quick = true;
        _quickDay = day;
        DialogResult = true;
        Close();
    }

    private void PreviousMonth_Click(object sender, RoutedEventArgs e)
    {
        _displayMonth = _displayMonth.AddMonths(-1);
        RenderCalendar();
    }

    private void NextMonth_Click(object sender, RoutedEventArgs e)
    {
        _displayMonth = _displayMonth.AddMonths(1);
        RenderCalendar();
    }

    private void Today_Click(object sender, RoutedEventArgs e) => UseQuickDay(DateTime.Today);

    private void Yesterday_Click(object sender, RoutedEventArgs e) => UseQuickDay(DateTime.Today.AddDays(-1));

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
        Close();
    }

    private void Header_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left) DragMove();
    }
}
