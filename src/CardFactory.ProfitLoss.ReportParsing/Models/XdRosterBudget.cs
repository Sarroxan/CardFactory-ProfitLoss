using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace CardFactory.ProfitLoss.ReportParsing.Models;

/// <summary>
/// Reads XD Roster's Labour Cost &amp; Budget answers (PeopleHub, owner 3 Dec 2026, concepts X1 + S1):
/// the Budget Sales figure the owner types as the Sales target. Shapes taken from XD Roster's own
/// page script (peoplehub-pages/README.md in the Project):
/// <list type="bullet">
/// <item>/roster/agentic/settings → { "teamArea": "5C3F2", … }</item>
/// <item>/roster/labourdash/template?teamarea= → { "gridCode": "…", "columns": [ { "gridRefCode",
/// "gridDisplayName" or "gridRefCodeDesc", "hideInd", "gridPosition", … } ] }</item>
/// <item>/roster/labourdash/data?teamarea=&amp;startdate=yyyyMMdd&amp;enddate=yyyyMMdd&amp;gridcode= →
/// { "periodTotals": [ { "refCode", "total" } ], "weeklyData": [ { "refCode", "total", … } ], … }</item>
/// </list>
/// The page strips trailing commas before parsing, so this does too. Only reads; nothing is sent.
/// </summary>
public static class XdRosterBudget
{
    /// <summary>The date format XD Roster's server takes: 20261203.</summary>
    public static string ServerDate(DateTime date) => date.ToString("yyyyMMdd", CultureInfo.InvariantCulture);

    public static string? TeamArea(string settingsJson)
    {
        using var doc = Parse(settingsJson);
        return Text(doc.RootElement, "teamArea");
    }

    /// <summary>The template's grid code and the Budget Sales column's reference code.</summary>
    public static (string? GridCode, string? BudgetSalesRefCode) Template(string templateJson)
    {
        using var doc = Parse(templateJson);
        var root = doc.RootElement;
        var gridCode = Text(root, "gridCode");
        string? refCode = null;
        if (root.ValueKind == JsonValueKind.Object && root.TryGetProperty("columns", out var columns) && columns.ValueKind == JsonValueKind.Array)
        {
            foreach (var column in columns.EnumerateArray())
            {
                var label = Text(column, "gridDisplayName");
                if (string.IsNullOrWhiteSpace(label)) label = Text(column, "gridRefCodeDesc");
                if (IsBudgetSales(label))
                {
                    refCode = Text(column, "gridRefCode");
                    break;
                }
            }
        }
        return (gridCode, refCode);
    }

    /// <summary>"Budget Sales  (£)" (the page has two spaces), any case.</summary>
    public static bool IsBudgetSales(string? label) =>
        label is not null && Regex.Replace(label, @"\s+", " ").Trim().StartsWith("Budget Sales", StringComparison.OrdinalIgnoreCase);

    /// <summary>The period's Budget Sales: the period total if given, otherwise the weeks added up
    /// (as the page does). Null when the answer has no such figure.</summary>
    public static decimal? BudgetSales(string dataJson, string refCode)
    {
        using var doc = Parse(dataJson);
        var root = doc.RootElement;
        if (root.ValueKind != JsonValueKind.Object) return null;

        if (root.TryGetProperty("periodTotals", out var totals) && totals.ValueKind == JsonValueKind.Array)
            foreach (var row in totals.EnumerateArray())
                if (string.Equals(Text(row, "refCode"), refCode, StringComparison.OrdinalIgnoreCase) && Number(row, "total") is { } total)
                    return total;

        if (root.TryGetProperty("weeklyData", out var weeks) && weeks.ValueKind == JsonValueKind.Array)
        {
            decimal? sum = null;
            foreach (var row in weeks.EnumerateArray())
                if (string.Equals(Text(row, "refCode"), refCode, StringComparison.OrdinalIgnoreCase) && Number(row, "total") is { } total)
                    sum = (sum ?? 0m) + total;
            return sum;
        }
        return null;
    }

    private static JsonDocument Parse(string json) =>
        JsonDocument.Parse(Regex.Replace(json ?? string.Empty, @",\s*([}\]])", "$1"));

    private static string? Text(JsonElement element, string name) =>
        element.ValueKind == JsonValueKind.Object && element.TryGetProperty(name, out var value)
            ? value.ValueKind switch
            {
                JsonValueKind.String => value.GetString(),
                JsonValueKind.Number => value.GetRawText(),
                _ => null,
            }
            : null;

    private static decimal? Number(JsonElement element, string name)
    {
        if (element.ValueKind != JsonValueKind.Object || !element.TryGetProperty(name, out var value)) return null;
        if (value.ValueKind == JsonValueKind.Number && value.TryGetDecimal(out var number)) return number;
        if (value.ValueKind == JsonValueKind.String &&
            decimal.TryParse(value.GetString()?.Replace(",", "").Replace("£", ""), NumberStyles.Number, CultureInfo.InvariantCulture, out var parsed))
            return parsed;
        return null;
    }
}
