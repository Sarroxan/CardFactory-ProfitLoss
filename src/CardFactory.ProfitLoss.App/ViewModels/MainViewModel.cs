using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using CardFactory.ProfitLoss.Core.Models;
using CardFactory.ProfitLoss.Core.Services;
using CardFactory.ProfitLoss.ReportParsing.Models;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace CardFactory.ProfitLoss.App.ViewModels;

public sealed class MainViewModel : ObservableObject
{
    private readonly TeamPerformanceCalculator _teamCalculator = new();
    private bool _suspendAutoCalculate;

    private string _storeLocation = string.Empty;
    private DateTime? _selectedDate = DateTime.Today;
    private DateTime? _rangeStartDate = DateTime.Today.AddDays(-6);
    private string _historicalTargetMode = "Daily";
    private decimal _salesTarget;
    private decimal _abvTarget;
    private decimal _aubTarget;
    private decimal _totalSales;
    private decimal _actualAbv;
    private decimal _actualAub;
    private decimal _totalProfitLoss;
    private string _totalProfitLossText = "+£0.00";
    private string _totalProfitLossState = "None";
    private decimal _totalGiftCards;
    private int _totalGiftCardQuantity;
    private int _totalTransactions;
    private int _totalCountedUnits;
    private string _salesVarianceText = "—";
    private string _salesVarianceState = "None";
    private string _salesSummaryText = "—";
    private string _abvSummaryText = "—";
    private string _aubSummaryText = "—";
    private string _abvSummaryState = "None";
    private string _aubSummaryState = "None";
    private string _statusText = "Ready";
    private string _flooidStatusText = "Not signed in";
    private string _flooidStatusState = "None";
    private string _flooidLastUpdatedText = "Not retrieved yet";
    private string _branchDataMessage = string.Empty;
    private bool _branchReportDriven;
    private decimal _branchReportedAbv;
    private decimal _branchReportedAub;
    private decimal _branchTotalSales;
    private int _branchTotalTransactions;
    private int _branchTotalUnits;
    private decimal _branchActualAbv;
    private decimal _branchActualAub;
    private decimal _branchGiftCardSales;
    private int _branchGiftCardQuantity;
    private string _branchBestHourText = "—";

    public MainViewModel()
    {
        HistoricalTargetModes = new[] { "Daily", "Date Range" };
        AddOperatorCommand = new RelayCommand(AddOperator);
        RemoveOperatorCommand = new RelayCommand<OperatorRowViewModel>(RemoveOperator);
        AddBranchGiftCardCommand = new RelayCommand(AddBranchGiftCard);
        RemoveBranchGiftCardCommand = new RelayCommand<BranchGiftCardRowViewModel>(RemoveBranchGiftCard);
        Operators.CollectionChanged += Operators_CollectionChanged;
        BranchHours.CollectionChanged += BranchHours_CollectionChanged;
        BranchGiftCards.CollectionChanged += BranchGiftCards_CollectionChanged;

        Operators.Add(new OperatorRowViewModel());
        BranchGiftCards.Add(new BranchGiftCardRowViewModel());
        Calculate();
        RecalculateBranch();
    }

    public ObservableCollection<OperatorRowViewModel> Operators { get; } = new();
    public ObservableCollection<BranchHourlyRowViewModel> BranchHours { get; } = new();
    /// <summary>Each day of the week pulled from Branch Performance; empty for a single day.</summary>
    public IReadOnlyList<BranchDayFigure> BranchDays { get; private set; } = Array.Empty<BranchDayFigure>();

    // Owner, 18 Nov 2026 (K2): a range pull's hours - each day's (the week heat map) and the
    // period's own summary (By hour's table on a week). Empty for a single day.
    public IReadOnlyList<BranchDayHours> BranchDayHours { get; private set; } = Array.Empty<BranchDayHours>();
    public IReadOnlyList<BranchHourFigure> BranchPeriodHours { get; private set; } = Array.Empty<BranchHourFigure>();
    public ObservableCollection<BranchGiftCardRowViewModel> BranchGiftCards { get; } = new();
    public IReadOnlyList<string> HistoricalTargetModes { get; }
    public IRelayCommand AddOperatorCommand { get; }
    public IRelayCommand<OperatorRowViewModel> RemoveOperatorCommand { get; }
    public IRelayCommand AddBranchGiftCardCommand { get; }
    public IRelayCommand<BranchGiftCardRowViewModel> RemoveBranchGiftCardCommand { get; }

    public string StoreLocation
    {
        get => _storeLocation;
        set { if (SetProperty(ref _storeLocation, value)) { OnPropertyChanged(nameof(HeaderStoreText)); OnPropertyChanged(nameof(HeaderPillText)); } }
    }

    // Stage 6B.21: what the header shows for the store. Blank until Flooid says, rather
    // than a placeholder that could be mistaken for a real outlet.
    public string HeaderStoreText => string.IsNullOrWhiteSpace(_storeLocation) ? string.Empty : _storeLocation;

    // Owner, 4 Dec 2026 (concept C4): once connected the header pill shows the store itself (the green dot
    // says it is connected); "CONNECTED" only until the first report has given the store's name.
    public string HeaderPillText => string.IsNullOrWhiteSpace(_storeLocation) ? "CONNECTED" : _storeLocation;

    private string _headerUpdatedText = string.Empty;

    // Stage 6B.21: replaces what the section labels used to say. Since 6B.11 removed them
    // the time of the last retrieval has had nowhere to live, and the overlay only exists
    // while a retrieval is running.
    public string HeaderUpdatedText { get => _headerUpdatedText; set { if (SetProperty(ref _headerUpdatedText, value)) OnPropertyChanged(nameof(PanelStoreSubText)); } }

    // SDE4 (owner, 4 Dec 2026): the second line of the side panel's store card - "Thu 4 Dec · updated 2 min ago".
    public string PanelStoreSubText =>
        ((SelectedDate ?? DateTime.Today).ToString("ddd d MMM") + " " + HeaderUpdatedText).Trim();

    // Freshness (design 1A): when the figures were last retrieved. The header reads
    // "updated 12 min ago"; after an hour the dot and text turn amber (IsStale).
    private DateTime? _lastUpdatedAt;
    private bool _isStale;

