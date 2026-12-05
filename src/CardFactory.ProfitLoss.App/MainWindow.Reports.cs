using System.Collections.Specialized;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using CardFactory.ProfitLoss.App.ViewModels;

namespace CardFactory.ProfitLoss.App;

/// <summary>
/// Reports R4 (owner, 5 Dec 2026, REPORTS2.png): a tab per report - Voids, Returns, No sales, Staff discount - each
/// a bar per person (Voids and Returns with the look-into line drawn at £30.00 / £25.00), and a card on the right
/// for the person picked. The figures are <see cref="MainViewModel.ReportRows"/> as before; nothing is worked out
/// differently. Voids, Returns and No sales show the picked person's reasons from the same report's "Detailed by
/// Reason" output (saved page 21; Flooid has no list of each void with its time or item), falling back to their
/// totals when the reasons were not retrieved. The staff discount card lists the lines of the Discounts and Price
/// Overrides report the app already pulls.
/// </summary>
public partial class MainWindow
{
    private enum ReportTab { Voids, Refunds, NoSales, StaffDiscount }

    private ReportTab _reportTab = ReportTab.Voids;
    private string? _reportPicked;
    private bool _reportDrawQueued;

    private static readonly Brush ReportRed = new SolidColorBrush(Color.FromRgb(0xC5, 0x3D, 0x46));
    private static readonly Brush ReportAmber = new SolidColorBrush(Color.FromRgb(0xB2, 0x6A, 0x00));
    private static readonly Brush ReportBar = new SolidColorBrush(Color.FromRgb(0x5B, 0x9B, 0xE6));
    private static readonly Brush ReportTrack = new SolidColorBrush(Color.FromRgb(0xF4, 0xF7, 0xFB));
    private static readonly Brush ReportPickedRow = new SolidColorBrush(Color.FromRgb(0xEE, 0xF3, 0xFA));
    private static readonly Brush ReportNavy = new SolidColorBrush(Color.FromRgb(0x00, 0x4E, 0xA1));
    private static readonly Brush ReportInk = new SolidColorBrush(Color.FromRgb(0x18, 0x31, 0x53));
    private static readonly Brush ReportMuted = new SolidColorBrush(Color.FromRgb(0x66, 0x78, 0x91));
    private static readonly Brush ReportRule = new SolidColorBrush(Color.FromRgb(0xEE, 0xF2, 0xF7));
    private static readonly Brush ReportNoteBack = new SolidColorBrush(Color.FromRgb(0xFF, 0xF8, 0xE6));
    private static readonly Brush ReportNoteInk = new SolidColorBrush(Color.FromRgb(0x8A, 0x5A, 0x00));
    private static readonly Brush ReportGoodBack = new SolidColorBrush(Color.FromRgb(0xF1, 0xFA, 0xF4));
    private static readonly Brush ReportGoodInk = new SolidColorBrush(Color.FromRgb(0x1D, 0x6B, 0x3A));

    private void ReportTab_Click(object sender, RoutedEventArgs e)
    {
        _reportTab = sender == ReportRefundsTabButton ? ReportTab.Refunds
                   : sender == ReportNoSalesTabButton ? ReportTab.NoSales
                   : sender == ReportStaffTabButton ? ReportTab.StaffDiscount
                   : ReportTab.Voids;
        _reportPicked = null;
        DrawReports();
    }

    /// <summary>Redraws once the view model has finished changing the rows (it clears and refills them).</summary>
    private void QueueReportDraw()
    {
        if (_reportDrawQueued) return;
        _reportDrawQueued = true;
        Dispatcher.BeginInvoke(new Action(() => { _reportDrawQueued = false; DrawReports(); }),
            System.Windows.Threading.DispatcherPriority.Background);
    }

    private void ReportRows_CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => QueueReportDraw();

