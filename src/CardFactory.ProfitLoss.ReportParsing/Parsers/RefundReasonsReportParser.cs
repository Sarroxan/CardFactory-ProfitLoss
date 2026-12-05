using System.Text.RegularExpressions;
using AngleSharp.Dom;
using AngleSharp.Html.Parser;
using CardFactory.ProfitLoss.ReportParsing.Exceptions;
using CardFactory.ProfitLoss.ReportParsing.Internal;
using CardFactory.ProfitLoss.ReportParsing.Models;

namespace CardFactory.ProfitLoss.ReportParsing.Parsers;

/// <summary>
/// Parser for "Refunds, Voids &amp; No Sales - By Operator - Detailed by Reason" (saved page 21,
/// 5 Dec 2026). In <c>table#displayTable</c> each person starts with a row
/// "Operator - &lt;id&gt; &lt;name&gt;:", then one row per Type + Reason with the Summary's 17 figure
/// columns (blank where nothing), then "Totals:"; the report ends with "Grand Totals:".
/// Figure columns after Type and Reason: 0 Total Sales Value, 1 Total No. Sales Txn,
/// 2-5 Transaction Voids (Qty, Value, Qty %, Value %), 6 Total No. Sales Line, 7-10 Line Voids,
/// 11-12 Receipted Refunds (Qty, Value), 13-14 Keyed Refunds, 15 Total Refunds, 16 No Sales.
/// </summary>
public sealed partial class RefundReasonsReportParser
{
    public const string ExpectedTitle = "Refunds, Voids & No Sales - By Operator - Detailed by Reason";
    private const int FigureColumns = 17;

    [GeneratedRegex(@"^Operator\s*-\s*(\S+)\s+(.*?)\s*:?\s*$", RegexOptions.IgnoreCase)]
    private static partial Regex OperatorHeading();

    public IReadOnlyList<ActivityReasonRecord> Parse(string html)
    {
        if (string.IsNullOrWhiteSpace(html))
            throw new ReportParseException("Refunds by reason report HTML is empty.");

        var document = new HtmlParser().ParseDocument(html);
        var heading = ReportText.NormalizeWhitespace(document.QuerySelector("h1")?.TextContent);
        if (!heading.Contains("Detailed by Reason", StringComparison.OrdinalIgnoreCase))
            throw new ReportParseException($"Expected report '{ExpectedTitle}' but found '{(heading.Length == 0 ? "no report title" : heading)}'.");

        var table = document.QuerySelector("table#displayTable")
            ?? throw new ReportParseException($"{ExpectedTitle}: report data table 'displayTable' was not found.");

        var lines = new List<ActivityReasonRecord>();
        string? operatorId = null;
        var name = string.Empty;
        var sawGrandTotals = false;

        foreach (var row in table.QuerySelectorAll("tr"))
        {
            var cells = row.Children.Where(c => c.LocalName is "td" or "th").ToList();
            if (cells.Count == 0) continue;
            var first = ReportText.NormalizeWhitespace(cells[0].TextContent);

            var match = OperatorHeading().Match(first);
            if (match.Success && first.StartsWith("Operator", StringComparison.OrdinalIgnoreCase) && first.Contains('-'))
            {
                operatorId = match.Groups[1].Value;
                name = ReportText.NormalizeWhitespace(match.Groups[2].Value);
                continue;
            }

            if (cells.Count < 2 + FigureColumns) continue;   // header rows and spacers
            var second = ReportText.NormalizeWhitespace(cells[1].TextContent);
            if (second.StartsWith("Grand Totals", StringComparison.OrdinalIgnoreCase)) { sawGrandTotals = true; continue; }
            if (second.StartsWith("Totals", StringComparison.OrdinalIgnoreCase) || first.Equals("Type", StringComparison.OrdinalIgnoreCase)
                || first.Equals("Qty", StringComparison.OrdinalIgnoreCase)) continue;
            if (first.Length == 0) continue;
            if (operatorId is null)
                throw new ReportParseException($"{ExpectedTitle}: a reason row ('{first}') came before any 'Operator - ...' heading.");

            var figures = cells.Skip(2).Take(FigureColumns).Select(c => ReportText.NormalizeWhitespace(c.TextContent)).ToArray();
            int Int(int i) => figures[i].Length == 0 ? 0 : ReportText.ParseInt(figures[i], $"{first} / {second} column {i}");
            decimal Dec(int i) => figures[i].Length == 0 ? 0m : ReportText.ParseDecimal(figures[i], $"{first} / {second} column {i}");

            lines.Add(new ActivityReasonRecord(
                operatorId, name, first, second,
                Int(2) + Int(7), Dec(3) + Dec(8),
                Int(11) + Int(13), Dec(12) + Dec(14),
                Int(16)));
        }

        if (!sawGrandTotals)
            throw new ReportParseException($"{ExpectedTitle}: the Grand Totals row was not found (the report may be cut off).");
        return lines;
    }
}
