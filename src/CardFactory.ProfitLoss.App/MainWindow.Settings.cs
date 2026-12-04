using System.Globalization;
using System.Windows;
using System.Windows.Documents;
using CardFactory.ProfitLoss.App.Services;
using CardFactory.ProfitLoss.App.ViewModels;
using CardFactory.ProfitLoss.Core.Services;

namespace CardFactory.ProfitLoss.App;

/// <summary>
/// The Settings page (owner, 4 Dec 2026): the fifth header tab (concept PB) in place of the Menu
/// pop-up, laid out as SD2 - the sections down the left, each showing what it is set to, and the
/// open section's settings on the right. Targets and Store, which had their own windows, are
/// changed on the page; the lock's PIN and Start fresh still ask in their own small windows.
/// </summary>
public partial class MainWindow
{
    private bool _settingsActive;
    private string _settingsSection = "Flooid";
    private bool _loadingLastYearChoices;

    /// <summary>Reads every setting afresh (as the Menu did each time it opened), so the page
    /// always shows what is actually in force.</summary>
    private void LoadSettingsPage()
    {
        if (DataContext is not MainViewModel viewModel) return;

        LoadRetrievalSpeedOptions();
        SettingsValueFlooid.Text = SpeedFastOption.IsChecked == true ? "Fast" : "Safe";

        LoadLastYearTargetsHint();
        LoadLastYearChoices();

        UpdatePeopleHubSettings();

        SettingsValueStore.Text = string.IsNullOrWhiteSpace(viewModel.StoreLocation) ? "Filled in from Flooid" : viewModel.StoreLocation;
        StoreNameBox.Text = viewModel.StoreLocation ?? string.Empty;

        UpdateDailyBriefingCardDetail();
        UpdateLockMenuNote();
        UpdateCheckForUpdatesDetail();
        UpdateMenuVersionPill();
        SettingsValueUpdates.Text = "v" + UpdateService.Display(UpdateService.CurrentVersion);

        ShowSettingsSection(_settingsSection);
    }

    private void SettingsNav_Click(object sender, RoutedEventArgs e)
    {
        if (sender is FrameworkElement { Name: { } name } && name.StartsWith("SettingsNav", StringComparison.Ordinal))
            ShowSettingsSection(name["SettingsNav".Length..]);
    }