    private void DrawReports()
    {
        if (DataContext is not MainViewModel vm || ReportBars is null) return;
        ReportVoidsTabButton.Tag = _reportTab == ReportTab.Voids ? "Active" : null;
        ReportRefundsTabButton.Tag = _reportTab == ReportTab.Refunds ? "Active" : null;
        ReportNoSalesTabButton.Tag = _reportTab == ReportTab.NoSales ? "Active" : null;
        ReportStaffTabButton.Tag = _reportTab == ReportTab.StaffDiscount ? "Active" : null;

        var rows = vm.ReportRows.ToList();
        var voidsFlagged = rows.Count(r => r.VoidsFlagged);
        var refundsFlagged = rows.Count(r => r.RefundsFlagged);
        ReportVoidsSub.Text = ReportPlural(vm.ReportVoidsQuantity, "item") + (voidsFlagged > 0 ? $" · {voidsFlagged} to look into" : string.Empty);
        ReportVoidsSub.Foreground = voidsFlagged > 0 ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD2, 0x7A)) : new SolidColorBrush(Color.FromRgb(0xD6, 0xE4, 0xF5));
        ReportRefundsSub.Text = ReportPlural(vm.ReportRefundsQuantity, "refund") + (refundsFlagged > 0 ? $" · {refundsFlagged} to look into" : string.Empty);
        ReportRefundsSub.Foreground = refundsFlagged > 0 ? new SolidColorBrush(Color.FromRgb(0xFF, 0xD2, 0x7A)) : new SolidColorBrush(Color.FromRgb(0xD6, 0xE4, 0xF5));

        ReportEmptyState.Visibility = vm.HasReportData ? Visibility.Collapsed : Visibility.Visible;
        ReportBars.Children.Clear();
        ReportDetail.Children.Clear();
        if (!vm.HasReportData)
        {
            ReportDetailTitle.Text = string.Empty;
            ReportBarsNote.Text = string.Empty;
            return;
        }

        (string Title, string Note, decimal? Limit) tab = _reportTab switch
        {
            ReportTab.Refunds => ("Returns by person", "refunds given at the till", MainViewModel.RefundsFlagValue),
            ReportTab.NoSales => ("No sales by person", "drawer opened without a sale", null),
            ReportTab.StaffDiscount => ("Staff discount by person", "staff discount from the Discounts report", null),
            _ => ("Voids by person", "transaction and line voids", MainViewModel.VoidsFlagValue),
        };
        ReportBarsTitle.Text = tab.Title;
        ReportTabNote.Text = tab.Note;
        ReportBarsNote.Text = tab.Limit is decimal limit ? $"- - -  £{limit:N2}: over this is flagged to look into" : string.Empty;

        var staffRetrieved = rows.Any(r => r.StaffDiscountValue is not null);
        if (_reportTab == ReportTab.StaffDiscount && !staffRetrieved)
        {
            ReportBars.Children.Add(NoteBox("Staff discounts weren't retrieved for this day. Press Generate reports to try again.", false));
            ReportDetailTitle.Text = string.Empty;
            return;
        }

        var sorted = rows.OrderByDescending(ReportValue).ThenBy(r => r.Name, StringComparer.OrdinalIgnoreCase).ToList();
        var top = sorted.Count == 0 ? 0m : sorted.Max(ReportValue);
        var scale = Math.Max(top * 1.1m, (tab.Limit ?? 0m) * 1.6m);
        if (scale <= 0m) scale = 1m;
        if (_reportPicked is null || sorted.All(r => r.Name != _reportPicked))
            _reportPicked = sorted.FirstOrDefault()?.Name;

        foreach (var row in sorted)
            ReportBars.Children.Add(BarRow(row, ReportValue(row), scale, tab.Limit));

        var picked = sorted.FirstOrDefault(r => r.Name == _reportPicked);
        if (picked is not null) DrawReportDetail(vm, picked, sorted);
    }

    private decimal ReportValue(ReportPersonRow row) => _reportTab switch
    {
        ReportTab.Refunds => row.RefundsValue,
        ReportTab.NoSales => row.NoSales,
        ReportTab.StaffDiscount => row.StaffDiscountValue ?? 0m,
        _ => row.VoidsValue,
    };

    private bool ReportFlagged(ReportPersonRow row) => _reportTab switch
    {
        ReportTab.Voids => row.VoidsFlagged,
        ReportTab.Refunds => row.RefundsFlagged,
        _ => false,
    };

    private string ReportValueText(ReportPersonRow row) => _reportTab == ReportTab.NoSales ? row.NoSales.ToString() : $"£{ReportValue(row):N2}";

    private string ReportQuantityText(ReportPersonRow row) => _reportTab switch
    {
        ReportTab.Voids => ReportPlural(row.VoidsQuantity, "item"),
        ReportTab.Refunds => ReportPlural(row.RefundsQuantity, "refund"),
        _ => string.Empty,
    };

    private static string ReportPlural(int count, string word) => count == 1 ? $"1 {word}" : $"{count} {word}s";

    private FrameworkElement BarRow(ReportPersonRow row, decimal value, decimal scale, decimal? limit)
    {
        var flagged = ReportFlagged(row);
        var grid = new Grid { Height = 48 };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(40) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(84) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(70) });

        grid.Children.Add(InitialsCircle(row.Initials, flagged ? ReportRed : ReportNavy, 32));
        var name = new TextBlock
        {
            Text = row.Name, FontFamily = new FontFamily("Arial"), FontSize = 12.5, FontWeight = FontWeights.Bold,
            Foreground = ReportInk, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(2, 0, 8, 0),
        };
        Grid.SetColumn(name, 1);
        grid.Children.Add(name);

        // The bar: a track with the filled part as a star column, so it needs no measuring.
        var share = (double)Math.Clamp(value / scale, 0m, 1m);
        var bar = new Grid { Height = 24, VerticalAlignment = VerticalAlignment.Center };
        bar.Children.Add(new Border { Background = ReportTrack, CornerRadius = new CornerRadius(12) });
        var fill = new Grid();
        fill.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(share, 0.015), GridUnitType.Star) });
        fill.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1 - share, 0.0001), GridUnitType.Star) });
        fill.Children.Add(new Border { Background = flagged ? ReportRed : ReportBar, CornerRadius = new CornerRadius(12) });
        bar.Children.Add(fill);
        if (limit is decimal at)
        {
            var mark = (double)Math.Clamp(at / scale, 0m, 1m);
            var lineGrid = new Grid { Margin = new Thickness(0, -6, 0, -6) };
            lineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(mark, GridUnitType.Star) });
            lineGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(Math.Max(1 - mark, 0.0001), GridUnitType.Star) });
            var line = new Line
            {
                X1 = 0, Y1 = 0, X2 = 0, Y2 = 36, Stroke = ReportRed, StrokeThickness = 2,
                StrokeDashArray = new DoubleCollection { 2, 2 }, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(-1, 0, 0, 0),
            };
            Grid.SetColumn(line, 1);
            lineGrid.Children.Add(line);
            bar.Children.Add(lineGrid);
        }
        Grid.SetColumn(bar, 2);
        grid.Children.Add(bar);

        var amount = new TextBlock
        {
            Text = ReportValueText(row), FontFamily = new FontFamily("Arial"), FontSize = 14, FontWeight = FontWeights.Bold,
            Foreground = flagged ? ReportRed : ReportInk, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
        };
        Grid.SetColumn(amount, 3);
        grid.Children.Add(amount);
        var qty = new TextBlock
        {
            Text = ReportQuantityText(row), FontFamily = new FontFamily("Arial"), FontSize = 11, Foreground = ReportMuted,
            VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0),
        };
        Grid.SetColumn(qty, 4);
        grid.Children.Add(qty);

        var holder = new Border
        {
            Child = grid, CornerRadius = new CornerRadius(12), Padding = new Thickness(8, 0, 8, 0), Margin = new Thickness(-8, 0, -8, 2),
            Background = row.Name == _reportPicked ? ReportPickedRow : Brushes.Transparent, Cursor = Cursors.Hand,
            ToolTip = $"Show {row.Name}",
        };
        holder.MouseLeftButtonUp += (_, _) => { _reportPicked = row.Name; DrawReports(); };
        return holder;
    }

    private static FrameworkElement InitialsCircle(string initials, Brush colour, double size)
    {
        var g = new Grid { Width = size, Height = size, HorizontalAlignment = HorizontalAlignment.Left, VerticalAlignment = VerticalAlignment.Center };
        g.Children.Add(new Ellipse { Fill = colour });
        g.Children.Add(new TextBlock
        {
            Text = initials, Foreground = Brushes.White, FontFamily = new FontFamily("Arial"), FontSize = size * 0.38, FontWeight = FontWeights.Bold,
            HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center,
        });
        return g;
    }

    private static Border NoteBox(string text, bool good) => new()
    {
        Background = good ? ReportGoodBack : ReportNoteBack, CornerRadius = new CornerRadius(10), Padding = new Thickness(9, 7, 9, 7), Margin = new Thickness(0, 10, 0, 0),
        Child = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontFamily = new FontFamily("Arial"), FontSize = 10.5, Foreground = good ? ReportGoodInk : ReportNoteInk },
    };

    private static FrameworkElement DetailLine(string left, string? sub, string right, Brush? rightBrush = null, string? struck = null, bool first = false, string? count = null)
    {
        var g = new Grid { MinHeight = 34, Margin = new Thickness(0, 0, 0, 0) };
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        var text = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 4, 8, 4) };
        text.Children.Add(new TextBlock { Text = left, FontFamily = new FontFamily("Arial"), FontSize = 11.5, Foreground = ReportInk, TextTrimming = TextTrimming.CharacterEllipsis });
        if (!string.IsNullOrEmpty(sub))
            text.Children.Add(new TextBlock { Text = sub, FontFamily = new FontFamily("Arial"), FontSize = 10, Foreground = ReportMuted, TextTrimming = TextTrimming.CharacterEllipsis });
        g.Children.Add(text);
        if (struck is not null)
        {
            var s = new TextBlock { Text = struck, FontFamily = new FontFamily("Arial"), FontSize = 11, Foreground = ReportMuted, TextDecorations = TextDecorations.Strikethrough, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
            Grid.SetColumn(s, 1);
            g.Children.Add(s);
        }
        else if (count is not null)
        {
            var c = new TextBlock { Text = count, FontFamily = new FontFamily("Arial"), FontSize = 11, Foreground = ReportMuted, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 12, 0) };
            Grid.SetColumn(c, 1);
            g.Children.Add(c);
        }
        var r = new TextBlock { Text = right, FontFamily = new FontFamily("Arial"), FontSize = 12.5, FontWeight = FontWeights.Bold, Foreground = rightBrush ?? ReportInk, VerticalAlignment = VerticalAlignment.Center };
        Grid.SetColumn(r, 2);
        g.Children.Add(r);
        return new Border { Child = g, BorderBrush = ReportRule, BorderThickness = new Thickness(0, first ? 0 : 1, 0, 0) };
    }

    private void DrawReportDetail(MainViewModel vm, ReportPersonRow picked, List<ReportPersonRow> everyone)
    {
        switch (_reportTab)
        {
            case ReportTab.Voids:
            case ReportTab.Refunds:
            {
                var voids = _reportTab == ReportTab.Voids;
                var reasons = vm.ReasonsFor(picked.OperatorId);
                if (reasons is not null)
                {
                    // R4 (owner, 5 Dec 2026, REPORTS3.png): why - from Flooid's "Detailed by Reason".
                    ReportDetailTitle.Text = voids ? $"{picked.Name} · why voided" : $"{picked.Name} · why refunded";
                    var mine = reasons.Where(r => voids ? r.IsVoid : r.IsRefund)
                        .OrderByDescending(r => voids ? r.VoidsValue : r.RefundsValue).ToList();
                    if (mine.Count == 0)
                    {
                        ReportDetail.Children.Add(new TextBlock
                        {
                            Text = voids ? "No voids." : "No refunds.", FontFamily = new FontFamily("Arial"), FontSize = 12,
                            Foreground = ReportMuted, Margin = new Thickness(0, 6, 0, 0),
                        });
                        break;
                    }
                    var firstReason = true;
                    foreach (var r in mine)
                    {
                        ReportDetail.Children.Add(DetailLine(r.Reason.Length == 0 ? r.Type : r.Reason, r.Reason.Length == 0 ? null : r.Type,
                            $"£{(voids ? r.VoidsValue : r.RefundsValue):N2}", first: firstReason,
                            count: (voids ? r.VoidsQuantity : r.RefundsQuantity).ToString()));
                        firstReason = false;
                    }
                    ReportDetail.Children.Add(DetailLine($"{picked.Name} total", null,
                        $"£{(voids ? picked.VoidsValue : picked.RefundsValue):N2}", (voids ? picked.VoidsFlagged : picked.RefundsFlagged) ? ReportRed : ReportNavy,
                        count: (voids ? picked.VoidsQuantity : picked.RefundsQuantity).ToString()));
                    break;
                }
                ReportDetailTitle.Text = voids ? $"{picked.Name} · voids" : $"{picked.Name} · returns";
                var value = voids ? picked.VoidsValue : picked.RefundsValue;
                var flagged = voids ? picked.VoidsFlagged : picked.RefundsFlagged;
                ReportDetail.Children.Add(DetailLine(voids ? "Voided" : "Refunded", voids ? ReportPlural(picked.VoidsQuantity, "item") : ReportPlural(picked.RefundsQuantity, "refund"),
                    $"£{value:N2}", flagged ? ReportRed : null, first: true));
                var limit = voids ? MainViewModel.VoidsFlagValue : MainViewModel.RefundsFlagValue;
                ReportDetail.Children.Add(DetailLine(flagged ? "Over the look-into line" : "Under the look-into line", null, $"£{limit:N2}", flagged ? ReportRed : ReportMuted));
                var team = voids ? vm.ReportVoidsValue : vm.ReportRefundsValue;
                ReportDetail.Children.Add(DetailLine("Everyone", null, $"£{team:N2}"));
                ReportDetail.Children.Add(NoteBox("The reasons weren't retrieved from Flooid this time. Press Generate reports to try again.", false));
                break;
            }
            case ReportTab.NoSales:
            {
                var reasons = vm.ReasonsFor(picked.OperatorId);
                if (reasons is not null)
                {
                    ReportDetailTitle.Text = $"{picked.Name} · why the drawer opened";
                    var mine = reasons.Where(r => r.IsNoSale).OrderByDescending(r => r.NoSales).ToList();
                    if (mine.Count == 0)
                    {
                        ReportDetail.Children.Add(new TextBlock
                        {
                            Text = "No no-sales.", FontFamily = new FontFamily("Arial"), FontSize = 12, Foreground = ReportMuted, Margin = new Thickness(0, 6, 0, 0),
                        });
                        break;
                    }
                    var firstReason = true;
                    foreach (var r in mine)
                    {
                        ReportDetail.Children.Add(DetailLine(r.Reason.Length == 0 ? r.Type : r.Reason, r.Reason.Length == 0 ? null : r.Type,
                            r.NoSales.ToString(), first: firstReason));
                        firstReason = false;
                    }
                    break;
                }
                ReportDetailTitle.Text = "Compared with the team";
                var average = everyone.Count == 0 ? 0m : (decimal)everyone.Sum(r => r.NoSales) / everyone.Count;
                var first = true;
                foreach (var row in everyone)
                {
                    var high = average > 0 && row.NoSales > average * 2;
                    ReportDetail.Children.Add(DetailLine(row.Name, high ? "more than double the team" : null, row.NoSales.ToString(),
                        high ? ReportAmber : null, first: first));
                    first = false;
                }
                ReportDetail.Children.Add(new TextBlock
                {
                    Text = $"Team average {average:0.#} each. More than double is marked.", TextWrapping = TextWrapping.Wrap,
                    FontFamily = new FontFamily("Arial"), FontSize = 10.5, Foreground = ReportMuted, Margin = new Thickness(0, 8, 0, 0),
                });
                break;
            }
            case ReportTab.StaffDiscount:
            {
                ReportDetailTitle.Text = $"{picked.Name} · discounted";
                var lines = vm.StaffDiscountLinesFor(picked.OperatorId);
                if (lines is null || lines.Count == 0)
                {
                    ReportDetail.Children.Add(new TextBlock
                    {
                        Text = lines is null ? "Staff discounts weren't retrieved." : "No staff discount.", FontFamily = new FontFamily("Arial"),
                        FontSize = 12, Foreground = ReportMuted, Margin = new Thickness(0, 6, 0, 0),
                    });
                    break;
                }
                var first = true;
                foreach (var line in lines)
                {
                    ReportDetail.Children.Add(DetailLine(line.Description, $"{line.Reason} · {line.Quantity:0.##} {(line.Quantity == 1m ? "item" : "items")}", $"−£{line.DiscountValue:N2}",
                        struck: $"£{line.SellingPrice:N2}", first: first));
                    first = false;
                }
                ReportDetail.Children.Add(DetailLine($"{picked.Name} total", null, $"−£{lines.Sum(l => l.DiscountValue):N2}", ReportNavy));
                break;
            }
        }
    }
}