    public DateTime? LastUpdatedAt
    {
        get => _lastUpdatedAt;
        set { if (SetProperty(ref _lastUpdatedAt, value)) { OnPropertyChanged(nameof(HasUpdateTime)); RefreshFreshness(); } }
    }

    public bool HasUpdateTime => LastUpdatedAt.HasValue;
    public bool IsStale { get => _isStale; private set => SetProperty(ref _isStale, value); }

    /// <summary>Re-words "updated … ago". Called on a timer by the window, and when the time changes.</summary>
    public void RefreshFreshness()
    {
        if (LastUpdatedAt is not { } at) { HeaderUpdatedText = string.Empty; IsStale = false; return; }
        var age = DateTime.Now - at;
        var minutes = (int)Math.Max(0, age.TotalMinutes);
        HeaderUpdatedText = minutes < 1 ? "· updated just now"
            : minutes < 60 ? "· updated " + minutes + " min ago"
            : "· updated " + (minutes / 60) + " hr " + (minutes % 60) + " min ago";
        IsStale = minutes >= 60;
    }

    public DateTime? SelectedDate
    {
        get => _selectedDate;
        set { if (SetProperty(ref _selectedDate, value)) { OnPropertyChanged(nameof(RangeDayCountText)); OnPropertyChanged(nameof(PeriodDisplayText)); OnPropertyChanged(nameof(PanelStoreSubText)); ClearReportsIfPeriodChanged(); } }
    }

    // Stage 6A.75: in Date Range mode the PERIOD control is an explicit range rather
    // than a single week-ending date. SelectedDate is the LAST day of that range;
    // RangeStartDate is the first. Daily mode ignores RangeStartDate entirely.
    public DateTime? RangeStartDate
    {
        get => _rangeStartDate;
        set { if (SetProperty(ref _rangeStartDate, value)) { OnPropertyChanged(nameof(RangeDayCountText)); OnPropertyChanged(nameof(PeriodDisplayText)); ClearReportsIfPeriodChanged(); } }
    }

    // Shown beside the range so a long pull is never silent.
    // Stage 6A.89: keep the range coherent. The two date buttons already refuse an
    // inverted range, but a restored state can produce one without going through
    // them: 6A.73 forces a fresh session onto today's date, so a start saved in the
    // future ends up later than the end. Called after the startup restore and again
    // before every pull, so no route reaches Flooid with "from" after "to".
    public void NormaliseDateRange()
    {
        var end = (SelectedDate ?? DateTime.Today).Date;
        var start = (RangeStartDate ?? end.AddDays(-6)).Date;
        if (start > end) RangeStartDate = end.AddDays(-6);
    }

    // K1: the one date button on the main screen. "Thu 24/09/2026", or for a range
    // "Mon 21/09 – Thu 24/09/2026" with the day count shown beside it.
    public bool IsRangeMode => string.Equals(HistoricalTargetMode, "Date Range", StringComparison.OrdinalIgnoreCase);
    public string PeriodLabel => IsRangeMode ? "DATES" : "DATE";
    public string PeriodDisplayText
    {
        get
        {
            var end = (_selectedDate ?? DateTime.Today).Date;
            if (!IsRangeMode) return end.ToString("ddd dd/MM/yyyy");
            var start = (_rangeStartDate ?? end.AddDays(-6)).Date;
            return start.ToString("ddd dd/MM") + " – " + end.ToString("ddd dd/MM/yyyy");
        }
    }

    public string RangeDayCountText
    {
        get
        {
            var start = (_rangeStartDate ?? DateTime.Today).Date;
            var end = (_selectedDate ?? DateTime.Today).Date;
            if (end < start) return "\u2014";
            var days = (end - start).Days + 1;
            return days == 1 ? "1 day" : days + " days";
        }
    }

    public string HistoricalTargetMode
    {
        get => _historicalTargetMode;
        set
        {
            if (!SetProperty(ref _historicalTargetMode, value)) return;
            OnPropertyChanged(nameof(IsRangeMode));
            OnPropertyChanged(nameof(PeriodLabel));
            OnPropertyChanged(nameof(PeriodDisplayText));
            // Switching into Date Range seeds it as the seven days ending on the
            // currently selected date, so it behaves exactly as the old week-ending
            // control did until one end is deliberately changed.
            if (string.Equals(value, "Date Range", StringComparison.OrdinalIgnoreCase))
                RangeStartDate = (_selectedDate ?? DateTime.Today).Date.AddDays(-6);
            ClearReportsIfPeriodChanged();
        }
    }
    public decimal SalesTarget
    {
        get => _salesTarget;
        set
        {
            if (!SetProperty(ref _salesTarget, Math.Max(0m, value))) return;
            if (!_fillingSalesTargetFromXdRoster) SalesTargetFromXdRoster = false;   // typed over: no longer XD Roster's
            CalculateIfReady();
        }
    }

    // PeopleHub (owner, 3 Dec 2026, concepts X1 + S1): the Sales target filled from XD Roster's
    // Budget Sales shows a green "XD Roster" tag until it is typed over; signed out, the tag offers
    // to sign in.
    private bool _fillingSalesTargetFromXdRoster;
    private bool _salesTargetFromXdRoster;
    private bool _peopleHubSignedIn;

    public bool SalesTargetFromXdRoster
    {
        get => _salesTargetFromXdRoster;
        private set
        {
            if (SetProperty(ref _salesTargetFromXdRoster, value)) UpdateXdRosterChip();
        }
    }

    // The one tab under the Sales target (owner, 3 Dec 2026, concepts C1 + W1): "Connect PeopleHub"
    // before any budgets are saved; green "XD Roster" while the box holds a saved budget; amber
    // "XD Roster · n days left – update" with a week or less saved; red "update needed" when today
    // isn't saved. States: "", Connect, Good, Warn, Bad.
    private DateTime? _xdRosterLastDay;
    private bool _xdRosterEverSaved;
    private string _xdRosterChipState = string.Empty;
    private string _xdRosterChipText = string.Empty;

    public string XdRosterChipState
    {
        get => _xdRosterChipState;
        private set => SetProperty(ref _xdRosterChipState, value);
    }