    /// <summary>Opens one section: its button turns navy and its pane shows on the right.</summary>
    private void ShowSettingsSection(string section)
    {
        var sections = new (string Name, FrameworkElement Nav, FrameworkElement Pane)[]
        {
            ("Flooid", SettingsNavFlooid, SettingsPaneFlooid),
            ("Targets", SettingsNavTargets, SettingsPaneTargets),
            ("PeopleHub", SettingsNavPeopleHub, SettingsPanePeopleHub),
            ("Store", SettingsNavStore, SettingsPaneStore),
            ("Print", SettingsNavPrint, SettingsPanePrint),
            ("Lock", SettingsNavLock, SettingsPaneLock),
            ("Updates", SettingsNavUpdates, SettingsPaneUpdates),
            ("StartFresh", SettingsNavStartFresh, SettingsPaneStartFresh),
        };
        if (!sections.Any(s => s.Name == section)) section = "Flooid";
        _settingsSection = section;
        foreach (var (name, nav, pane) in sections)
        {
            var open = name == section;
            nav.Tag = open ? "Active" : null;
            pane.Visibility = open ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    // ---- Flooid: the Fast / Safe switch keeps its own handler (RetrievalSpeed_Changed). ----

    private void UpdateFlooidSettingsValue()
    {
        if (SettingsValueFlooid is not null)
            SettingsValueFlooid.Text = SpeedFastOption.IsChecked == true ? "Fast" : "Safe";
    }

    // ---- Targets from last year (was LastYearTargetsWindow, concept T2 16 Oct 2026). ----

    private void LoadLastYearChoices()
    {
        _loadingLastYearChoices = true;
        try
        {
            LastYearTargetSettings.Load();
            LastYearOnOption.IsChecked = LastYearTargetSettings.Enabled;
            LastYearOffOption.IsChecked = !LastYearTargetSettings.Enabled;
            LastYearAbvBox.Text = PlainPercent(LastYearTargetSettings.AbvPercent);
            LastYearAubBox.Text = PlainPercent(LastYearTargetSettings.AubPercent);
            LastYearSavedText.Text = string.Empty;
        }
        finally
        {
            _loadingLastYearChoices = false;
        }
        RefreshLastYearWorking(out _, out _);
    }

    private bool LastYearOn => LastYearOnOption.IsChecked == true;

    private void LastYearChoice_Changed(object sender, RoutedEventArgs e)
    {
        if (_loadingLastYearChoices) return;
        LastYearSavedText.Text = "Not saved yet";
        RefreshLastYearWorking(out _, out _);
    }

    private void LastYearPercent_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
    {
        if (_loadingLastYearChoices) return;
        LastYearSavedText.Text = "Not saved yet";
        RefreshLastYearWorking(out _, out _);
    }

    /// <summary>Checks both percentages and redraws the working out. False when one can't be read.</summary>
    private bool RefreshLastYearWorking(out decimal abvPercent, out decimal aubPercent)
    {
        LastYearPercentPanel.Opacity = LastYearOn ? 1.0 : 0.45;
        LastYearPercentPanel.IsEnabled = LastYearOn;

        var abvOk = LastYearTargetSettings.TryPercent(LastYearAbvBox.Text, out abvPercent);
        var aubOk = LastYearTargetSettings.TryPercent(LastYearAubBox.Text, out aubPercent);
        if (!abvOk) abvPercent = LastYearTargetSettings.AbvPercent;
        if (!aubOk) aubPercent = LastYearTargetSettings.AubPercent;

        var problem = !abvOk ? "ABV" : !aubOk ? "AUB" : null;
        LastYearPercentError.Text = problem is null
            ? string.Empty
            : $"{problem}: type a percentage from {LastYearTargetCalculator.MinPercent:0} to +{LastYearTargetCalculator.MaxPercent:0}, e.g. +10 or 0.";
        LastYearPercentError.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
        LastYearSaveButton.IsEnabled = problem is null || !LastYearOn;

        LastYearWorkingText.Inlines.Clear();
        if ((DataContext as MainViewModel)?.LastYearResult is { } r)
        {
            var preview = LastYearTargetCalculator.Calculate(r.FromDate, r.ToDate, 1, r.LastYearAbv, r.LastYearAub, abvPercent, aubPercent)!;
            LastYearWorkingText.Inlines.Add(new Run(MainViewModel.LastYearPeriodText(r)
                + (r.FromDate.Date == r.ToDate.Date ? " (same day last year)" : " (same days last year)")));
            LastYearWorkingText.Inlines.Add(new LineBreak());
            AddLastYearSum("ABV ", "£" + r.LastYearAbv.ToString("N2"), PercentMultiplier(abvPercent), "£" + preview.AbvTarget.ToString("N2"));
            LastYearWorkingText.Inlines.Add(new Run("     "));
            AddLastYearSum("AUB ", r.LastYearAub.ToString("N2"), PercentMultiplier(aubPercent), preview.AubTarget.ToString("N2"));
        }
        else
        {
            LastYearWorkingText.Inlines.Add(new Run("Last year's figures and the working out appear here after the next Refresh."));
        }

        return problem is null;
    }

    private void AddLastYearSum(string label, string lastYear, string multiplier, string target)
    {
        var navy = (System.Windows.Media.Brush)FindResource("CfDeepBlue");
        LastYearWorkingText.Inlines.Add(new Run(label));
        LastYearWorkingText.Inlines.Add(new Run(lastYear) { FontWeight = FontWeights.Bold, Foreground = navy });
        LastYearWorkingText.Inlines.Add(new Run(" × " + multiplier + " = "));
        LastYearWorkingText.Inlines.Add(new Run(target) { FontWeight = FontWeights.Bold, Foreground = navy });
    }

    private static string PercentMultiplier(decimal percent) => (1m + percent / 100m).ToString("0.00##", CultureInfo.InvariantCulture);

    private static string PlainPercent(decimal percent) =>
        (percent >= 0 ? "+" : "-") + Math.Abs(percent).ToString("0.##", CultureInfo.InvariantCulture);

    /// <summary>Saves as the window's Save did, and applies the new percentages straight away to
    /// the figures already pulled, if any.</summary>
    private void LastYearSave_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) return;
        var readable = RefreshLastYearWorking(out var abvPercent, out var aubPercent);
        if (LastYearOn && !readable) return;

        if (!LastYearTargetSettings.TrySave(LastYearOn, abvPercent, aubPercent))
        {
            LastYearSavedText.Text = "Could not be saved";
            viewModel.SetStatus("Targets from last year could not be saved");
            return;
        }

        if (LastYearOn && viewModel.LastYearResult is { } held)
        {
            var updated = LastYearTargetCalculator.Calculate(held.FromDate, held.ToDate, 1, held.LastYearAbv, held.LastYearAub,
                abvPercent, aubPercent);
            if (updated is not null) viewModel.ApplyLastYearTargets(updated);
        }
        LoadLastYearTargetsHint();
        LastYearSavedText.Text = "Saved ✓";
        viewModel.SetStatus("Targets from last year · " + LastYearTargetSettings.Summary);
    }

    // ---- PeopleHub ----

    private void UpdatePeopleHubSettings()
    {
        var savedTo = _xdBudgets.LastDay;
        SettingsValuePeopleHub.Text = savedTo is { } to ? $"Saved to {to:ddd d MMM}" : "Not connected";
        PeopleHubSettingsNote.Text = savedTo is { } last
            ? $"Budgets saved to {last:dddd d MMMM} ({Math.Max(0, (last.Date - DateTime.Today).Days)} days ahead)"
            : "No budgets saved yet - connect to fill the Sales target from XD Roster.";
        PeopleHubSettingsButton.Content = savedTo is null ? "Connect" : "Update now";
    }

    private async void PeopleHubSettings_Click(object sender, RoutedEventArgs e)
    {
        await OpenPeopleHubAsync();
        UpdatePeopleHubSettings();
    }

    // ---- Store (was Store & defaults, PreferencesWindow) ----

    private void StoreSave_Click(object sender, RoutedEventArgs e)
    {
        if (DataContext is not MainViewModel viewModel) return;
        // Stage 6A.92: the store location is not carried between sessions. It is read back
        // out of each Flooid report's Outlet field, so the first grab repopulates it.
        viewModel.StoreLocation = (StoreNameBox.Text ?? string.Empty).Trim();
        SettingsValueStore.Text = string.IsNullOrWhiteSpace(viewModel.StoreLocation) ? "Filled in from Flooid" : viewModel.StoreLocation;
        viewModel.SetStatus(string.IsNullOrWhiteSpace(viewModel.StoreLocation)
            ? "Store name cleared"
            : $"Store name saved · {viewModel.StoreLocation}");
    }
}
