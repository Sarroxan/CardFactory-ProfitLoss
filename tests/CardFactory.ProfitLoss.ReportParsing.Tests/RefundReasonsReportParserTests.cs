using Xunit;
using CardFactory.ProfitLoss.ReportParsing.Exceptions;
using CardFactory.ProfitLoss.ReportParsing.Parsers;

namespace CardFactory.ProfitLoss.ReportParsing.Tests;

public sealed class RefundReasonsReportParserTests
{
    private const string Fixture = "RefundsVoidsByReason_2026-12-05.html";

    [Fact]
    public void Parse_GenuineReport_ReadsEachPersonsReasons()
    {
        var lines = new RefundReasonsReportParser().Parse(TestFixtureLoader.Read(Fixture));

        Assert.Equal(2, lines.Count);

        var noSale = Assert.Single(lines, l => l.OperatorId == "20000001");
        Assert.Equal("Bailey Rowe", noSale.Name);
        Assert.Equal("No Sale", noSale.Type);
        Assert.Equal("Change Required", noSale.Reason);
        Assert.Equal(3, noSale.NoSales);
        Assert.True(noSale.IsNoSale);
        Assert.False(noSale.IsVoid);
        Assert.False(noSale.IsRefund);

        var voidLine = Assert.Single(lines, l => l.OperatorId == "20000002");
        Assert.Equal("Dana Miller", voidLine.Name);
        Assert.Equal("Void Line", voidLine.Type);
        Assert.Equal("Operator error", voidLine.Reason);
        Assert.Equal(1, voidLine.VoidsQuantity);
        Assert.Equal(1.25m, voidLine.VoidsValue);
        Assert.True(voidLine.IsVoid);
        Assert.Equal(0, voidLine.NoSales);
    }

    [Fact]
    public void Parse_RefundsAndTransactionVoids_AreReadFromTheirColumns()
    {
        // Constructed in the genuine layout (page 21): figure columns 2-3 transaction voids, 11-12 receipted
        // refunds, 13-14 keyed refunds. Types not yet seen on a real save.
        static string Row(string type, string reason, params (int Column, string Value)[] figures)
        {
            var cells = Enumerable.Repeat(string.Empty, 17).ToArray();
            foreach (var (column, value) in figures) cells[column] = value;
            return "<tr><td>" + type + "</td><td>" + reason + "</td>" + string.Concat(cells.Select(c => "<td>" + c + "</td>")) + "</tr>";
        }
        var html = "<html><body><h1>Refunds, Voids &amp; No Sales - By Operator - Detailed by Reason</h1><table id=\"displayTable\">"
            + "<tr><td colspan=\"3\">Operator - 20000003 Sam Parker:</td><td colspan=\"18\"></td></tr>"
            + Row("Receipted Refund", "Faulty", (11, "1"), (12, "18.00"))
            + Row("Keyed Refund", "Unwanted gift", (13, "2"), (14, "13.50"))
            + Row("Void Transaction", "Customer changed mind", (2, "1"), (3, "1,034.20"))
            + "<tr><td></td><td>Grand Totals:</td>" + string.Concat(Enumerable.Repeat("<td>0</td>", 17)) + "</tr>"
            + "</table></body></html>";

        var lines = new RefundReasonsReportParser().Parse(html);

        Assert.Equal(3, lines.Count);
        Assert.All(lines, l => Assert.Equal("20000003", l.OperatorId));
        var receipted = Assert.Single(lines, l => l.Type == "Receipted Refund");
        Assert.Equal((1, 18.00m), (receipted.RefundsQuantity, receipted.RefundsValue));
        var keyed = Assert.Single(lines, l => l.Type == "Keyed Refund");
        Assert.Equal((2, 13.50m), (keyed.RefundsQuantity, keyed.RefundsValue));
        var txn = Assert.Single(lines, l => l.Type == "Void Transaction");
        Assert.Equal((1, 1034.20m), (txn.VoidsQuantity, txn.VoidsValue));
        Assert.False(txn.IsRefund);
    }

    [Fact]
    public void Parse_SummaryReport_IsRejected()
    {
        var summary = TestFixtureLoader.Read("RefundsVoidsByOperator_2026-08-20.html");
        Assert.Throws<ReportParseException>(() => new RefundReasonsReportParser().Parse(summary));
    }

    [Fact]
    public void Parse_CutOffReport_IsRejected()
    {
        var html = TestFixtureLoader.Read(Fixture);
        var cut = html[..html.IndexOf("Grand Totals:", StringComparison.Ordinal)];
        Assert.Throws<ReportParseException>(() => new RefundReasonsReportParser().Parse(cut));
    }
}