    public string XdRosterChipText
    {
        get => _xdRosterChipText;
        private set => SetProperty(ref _xdRosterChipText, value);
    }

    public void SetXdRosterCoverage(DateTime? lastDay)
    {
        _xdRosterLastDay = lastDay?.Date;
        _xdRosterEverSaved = lastDay is not null;
        UpdateXdRosterChip();
    }

    private void UpdateXdRosterChip()
    {
        var today = DateTime.Today;
        if (!_xdRosterEverSaved)
        {
            XdRosterChipText = "Connect PeopleHub";
            XdRosterChipState = "Connect";
            return;
        }
        var daysLeft = (_xdRosterLastDay!.Value - today).Days + 1;
        if (daysLeft <= 0)
        {
            XdRosterChipText = "XD Roster · update needed";
            XdRosterChipState = "Bad";
        }
        else if (daysLeft <= 7)
        {
            XdRosterChipText = $"XD Roster · {daysLeft} day{(daysLeft == 1 ? "" : "s")} left – update";
            XdRosterChipState = "Warn";
        }
        else if (SalesTargetFromXdRoster)
        {
            XdRosterChipText = "XD Roster";
            XdRosterChipState = "Good";
        }
        else
        {
            XdRosterChipText = string.Empty;
            XdRosterChipState = string.Empty;
        }
    }

    public bool PeopleHubSignedIn
    {
        get => _peopleHubSignedIn;
        set => SetProperty(ref _peopleHubSignedIn, value);
    }

    public void SetSalesTargetFromXdRoster(decimal budgetSales)
    {
        _fillingSalesTargetFromXdRoster = true;
        try { SalesTarget = Math.Round(budgetSales, 2); }
        finally { _fillingSalesTargetFromXdRoster = false; }
        SalesTargetFromXdRoster = true;
    }
    public decimal AbvTarget
    {
        get => _abvTarget;
        set
        {
            if (!SetProperty(ref _abvTarget, Math.Max(0m, value))) return;
            OnPropertyChanged(nameof(AbvFromLastYear));
            CalculateIfReady();
        }
    }
    public decimal AubTarget
    {
        get => _aubTarget;
        set
        {
            if (!SetProperty(ref _aubTarget, Math.Max(0m, value))) return;
            OnPropertyChanged(nameof(AubFromLastYear));
            CalculateIfReady();
        }
    }

    // Targets from last year (owner, 16 Oct 2026, concept T2). The yellow "LY" tab under a
    // target shows only while that target still holds the value worked out from last year;
    // typing over it removes the tab.
    private LastYearTargets? _lastYearTargets;
    public LastYearTargets? LastYearResult => _lastYearTargets;
    public bool AbvFromLastYear => _lastYearTargets is { } t && _abvTarget == t.AbvTarget;
    public bool AubFromLastYear => _lastYearTargets is { } t && _aubTarget == t.AubTarget;
    public string AbvLastYearChipText => _lastYearTargets is { } t ? "LY " + SignedPercent(t.AbvPercent) : string.Empty;
    public string AubLastYearChipText => _lastYearTargets is { } t ? "LY " + SignedPercent(t.AubPercent) : string.Empty;
    public string AbvLastYearTooltip => _lastYearTargets is { } t
        ? $"ABV target from last year\n{LastYearPeriodText(t)}: £{t.LastYearAbv:N2}\n(gift cards taken out)\n£{t.LastYearAbv:N2} {SignedPercent(t.AbvPercent, spaced: true)} = £{t.AbvTarget:N2}"
        : string.Empty;
    public string AubLastYearTooltip => _lastYearTargets is { } t
        ? $"AUB target from last year\n{LastYearPeriodText(t)}: {t.LastYearAub:N2}\n(gift cards taken out)\n{t.LastYearAub:N2} {SignedPercent(t.AubPercent, spaced: true)} = {t.AubTarget:N2}"
        : string.Empty;

    /// <summary>Puts last year's targets in the ABV and AUB boxes. The Sales target is left alone.</summary>
    public void ApplyLastYearTargets(LastYearTargets targets)
    {
        _lastYearTargets = targets;
        AbvTarget = targets.AbvTarget;
        AubTarget = targets.AubTarget;
        RaiseLastYearChanged();
    }

    /// <summary>Forgets where the targets came from (the boxes keep their values).</summary>
    public void ClearLastYearTargets()
    {
        _lastYearTargets = null;
        RaiseLastYearChanged();
    }

    private void RaiseLastYearChanged()
    {
        OnPropertyChanged(nameof(LastYearResult));
        OnPropertyChanged(nameof(AbvFromLastYear));
        OnPropertyChanged(nameof(AubFromLastYear));
        OnPropertyChanged(nameof(AbvLastYearChipText));
        OnPropertyChanged(nameof(AubLastYearChipText));
        OnPropertyChanged(nameof(AbvLastYearTooltip));
        OnPropertyChanged(nameof(AubLastYearTooltip));
    }

