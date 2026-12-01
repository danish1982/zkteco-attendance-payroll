using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Reports;

/// <summary>One employee's pay slip for one period. Mirrors the Payroll
/// tab's own wording exactly (see PayrollView.axaml) so the printed slip
/// and the screen never disagree: the salary figure is the only amount
/// labeled as pay, and the allowances/punctuality bonus are clearly marked
/// as paid separately, not part of that salary.</summary>
public sealed class PaySlipDocument(Employee employee, PayrollResult result, DateOnly periodStart, DateOnly periodEnd) : IDocument
{
    public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Margin(36);
            page.Size(PageSizes.A5);
            page.DefaultTextStyle(x => x.FontSize(11));

            page.Header().Column(column =>
            {
                column.Item().Text("Pay Slip").FontSize(18).Bold();
                column.Item().Text($"Employee: {employee.Name}");
                column.Item().Text($"Period: {periodStart:yyyy-MM-dd} to {periodEnd:yyyy-MM-dd}");
            });

            page.Content().PaddingTop(12).Column(column =>
            {
                column.Spacing(4);

                column.Item().Text($"Base monthly salary: Rs {result.BaseMonthlySalary:N2}");
                column.Item().Text($"Holiday days in period: {result.HolidayDaysInPeriod}");
                column.Item().Text($"Holiday pay: Rs {result.HolidayPay:N2}");
                column.Item().Text($"Actual worked minutes: {result.ActualWorkedMinutes}");
                column.Item().Text($"Extra / short minutes: {result.ExtraOrShortMinutes}");

                column.Item().PaddingTop(8).Text($"Salary to be paid this period: Rs {result.FinalPay:N2}").Bold();
                column.Item().Text($"Advance taken this period: Rs {result.AdvancesTakenThisPeriod:N2}");
                column.Item().Text($"Net salary after advance: Rs {result.NetSalaryAfterAdvance:N2}").FontSize(14).Bold();
                column.Item().Text($"Outstanding advance balance from before this period (reference only, not deducted): Rs {result.AdvanceBalanceBeforePeriod:N2}");

                column.Item().PaddingTop(16).Text("Daily allowances & punctuality bonus (paid separately in cash - shown here for your records only)").Bold();
                column.Item().Text($"Days present: {result.DaysPresent}");
                column.Item().Text($"Lunch allowance: Rs {result.LunchAllowanceTotal:N2}");
                column.Item().Text($"Transport allowance: Rs {result.TransportAllowanceTotal:N2}");
                column.Item().Text($"Breakfast allowance: Rs {result.BreakfastAllowanceTotal:N2}");
                column.Item().Text($"Dinner allowance: Rs {result.DinnerAllowanceTotal:N2}");
                column.Item().Text($"Punctuality bonus days: {result.PunctualityBonusDays}");
                column.Item().Text($"Punctuality bonus: Rs {result.PunctualityBonusTotal:N2}");
                column.Item().Text($"Total allowances (not part of the salary above): Rs {result.TotalAllowances:N2}");
            });

            page.Footer().AlignCenter().Text(x =>
            {
                x.Span("Generated ").FontSize(8);
                x.Span(DateTime.Now.ToString("yyyy-MM-dd HH:mm")).FontSize(8);
            });
        });
    }
}
