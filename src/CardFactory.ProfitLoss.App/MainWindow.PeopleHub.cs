using System.Windows;
using System.Windows.Input;
using CardFactory.ProfitLoss.App.Infrastructure;
using CardFactory.ProfitLoss.App.Services;
using CardFactory.ProfitLoss.App.ViewModels;
using CardFactory.ProfitLoss.App.Views;

namespace CardFactory.ProfitLoss.App;

/// <summary>
/// PeopleHub (owner, 3 Dec 2026, concepts X1, S1, C1 + W1). Connecting PeopleHub (Microsoft email,
/// password, authenticator code, in the PeopleHub window) saves XD Roster's Budget Sales for every
/// day of the next 4 weeks on this PC (encrypted). Every pull and every new date then fills the Sales
/// target from what is saved - no sign-in - with a green "XD Roster" tab. With a week or less saved
/// the tab turns amber, red when today isn't saved; pressing it connects again. The PeopleHub
/// sign-in itself is never kept: it lives in memory and is gone when the app closes.
/// </summary>
public partial class MainWindow
{
    private readonly PeopleHubClient _peopleHub = new();
    private readonly XdRosterBudgetStore _xdBudgets = new();
    private PeopleHubWindow? _peopleHubWindow;
    private bool _peopleHubConfirming;
    private bool _peopleHubWatched;
    private bool _savingBudgets;

    private async Task OpenPeopleHubAsync()
    {
        try
        {
            if (!_peopleHubWatched)
            {
                _peopleHubWatched = true;
                _peopleHub.Changed += (_, _) => Dispatcher.InvokeAsync(ShowPeopleHubState);
            }
            if (_peopleHubWindow is null)
            {
                _peopleHubWindow = new PeopleHubWindow(_peopleHub) { Owner = this };
                _peopleHubWindow.TokenSeen += async (_, _) => await ConfirmPeopleHubAsync();
            }
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: sign-in window opened{Environment.NewLine}");
            if (_peopleHub.IsSignedIn && _peopleHub.TeamArea is not null)
            {
                // Already connected this run: just save the next 4 weeks again.
                await SaveBudgetsAheadAsync();
                return;
            }
            await _peopleHubWindow.OpenAsync();
        }
        catch (Exception ex)
        {
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: could not open - {ex.Message}{Environment.NewLine}");
            (DataContext as MainViewModel)?.SetStatus("PeopleHub could not be opened · " + ex.Message);
        }
    }

    // A token was seen: check it really answers, learn the store, hide the window, save 4 weeks.
    private async Task ConfirmPeopleHubAsync()
    {
        if (_peopleHubConfirming || DataContext is not MainViewModel viewModel) return;
        if (viewModel.PeopleHubSignedIn && _peopleHub.TeamArea is not null) return;
        _peopleHubConfirming = true;
        try
        {
            await _peopleHub.ConfirmAsync();
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: signed in, XD Roster answers (team area {_peopleHub.TeamArea}){Environment.NewLine}");
            _peopleHubWindow?.Hide();
            ShowPeopleHubState();
            await SaveBudgetsAheadAsync();
        }
        catch (Exception ex)
        {
            // Not ready yet (e.g. a token from another part of PeopleHub) - the next one is tried.
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: token seen but XD Roster didn't answer - {ex.Message}{Environment.NewLine}");
        }
        finally
        {
            _peopleHubConfirming = false;
        }
    }

    /// <summary>Saves Budget Sales for Monday of this week to 4 weeks ahead, one day at a time.</summary>
    private async Task SaveBudgetsAheadAsync()
    {
        if (_savingBudgets || DataContext is not MainViewModel viewModel) return;
        _savingBudgets = true;
        try
        {
            var today = DateTime.Today;
            var from = today.AddDays(-(((int)today.DayOfWeek + 6) % 7));   // this week's Monday
            var to = today.AddDays(XdRosterBudgetStore.DaysAhead - 1);
            var total = (to - from).Days + 1;
            var done = 0;
            for (var day = from; day <= to; day = day.AddDays(1))
            {
                viewModel.SetStatus($"Saving XD Roster budgets · {++done} / {total} days");
                var budget = await _peopleHub.BudgetSalesAsync(day, day);
                if (budget is { } value) _xdBudgets.Put(_peopleHub.TeamArea, day, value);
            }
            _xdBudgets.Save();
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: budgets saved {from:dd/MM}-{to:dd/MM} (last saved {_xdBudgets.LastDay:dd/MM}){Environment.NewLine}");
            viewModel.SetStatus(_xdBudgets.LastDay is { } last
                ? $"XD Roster budgets saved to {last:ddd d MMM}"
                : "XD Roster had no budgets for the next 4 weeks");
        }
        catch (Exception ex)
        {
            _xdBudgets.Save();   // keep whatever came in
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: saving budgets stopped - {ex.Message}{Environment.NewLine}");
            viewModel.SetStatus("XD Roster budgets not all saved · " + ex.Message);
        }
        finally
        {
            _savingBudgets = false;
            ShowXdRosterCoverage();
            await FillBudgetFromPeopleHubAsync();
        }
    }

    private void ShowPeopleHubState()
    {
        var signedIn = _peopleHub.IsSignedIn && _peopleHub.TeamArea is not null;
        if (DataContext is MainViewModel viewModel) viewModel.PeopleHubSignedIn = signedIn;
    }

    private void ShowXdRosterCoverage()
    {
        (DataContext as MainViewModel)?.SetXdRosterCoverage(_xdBudgets.LastDay);
        _flooidLoginWindow?.SetPeopleHubSaved(_xdBudgets.LastDay);
    }

    /// <summary>The day or week on the calendar → the Sales target, from the saved budgets (or from
    /// XD Roster directly when connected this run and a day isn't saved).</summary>
    private async Task FillBudgetFromPeopleHubAsync()
    {
        if (DataContext is not MainViewModel viewModel) return;
        ShowXdRosterCoverage();   // the days-left count moves on with the date
        var to = (viewModel.SelectedDate ?? DateTime.Today).Date;
        var from = viewModel.IsRangeMode ? (viewModel.RangeStartDate ?? to).Date : to;
        if (from > to) (from, to) = (to, from);

        var budget = _xdBudgets.Total(from, to);
        if (budget is null && viewModel.PeopleHubSignedIn && !_savingBudgets)
        {
            try
            {
                budget = await _peopleHub.BudgetSalesAsync(from, to);
            }
            catch (Exception ex)
            {
                AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: Budget Sales failed - {ex.Message}{Environment.NewLine}");
                ShowPeopleHubState();
            }
        }
        // The calendar may have moved on meanwhile.
        var nowTo = (viewModel.SelectedDate ?? DateTime.Today).Date;
        var nowFrom = viewModel.IsRangeMode ? (viewModel.RangeStartDate ?? nowTo).Date : nowTo;
        if (nowFrom != from || nowTo != to) return;
        if (budget is { } value && value > 0m) viewModel.SetSalesTargetFromXdRoster(value);
    }

    // The tab under the Sales target: anything but the green one connects PeopleHub.
    private void PeopleHubSignIn_Click(object sender, MouseButtonEventArgs e)
    {
        if (DataContext is MainViewModel { XdRosterChipState: "Good" }) return;
        _ = OpenPeopleHubAsync();
    }

    private void AccountPeopleHub_Click(object sender, RoutedEventArgs e)
    {
        FlooidAccountMenu.IsOpen = false;
        _ = OpenPeopleHubAsync();
    }
}
