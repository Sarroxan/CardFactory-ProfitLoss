namespace CardFactory.ProfitLoss.ReportParsing.Models;

/// <summary>
/// One person's reason line from "Refunds, Voids &amp; No Sales - By Operator - Detailed by Reason"
/// (saved page 21, 5 Dec 2026): the Type the till recorded ("No Sale", "Void Line", ...), the Reason
/// chosen ("Change Required", "Operator error", ...), and how many and how much, read from the same
/// columns as the Summary. Flooid gives no times or items in any of this report's outputs.
/// </summary>
public sealed record ActivityReasonRecord(
    string OperatorId,
    string Name,
    string Type,
    string Reason,
    int VoidsQuantity,
    decimal VoidsValue,
    int RefundsQuantity,
    decimal RefundsValue,
    int NoSales)
{
    public bool IsVoid => VoidsQuantity > 0 || VoidsValue != 0m;
    public bool IsRefund => RefundsQuantity > 0 || RefundsValue != 0m;
    public bool IsNoSale => NoSales > 0;
}