    /// <summary>"Fri 17 Oct 2025", or "Mon 13 Oct 2025 - Sun 19 Oct 2025" for a range.</summary>
    public static string LastYearPeriodText(LastYearTargets t) =>
        t.FromDate.Date == t.ToDate.Date
            ? t.FromDate.ToString("ddd d MMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"))
            : t.FromDate.ToString("ddd d MMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB")) + " - "
              + t.ToDate.ToString("ddd d MMM yyyy", System.Globalization.CultureInfo.GetCultureInfo("en-GB"));

    private static string SignedPercent(decimal percent, bool spaced = false) =>
        (percent >= 0 ? "+" : "-") + (spaced ? " " : string.Empty)
        + Math.Abs(percent).ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "%";
    public decimal TotalSales { get => _totalSales; private set => SetProperty(ref _totalSales, value); }
    public decimal ActualAbv { get => _actualAbv; private set => SetProperty(ref _actualAbv, value); }
    public decimal ActualAub { get => _actualAub; private set => SetProperty(ref _actualAub, value); }
    public decimal TotalProfitLoss { get => _totalProfitLoss; private set => SetProperty(ref _totalProfitLoss, value); }
    public string TotalProfitLossText { get => _totalProfitLossText; private set => SetProperty(ref _totalProfitLossText, value); }
    public string TotalProfitLossState { get => _totalProfitLossState; private set => SetProperty(ref _totalProfitLossState, value); }
    public decimal TotalGiftCards { get => _totalGiftCards; private set => SetProperty(ref _totalGiftCards, value); }
    public int TotalGiftCardQuantity { get => _totalGiftCardQuantity; private set => SetProperty(ref _totalGiftCardQuantity, value); }
    public int TotalTransactions { get => _totalTransactions; private set => SetProperty(ref _totalTransactions, value); }
    public int TotalCountedUnits { get => _totalCountedUnits; private set => SetProperty(ref _totalCountedUnits, value); }
    public string SalesVarianceText { get => _salesVarianceText; private set => SetProperty(ref _salesVarianceText, value); }
    public string SalesVarianceState { get => _salesVarianceState; private set => SetProperty(ref _salesVarianceState, value); }
    public string SalesSummaryText { get => _salesSummaryText; private set => SetProperty(ref _salesSummaryText, value); }
    public string AbvSummaryText { get => _abvSummaryText; private set => SetProperty(ref _abvSummaryText, value); }
    public string AubSummaryText { get => _aubSummaryText; private set => SetProperty(ref _aubSummaryText, value); }
    public string AbvSummaryState { get => _abvSummaryState; private set => SetProperty(ref _abvSummaryState, value); }
    public string AubSummaryState { get => _aubSummaryState; private set => SetProperty(ref _aubSummaryState, value); }
    public string StatusText { get => _statusText; private set => SetProperty(ref _statusText, value); }
    public string FlooidStatusText { get => _flooidStatusText; private set => SetProperty(ref _flooidStatusText, value); }
    public string FlooidStatusState { get => _flooidStatusState; private set => SetProperty(ref _flooidStatusState, value); }
    public string FlooidLastUpdatedText { get => _flooidLastUpdatedText; private set => SetProperty(ref _flooidLastUpdatedText, value); }
    public string BranchDataMessage { get => _branchDataMessage; private set => SetProperty(ref _branchDataMessage, value); }
    public decimal BranchTotalSales { get => _branchTotalSales; private set => SetProperty(ref _branchTotalSales, value); }
    public int BranchTotalTransactions { get => _branchTotalTransactions; private set => SetProperty(ref _branchTotalTransactions, value); }
    public int BranchTotalUnits { get => _branchTotalUnits; private set => SetProperty(ref _branchTotalUnits, value); }
    public decimal BranchActualAbv { get => _branchActualAbv; private set => SetProperty(ref _branchActualAbv, value); }
    public decimal BranchActualAub { get => _branchActualAub; private set => SetProperty(ref _branchActualAub, value); }
    public decimal BranchGiftCardSales { get => _branchGiftCardSales; private set => SetProperty(ref _branchGiftCardSales, value); }
    public int BranchGiftCardQuantity { get => _branchGiftCardQuantity; private set => SetProperty(ref _branchGiftCardQuantity, value); }
    public string BranchBestHourText { get => _branchBestHourText; private set => SetProperty(ref _branchBestHourText, value); }

    public void SetFlooidStatus(string statusText, string state)
    {
        FlooidStatusText = string.IsNullOrWhiteSpace(statusText) ? "Flooid" : statusText;
        FlooidStatusState = string.IsNullOrWhiteSpace(state) ? "None" : state;
    }

    public void SetFlooidLastUpdated(DateTime timestamp)
    {
        FlooidLastUpdatedText = $"Updated {timestamp:dd/MM/yyyy HH:mm}";
    }

    public void SetBranchDataMessage(string? message) => BranchDataMessage = message?.Trim() ?? string.Empty;

    public void ApplyFlooidTeamReport(IReadOnlyList<OperatorInput> operators)
    {
        ArgumentNullException.ThrowIfNull(operators);
        _suspendAutoCalculate = true;
        try
        {
            Operators.Clear();
            foreach (var input in operators)
            {
                var row = new OperatorRowViewModel();
                row.LoadInput(input);
                Operators.Add(row);
            }

            if (Operators.Count == 0)
                Operators.Add(new OperatorRowViewModel());
        }
        finally
        {
            _suspendAutoCalculate = false;
        }

        Calculate();
        StatusText = "Team Performance updated from Flooid";
    }

    // Stage 6A.77: Branch Performance is a single day's hourly breakdown and
    // nothing else. Since 6A.75 it is always pulled for one day, so the period
    // branch this used to carry could never run; it has been removed rather
    // than left as a path that looks live.
    public void ApplyBranchPerformance(BranchPerformanceReportParseResult report)
    {
        _suspendAutoCalculate = true;
        try
        {
            // Owner, 3 Dec 2026: on a week the Branch Performance figures are the whole week's
            // (Flooid's PERIOD SUMMARY / period totals, which add up to the days - proven on page 18),
            // not the last day's, so they agree with Team Performance. A single day is unchanged.
            var wanted = SelectedDate?.Date;
            var day = report.Days.Count > 1
                ? null
                : report.Days.FirstOrDefault(d => wanted is not null && d.Date.Date == wanted.Value) ?? report.Days.FirstOrDefault();

            // A report with no per-day breakdown still has its period totals, which
            // for a single-day pull are that day's figures.
            var hours = day?.Hours ?? report.PeriodSummary;
            var total = day?.Total ?? report.PeriodTotal;

            BranchHours.Clear();
            foreach (var item in hours)
            {
                if (item.Sales == 0m) continue;

                var row = new BranchHourlyRowViewModel(item.TimeBand);
                row.LoadReport(item.Sales, item.Transactions, item.Units, item.Abv, item.Aub, item.PercentOfSales);
                BranchHours.Add(row);
            }

            _branchReportDriven = true;
            // The weekly Team Scorecard's day-by-day table (owner, 21 Oct 2026, W1): a range
            // pull gives one block per day; a single day keeps none.
            BranchDays = report.Days.Count > 1
                ? report.Days.Select(d => new BranchDayFigure(d.Date.Date, d.Total.Sales, d.Total.Transactions, d.Total.Abv, d.Total.Aub)).ToList()
                : Array.Empty<BranchDayFigure>();
            static BranchHourFigure Hour(BranchHourlyRecord h) => new(h.TimeBand, h.Sales, h.Transactions, h.Abv);
            BranchDayHours = report.Days.Count > 1
                ? report.Days.Select(d => new BranchDayHours(d.Date.Date, d.Hours.Select(Hour).ToList())).ToList()
                : Array.Empty<BranchDayHours>();
            BranchPeriodHours = report.Days.Count > 1
                ? report.PeriodSummary.Select(Hour).ToList()
                : Array.Empty<BranchHourFigure>();
            _branchReportedAbv = total.Abv;
            _branchReportedAub = total.Aub;
            BranchDataMessage = BranchHours.Count == 0
                ? "No Branch Performance data found for this period"
                : string.Empty;
        }
        finally
        {
            _suspendAutoCalculate = false;
        }

        RecalculateBranch();
        StatusText = "Branch Performance updated from Flooid";
    }

    public void ApplyGiftCardReport(GiftCardReportParseResult report, bool updateTeam = true)
    {
        _suspendAutoCalculate = true;
        try
        {
            BranchGiftCards.Clear();
            if (report.Items.Count > 0)
            {
                foreach (var item in report.Items)
                {
                    var row = new BranchGiftCardRowViewModel();
                    var label = string.IsNullOrWhiteSpace(item.ProductCode)
                        ? item.Description
                        : $"{item.ProductCode} · {item.Description}";
                    row.Load(label, item.OperatorName, item.Quantity, item.Value);
                    BranchGiftCards.Add(row);
                }
            }
            else
            {
                foreach (var item in report.Operators)
                {
                    var row = new BranchGiftCardRowViewModel();
                    row.Load("Gift Cards", item.Name, item.Quantity, item.Value);
                    BranchGiftCards.Add(row);
                }
            }

            if (BranchGiftCards.Count == 0) BranchGiftCards.Add(new BranchGiftCardRowViewModel());

            if (updateTeam)
            {
                foreach (var giftCard in report.Operators)
                {
                    var teamRow = Operators.FirstOrDefault(row =>
                        string.Equals(NormaliseName(row.Name), NormaliseName(giftCard.Name), StringComparison.Ordinal));
                    if (teamRow is null) continue;
                    teamRow.GiftCardQuantityEntry = giftCard.Quantity <= 0 ? string.Empty : giftCard.Quantity.ToString();
                    teamRow.GiftCardValueEntry = giftCard.Value <= 0m ? string.Empty : giftCard.Value.ToString("0.##");
                }
            }
        }
        finally
        {
            _suspendAutoCalculate = false;
        }

        Calculate();
        RecalculateBranch();
    }

    /// <summary>Raised by <see cref="SetStatus"/>; the window shows it as a short note at the bottom.</summary>
    public event EventHandler<string>? Notice;

    /// <param name="notify">False for routine lines (switching section, starting up) that
    /// should not pop up a note.</param>
    public void SetStatus(string text, bool notify = true)
    {
        StatusText = text;
        if (notify) Notice?.Invoke(this, text);
    }

    public void ResetAppSettings()
    {
        _suspendAutoCalculate = true;
        try
        {
            StoreLocation = string.Empty;
            SelectedDate = DateTime.Today;
            HistoricalTargetMode = "Daily";
            RangeStartDate = DateTime.Today.AddDays(-6);
            SalesTarget = 0m;
            AbvTarget = 0m;
            AubTarget = 0m;
            ClearLastYearTargets();
        }
        finally
        {
            _suspendAutoCalculate = false;
        }

        Calculate();
        StatusText = "App settings reset to defaults";
    }

    private void AddOperator()
    {
        Operators.Add(new OperatorRowViewModel());
        StatusText = "Team member added";
    }

    private void RemoveOperator(OperatorRowViewModel? row)
    {
        if (row is null) return;
        if (Operators.Count == 1) row.Reset();
        else Operators.Remove(row);
        StatusText = "Team member removed";
    }

    private void AddBranchGiftCard()
    {
        BranchGiftCards.Add(new BranchGiftCardRowViewModel());
        StatusText = "Gift card row added";
    }

    private void RemoveBranchGiftCard(BranchGiftCardRowViewModel? row)
    {
        if (row is null) return;
        if (BranchGiftCards.Count == 1)
        {
            row.Load(string.Empty, string.Empty, 0, 0m);
        }
        else
        {
            BranchGiftCards.Remove(row);
        }
        RecalculateBranchIfReady();
        StatusText = "Gift card row removed";
    }

    private void BranchHours_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (BranchHourlyRowViewModel row in e.OldItems) row.PropertyChanged -= BranchHour_PropertyChanged;
        }
        if (e.NewItems is not null)
        {
            foreach (BranchHourlyRowViewModel row in e.NewItems) row.PropertyChanged += BranchHour_PropertyChanged;
        }
        RecalculateBranchIfReady();
    }

    private void BranchGiftCards_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (BranchGiftCardRowViewModel row in e.OldItems) row.PropertyChanged -= BranchGiftCard_PropertyChanged;
        }
        if (e.NewItems is not null)
        {
            foreach (BranchGiftCardRowViewModel row in e.NewItems) row.PropertyChanged += BranchGiftCard_PropertyChanged;
        }
        RecalculateBranchIfReady();
    }

    private void BranchHour_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BranchHourlyRowViewModel.SalesEntry)
            or nameof(BranchHourlyRowViewModel.TransactionsEntry)
            or nameof(BranchHourlyRowViewModel.UnitsEntry))
        {
            if (!_suspendAutoCalculate) _branchReportDriven = false;
            RecalculateBranchIfReady();
        }
    }

    private void BranchGiftCard_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(BranchGiftCardRowViewModel.QuantityEntry)
            or nameof(BranchGiftCardRowViewModel.SalesEntry))
        {
            RecalculateBranchIfReady();
        }
    }

    private void RecalculateBranchIfReady()
    {
        if (!_suspendAutoCalculate) RecalculateBranch();
    }

    private void RecalculateBranch()
    {
        BranchTotalSales = BranchHours.Sum(row => row.Sales);
        BranchTotalTransactions = BranchHours.Sum(row => row.Transactions);
        BranchTotalUnits = BranchHours.Sum(row => row.Units);
        BranchActualAbv = _branchReportDriven
            ? _branchReportedAbv
            : BranchTotalTransactions > 0 ? BranchTotalSales / BranchTotalTransactions : 0m;
        BranchActualAub = _branchReportDriven
            ? _branchReportedAub
            : BranchTotalTransactions > 0 ? (decimal)BranchTotalUnits / BranchTotalTransactions : 0m;
        BranchGiftCardQuantity = BranchGiftCards.Sum(row => row.Quantity);
        BranchGiftCardSales = BranchGiftCards.Sum(row => row.Sales);

        var maxSales = BranchHours.Count == 0 ? 0m : BranchHours.Max(row => row.Sales);
        BranchBestHourText = maxSales > 0m
            ? BranchHours.First(row => row.Sales == maxSales).TimeBand
            : "—";

        foreach (var row in BranchHours)
        {
            if (!_branchReportDriven || !row.IsReportDriven)
                row.PercentOfSales = BranchTotalSales > 0m ? (row.Sales / BranchTotalSales) * 100m : 0m;
            row.IsStrongestHour = maxSales > 0m && row.Sales == maxSales;
        }

        // Bars in the % Sales column (design 5A): each hour against the busiest one.
        var maxShare = BranchHours.Count == 0 ? 0m : BranchHours.Max(row => row.PercentOfSales);
        foreach (var row in BranchHours)
            row.BarFraction = maxShare > 0m ? (double)(row.PercentOfSales / maxShare) : 0d;
    }

    private void Operators_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        if (e.OldItems is not null)
        {
            foreach (OperatorRowViewModel row in e.OldItems)
            {
                row.PropertyChanged -= Operator_PropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (OperatorRowViewModel row in e.NewItems)
            {
                row.PropertyChanged += Operator_PropertyChanged;
            }
        }

        CalculateIfReady();
    }

    private void Operator_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(OperatorRowViewModel.SalesEntry)
            or nameof(OperatorRowViewModel.GiftCardValueEntry)
            or nameof(OperatorRowViewModel.GiftCardQuantityEntry)
            or nameof(OperatorRowViewModel.TransactionsEntry)
            or nameof(OperatorRowViewModel.UnitsEntry))
        {
            CalculateIfReady();
        }
    }

    private void CalculateIfReady()
    {
        if (!_suspendAutoCalculate)
        {
            Calculate();
        }
    }

    private void Calculate()
    {
        var targets = new PerformanceTargets(SalesTarget, AbvTarget, AubTarget);
        var inputs = Operators.Select(row => row.ToInput()).ToList();
        var team = _teamCalculator.Calculate(inputs, targets);

        for (var index = 0; index < Operators.Count && index < team.Operators.Count; index++)
        {
            Operators[index].ApplyPerformance(team.Operators[index], targets);
        }

        TotalSales = team.TotalCountedSales;
        TotalGiftCards = team.TotalGiftCardValue;
        TotalGiftCardQuantity = team.TotalGiftCardQuantity;
        TotalTransactions = team.TotalTransactions;
        TotalCountedUnits = team.TotalCountedUnits;
        ActualAbv = team.ActualAbv;
        ActualAub = team.ActualAub;
        TotalProfitLoss = team.TotalProfitLoss;
        TotalProfitLossText = FormatSignedMoney(team.TotalProfitLoss);
        TotalProfitLossState = targets.AbvTarget > 0m && team.TotalTransactions > 0
            ? GetState(team.TotalProfitLoss)
            : "None";

        SalesVarianceText = FormatSignedMoney(team.SalesVariance);
        SalesVarianceState = GetState(team.SalesVariance);
        SalesSummaryText = FormatArrowMoney(team.SalesVariance);
        AbvSummaryText = FormatArrowMoney(team.AbvVariance);
        AbvSummaryState = GetState(team.AbvVariance);
        AubSummaryText = FormatArrowNumber(team.AubVariance);
        AubSummaryState = GetState(team.AubVariance);
        StatusText = "Calculations are up to date";

        // Top performers strip (design C1): best ABV, AUB and P&L among people with enough
        // transactions to count. Rules in Core/Services/TopPerformers.
        var tops = TopPerformers.Find(team.Operators, targets.AbvTarget > 0m);
        bool Best(OperatorRowViewModel row, string measure) =>
            !string.IsNullOrWhiteSpace(row.Name)
            && tops.Any(t => t.Measure == measure && t.Names.Contains(row.Name.Trim()));
        foreach (var row in Operators)
        {
            row.IsBestProfitLoss = Best(row, "P&L");
            row.IsBestAbv = Best(row, "ABV");
            row.IsBestAub = Best(row, "AUB");
        }
        TopPerformerChips = tops
            .Select(t => new TopPerformerChip(
                "BEST " + t.Measure,
                string.Join(" & ", t.Names),
                t.Measure == "P&L" ? FormatSignedMoney(t.Value) : t.Measure == "ABV" ? $"£{t.Value:N2}" : $"{t.Value:N2}",
                t.Measure == "P&L" ? GetState(t.Value) : "None"))
            .ToList();
    }

    private IReadOnlyList<TopPerformerChip> _topPerformerChips = Array.Empty<TopPerformerChip>();

    public IReadOnlyList<TopPerformerChip> TopPerformerChips
    {
        get => _topPerformerChips;
        private set
        {
            if (SetProperty(ref _topPerformerChips, value)) OnPropertyChanged(nameof(HasTopPerformers));
        }
    }

    public bool HasTopPerformers => TopPerformerChips.Count > 0;

    // ---------------------------------------------------------------- Reports (design C)
    // Voids, returns and no-sales per person, from the Refunds, Voids & No Sales report the
    // Team figures already come from. Flagged as worth a look (owner, 2 Nov 2026, was £20 for
    // both): a person's voids of £30 or more, refunds of £25 or more.
    public const decimal VoidsFlagValue = 30m;
    public const decimal RefundsFlagValue = 25m;

    public ObservableCollection<ReportPersonRow> ReportRows { get; } = new();

    private decimal _reportVoidsValue, _reportRefundsValue;
    private int _reportVoidsQuantity, _reportRefundsQuantity, _reportNoSales;

    public decimal ReportVoidsValue { get => _reportVoidsValue; private set => SetProperty(ref _reportVoidsValue, value); }
    public int ReportVoidsQuantity { get => _reportVoidsQuantity; private set => SetProperty(ref _reportVoidsQuantity, value); }
    public decimal ReportRefundsValue { get => _reportRefundsValue; private set => SetProperty(ref _reportRefundsValue, value); }
    public int ReportRefundsQuantity { get => _reportRefundsQuantity; private set => SetProperty(ref _reportRefundsQuantity, value); }
    public int ReportNoSales { get => _reportNoSales; private set => SetProperty(ref _reportNoSales, value); }
    public bool HasReportData => ReportRows.Count > 0;

    // Staff discounts come from a separate report (Discounts and Price Overrides), so they
    // can be missing when the Refunds figures are not. Null means "not retrieved" and shows
    // as a dash, never as £0.00.
    private IReadOnlyList<OperatorActivityRecord> _reportActivity = Array.Empty<OperatorActivityRecord>();
    private IReadOnlyList<DiscountLineRecord>? _reportStaffDiscounts;
    private IReadOnlyList<ActivityReasonRecord>? _reportReasons;
    private string _reportStaffDiscountText = "—";
    private string _reportStaffDiscountDetail = string.Empty;

    public string ReportStaffDiscountText { get => _reportStaffDiscountText; private set => SetProperty(ref _reportStaffDiscountText, value); }
    public string ReportStaffDiscountDetail { get => _reportStaffDiscountDetail; private set => SetProperty(ref _reportStaffDiscountDetail, value); }

    /// <summary>Staff discount total and item count as numbers (the Daily Briefing prints them);
    /// null when the Discounts and Price Overrides report has not been retrieved.</summary>
    public decimal? ReportStaffDiscountValue => _reportStaffDiscounts?.Sum(line => line.DiscountValue);
    public decimal? ReportStaffDiscountQuantity => _reportStaffDiscounts?.Sum(line => line.Quantity);

    /// <summary>One person's staff discount lines (Reports › Staff discount, owner 5 Dec 2026, R4);
    /// null when the Discounts and Price Overrides report has not been retrieved.</summary>
    public IReadOnlyList<DiscountLineRecord>? StaffDiscountLinesFor(string operatorId) =>
        _reportStaffDiscounts?.Where(line => line.OperatorId == operatorId).ToList();

    // Stamps (owner, 16 Nov 2026): only the Stamps add-on uses them now - the Reports tile, the
    // Stamp Count and the Team Scorecard tile are gone - so only the report's lines are kept.
    /// <param name="items">The stamp lines (the Stamps department of the all-items report, since
    /// 16 Nov 2026), for the Stamps add-on; null when not retrieved.</param>
    public void ApplyStampItems(IReadOnlyList<GiftCardItemRecord>? items)
    {
        _reportStampItems = items;
        if (items is not null) _reportPeriod = CurrentPeriod();
        AddOnDataChanged?.Invoke(this, EventArgs.Empty);
    }

    // Add-on Sales (owner, 16 Nov 2026): every item line from Item Sales By Operator with all
    // product groups, and the Stamps lines from it. Null = not retrieved. Pulled on every pull
    // since 16 Nov 2026 (the Gift Cards come from the same report) and cleared with the other
    // Reports figures when the day or range changes.
    private IReadOnlyList<GiftCardItemRecord>? _reportStampItems;
    private IReadOnlyList<GiftCardItemRecord>? _reportAllItems;

    /// <summary>Raised whenever the add-on figures change, so the Add-on Sales tab can redraw.</summary>
    public event EventHandler? AddOnDataChanged;

    public bool HasAddOnData => _reportAllItems is not null;

    /// <summary>Every line of the all-items report for the date on the calendar (Item lookup, concept L1); null before it is fetched.</summary>
    public IReadOnlyList<GiftCardItemRecord>? AllItemLines => _reportAllItems;

    public void ApplyAllItemSales(IReadOnlyList<GiftCardItemRecord>? items)
    {
        _reportAllItems = items;
        if (items is not null) _reportPeriod = CurrentPeriod();
        OnPropertyChanged(nameof(HasAddOnData));
        AddOnDataChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>The tracked add-ons' figures, or null when the items have not been retrieved.</summary>
    /// Stamps is left out while its lines are not held, so it never shows a 0 that only means
    /// "not fetched".
    public AddOnSalesSummary? AddOnSummary(IReadOnlyList<AddOnItem> tracked) =>
        _reportAllItems is null
            ? null
            : AddOnSalesSummary.Build(tracked.Where(i => !i.IsStamps || _reportStampItems is not null).ToList(), _reportAllItems, _reportStampItems);

    /// <summary>Reports R4 (5 Dec 2026): the reasons from Flooid's "Detailed by Reason" output, or null
    /// when they could not be retrieved. Shown on the picked person's card only; no figure uses them.</summary>
    public void ApplyActivityReasons(IReadOnlyList<ActivityReasonRecord>? reasons)
    {
        _reportReasons = reasons;
        ReportReasonsChanged?.Invoke(this, EventArgs.Empty);
    }

    public event EventHandler? ReportReasonsChanged;

    /// <summary>One person's reason lines, or null when the reasons were not retrieved.</summary>
    public IReadOnlyList<ActivityReasonRecord>? ReasonsFor(string operatorId) =>
        _reportReasons?.Where(line => line.OperatorId == operatorId).ToList();

    public void ApplyActivityReport(IReadOnlyList<OperatorActivityRecord> activity)
    {
        _reportActivity = activity;
        _reportPeriod = CurrentPeriod();
        RebuildReportRows();
    }

    /// <param name="staffDiscountLines">The report's staff discount lines, or null when the
    /// report could not be retrieved.</param>
    public void ApplyStaffDiscounts(IReadOnlyList<DiscountLineRecord>? staffDiscountLines)
    {
        _reportStaffDiscounts = staffDiscountLines;
        if (staffDiscountLines is not null) _reportPeriod = CurrentPeriod();
        RebuildReportRows();
    }

    private void RebuildReportRows()
    {
        var activity = _reportActivity;
        var discounts = _reportStaffDiscounts;
        // The discounts report gives an operator code only; the name comes from the Refunds
        // report, where every row is "code - name".
        var discountByOperator = (discounts ?? Array.Empty<DiscountLineRecord>())
            .GroupBy(line => line.OperatorId)
            .ToDictionary(group => group.Key, group => group.Sum(line => line.DiscountValue));
        string StaffDiscountFor(string operatorId) => discounts is null
            ? "—"
            : $"£{(discountByOperator.TryGetValue(operatorId, out var value) ? value : 0m):N2}";
        decimal? StaffDiscountValueFor(string operatorId) => discounts is null
            ? null
            : discountByOperator.GetValueOrDefault(operatorId);

        var people = activity
            .Select(p => (p.OperatorId, Row: new ReportPersonRow(
                p.Name,
                p.VoidsQuantity,
                p.VoidsValue,
                p.RefundsQuantity,
                p.TotalRefundsValue,
                p.NoSales,
                p.VoidsValue >= VoidsFlagValue,
                p.TotalRefundsValue >= RefundsFlagValue,
                StaffDiscountFor(p.OperatorId),
                p.OperatorId,
                StaffDiscountValueFor(p.OperatorId))))
            .ToList();
        // Anyone who gave a staff discount but is not on the Refunds report still appears.
        foreach (var operatorId in discountByOperator.Keys.Where(id => activity.All(p => p.OperatorId != id)))
            people.Add((operatorId, new ReportPersonRow(operatorId, 0, 0m, 0, 0m, 0, false, false, StaffDiscountFor(operatorId),
                operatorId, StaffDiscountValueFor(operatorId))));

        ReportRows.Clear();
        foreach (var (_, row) in people
                     .OrderByDescending(p => p.Row.VoidsValue + p.Row.RefundsValue)
                     .ThenByDescending(p => discountByOperator.GetValueOrDefault(p.OperatorId))
                     .ThenBy(p => p.Row.Name, StringComparer.OrdinalIgnoreCase))
        {
            ReportRows.Add(row);
        }

        ReportVoidsValue = activity.Sum(p => p.VoidsValue);
        ReportVoidsQuantity = activity.Sum(p => p.VoidsQuantity);
        ReportRefundsValue = activity.Sum(p => p.TotalRefundsValue);
        ReportRefundsQuantity = activity.Sum(p => p.RefundsQuantity);
        ReportNoSales = activity.Sum(p => p.NoSales);
        ReportStaffDiscountText = discounts is null ? "—" : $"£{discounts.Sum(line => line.DiscountValue):N2}";
        ReportStaffDiscountDetail = discounts is null ? "not retrieved" : $"{discounts.Sum(line => line.Quantity):0.##} items";
        OnPropertyChanged(nameof(HasReportData));
    }

    public void ClearActivityReport()
    {
        _reportActivity = Array.Empty<OperatorActivityRecord>();
        _reportStaffDiscounts = null;
        _reportReasons = null;
        _reportStampItems = null;
        _reportAllItems = null;
        _reportPeriod = null;
        RebuildReportRows();
        OnPropertyChanged(nameof(HasAddOnData));
        AddOnDataChanged?.Invoke(this, EventArgs.Empty);
    }

    // Reports have no date line of their own, so figures for one day must never sit on
    // screen under another. The day or range the Reports figures were pulled for; when the
    // date or range is changed away from it they are cleared ("—") until Generate reports
    // is pressed again. Team and Branch figures are not affected.
    private (DateTime From, DateTime To)? _reportPeriod;

    private (DateTime From, DateTime To) CurrentPeriod()
    {
        var end = (_selectedDate ?? DateTime.Today).Date;
        var start = IsRangeMode ? (_rangeStartDate ?? end.AddDays(-6)).Date : end;
        return (start, end);
    }

    private void ClearReportsIfPeriodChanged()
    {
        if (_reportPeriod is { } held && held != CurrentPeriod()) ClearActivityReport();
    }

    private static string NormaliseName(string? value) =>
        string.Concat((value ?? string.Empty).Where(char.IsLetterOrDigit)).ToUpperInvariant();

    private static string GetState(decimal? value) => value is null ? "None" : value.Value >= 0m ? "Good" : "Bad";
    private static string FormatSignedMoney(decimal? value) => value is null ? "—" : value.Value >= 0m ? $"+£{value.Value:N2}" : $"-£{Math.Abs(value.Value):N2}";
    private static string FormatArrowMoney(decimal? value) => value is null ? "—" : value.Value >= 0m ? $"▲ £{Math.Abs(value.Value):N2}" : $"▼ £{Math.Abs(value.Value):N2}";
    private static string FormatArrowNumber(decimal? value) => value is null ? "—" : value.Value >= 0m ? $"▲ {Math.Abs(value.Value):N2}" : $"▼ {Math.Abs(value.Value):N2}";
}

