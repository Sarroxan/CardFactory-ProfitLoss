using System.Windows;
using System.Windows.Input;
using CardFactory.ProfitLoss.App.Infrastructure;
using CardFactory.ProfitLoss.App.Services;
using CardFactory.ProfitLoss.App.ViewModels;
using CardFactory.ProfitLoss.App.Views;

namespace CardFactory.ProfitLoss.App;

/// <summary>
/// PeopleHub (owner, 3 Dec 2026, concepts X1 + S1). Signed in to PeopleHub (Microsoft email,
/// password, authenticator code - in the PeopleHub window, once per run), every pull and every new
/// date also asks XD Roster for Budget Sales over the same day or week and puts it in the Sales
/// target with a green "XD Roster" tag. Signed out, everything works as before. Nothing about
/// PeopleHub is kept on disk; the sign-in is gone when the app closes.
/// </summary>
public partial class MainWindow
{
    private readonly PeopleHubClient _peopleHub = new();
    private PeopleHubWindow? _peopleHubWindow;
    private bool _peopleHubConfirming;
    private (DateTime From, DateTime To, DateTime At)? _lastBudgetAsked;
    private bool _peopleHubWatched;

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
            await _peopleHubWindow.OpenAsync();
        }
        catch (Exception ex)
        {
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: could not open - {ex.Message}{Environment.NewLine}");
            (DataContext as MainViewModel)?.SetStatus("PeopleHub could not be opened · " + ex.Message);
        }
    }

    // A token was seen: check it really answers, learn the store, hide the window, fill the target.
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
            viewModel.SetStatus("Signed in to PeopleHub · Sales target from XD Roster");
            _lastBudgetAsked = null;
            await FillBudgetFromPeopleHubAsync();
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

    private void ShowPeopleHubState()
    {
        var signedIn = _peopleHub.IsSignedIn && _peopleHub.TeamArea is not null;
        if (DataContext is MainViewModel viewModel) viewModel.PeopleHubSignedIn = signedIn;
        _flooidLoginWindow?.SetPeopleHubSignedIn(signedIn);
    }

    /// <summary>XD Roster's Budget Sales for the day or week on the calendar → the Sales target.</summary>
    private async Task FillBudgetFromPeopleHubAsync()
    {
        if (DataContext is not MainViewModel viewModel || !viewModel.PeopleHubSignedIn) return;
        var to = (viewModel.SelectedDate ?? DateTime.Today).Date;
        var from = viewModel.IsRangeMode ? (viewModel.RangeStartDate ?? to).Date : to;
        if (from > to) (from, to) = (to, from);
        // A date change that also starts a pull asks once, not twice.
        if (_lastBudgetAsked is { } last && last.From == from && last.To == to && DateTime.Now - last.At < TimeSpan.FromSeconds(20)) return;
        _lastBudgetAsked = (from, to, DateTime.Now);
        try
        {
            var budget = await _peopleHub.BudgetSalesAsync(from, to);
            // The calendar may have moved on while XD Roster answered.
            var nowTo = (viewModel.SelectedDate ?? DateTime.Today).Date;
            var nowFrom = viewModel.IsRangeMode ? (viewModel.RangeStartDate ?? nowTo).Date : nowTo;
            if (nowFrom != from || nowTo != to) return;
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: Budget Sales {from:dd/MM}-{to:dd/MM} = {(budget is { } b ? b.ToString("0.00") : "none")}{Environment.NewLine}");
            if (budget is { } value && value > 0m) viewModel.SetSalesTargetFromXdRoster(value);
        }
        catch (Exception ex)
        {
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: Budget Sales failed - {ex.Message}{Environment.NewLine}");
            viewModel.SetStatus("XD Roster budget not read · " + ex.Message);
            ShowPeopleHubState();
        }
    }

    // The "Sign in to PeopleHub" tab under the Sales target.
    private void PeopleHubSignIn_Click(object sender, MouseButtonEventArgs e) => _ = OpenPeopleHubAsync();

    // The PeopleHub half of the header pill (concept H2): signs in, or offers to sign out.
    private void PeopleHubPill_Click(object sender, RoutedEventArgs e)
    {
        if (_peopleHub.IsSignedIn)
        {
            var sure = new ThemedConfirmationWindow("PeopleHub", "Sign out of PeopleHub?",
                "The Sales target stops filling from XD Roster until you sign in again.", "Sign out") { Owner = this };
            if (sure.ShowDialog() != true) return;
            _peopleHub.Refresh = null;
            _peopleHub.SignOut();
            _peopleHubWindow?.CloseForGood();   // its cookies go with it
            _peopleHubWindow = null;
            AppFiles.AppendDiagnostic($"[{DateTime.Now:HH:mm:ss}] PeopleHub: signed out{Environment.NewLine}");
            return;
        }
        _ = OpenPeopleHubAsync();
    }
}
