using CardFactory.ProfitLoss.ReportParsing.Models;
using Xunit;

namespace CardFactory.ProfitLoss.ReportParsing.Tests;

// Constructed answers in the shape XD Roster's own page script reads (peoplehub-pages/README.md).
// The figure is the one on the owner's saved page for 3 Dec 2026: Budget Sales £4,227.21.
public sealed class XdRosterBudgetTests
{
    private const string Template = """
        { "gridCode": "LABDASH1",
          "columns": [
            { "gridRefCode": "BUDHRS", "gridDisplayName": "Budget Hours", "gridPosition": 2, "hideInd": "N" },
            { "gridRefCode": "BUDSAL", "gridDisplayName": "Budget Sales  (£)", "gridPosition": 1, "hideInd": "N" },
          ] }
        """;

    [Fact]
    public void Template_FindsTheGridAndTheBudgetSalesColumn_TrailingCommasAllowed()
    {
        var (grid, budget) = XdRosterBudget.Template(Template);
        Assert.Equal("LABDASH1", grid);
        Assert.Equal("BUDSAL", budget);
    }

    [Fact]
    public void Template_UsesTheDescriptionWhenThereIsNoDisplayName()
    {
        var (_, budget) = XdRosterBudget.Template("""{ "gridCode": "G", "columns": [ { "gridRefCode": "X1", "gridRefCodeDesc": "BUDGET SALES" } ] }""");
        Assert.Equal("X1", budget);
    }

    [Fact]
    public void BudgetSales_TakesThePeriodTotal()
    {
        const string data = """
            { "periodTotals": [ { "refCode": "BUDHRS", "total": 29.25 }, { "refCode": "BUDSAL", "total": 4227.21 } ],
              "weeklyData": [ { "weekNumber": 49, "refCode": "BUDSAL", "total": 1.00 } ] }
            """;
        Assert.Equal(4227.21m, XdRosterBudget.BudgetSales(data, "BUDSAL"));
    }

    [Fact]
    public void BudgetSales_AddsTheWeeksWhenThereIsNoPeriodTotal()
    {
        const string data = """
            { "weeklyData": [ { "weekNumber": 48, "refCode": "BUDSAL", "total": 20000.50 },
                              { "weekNumber": 49, "refCode": "BUDSAL", "total": "4,227.21" },
                              { "weekNumber": 49, "refCode": "BUDHRS", "total": 29.25 } ] }
            """;
        Assert.Equal(24227.71m, XdRosterBudget.BudgetSales(data, "BUDSAL"));
    }

    [Fact]
    public void BudgetSales_NoneWhenMissing()
    {
        Assert.Null(XdRosterBudget.BudgetSales("""{ "periodTotals": [] }""", "BUDSAL"));
    }

    [Fact]
    public void TeamArea_AndServerDate()
    {
        Assert.Equal("5C3F2", XdRosterBudget.TeamArea("""{ "teamArea": "5C3F2", "other": 1 }"""));
        Assert.Equal("20261203", XdRosterBudget.ServerDate(new DateTime(2026, 12, 3)));
    }
}