/// <summary>One day of a week's Branch Performance (Flooid's own figures), for the weekly Team Scorecard.</summary>
public sealed record BranchDayFigure(DateTime Date, decimal Sales, int Transactions, decimal Abv, decimal Aub);

/// <summary>One hour band from Flooid's Branch Performance report (K2, By hour on a week).</summary>
public sealed record BranchHourFigure(string TimeBand, decimal Sales, int Transactions, decimal Abv);

/// <summary>One day's hours from a range pull (the week heat map, K2).</summary>
public sealed record BranchDayHours(DateTime Date, IReadOnlyList<BranchHourFigure> Hours);

/// <summary>One chip in the top performers strip. State Good / Bad colours a P&amp;L value.</summary>
public sealed record TopPerformerChip(string Label, string Names, string Value, string State);

/// <summary>One person's row in the Reports section.</summary>
public sealed record ReportPersonRow(
    string Name,
    int VoidsQuantity,
    decimal VoidsValue,
    int RefundsQuantity,
    decimal RefundsValue,
    int NoSales,
    bool VoidsFlagged,
    bool RefundsFlagged,
    string StaffDiscount,
    string OperatorId = "",
    decimal? StaffDiscountValue = null)
{
    /// <summary>Initials for the circle beside the name (R4, 5 Dec 2026).</summary>
    public string Initials =>
        string.Concat((Name ?? string.Empty).Split(' ', StringSplitOptions.RemoveEmptyEntries).Take(2).Select(p => char.ToUpperInvariant(p[0])));
}
