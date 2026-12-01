using QuestPDF.Fluent;
using QuestPDF.Helpers;
using QuestPDF.Infrastructure;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Reports;

/// <summary>A printable day-by-day attendance breakdown for one employee
/// and period - for when an employee asks exactly how their salary
/// (PaySlipDocument) was worked out.</summary>
public sealed class AttendanceDetailDocument(Employee employee, DateOnly periodStart, DateOnly periodEnd, IReadOnlyList<AttendanceDayDetail> days) : IDocument
{
    public DocumentMetadata GetMetadata() => DocumentMetadata.Default;

    public void Compose(IDocumentContainer container)
    {
        container.Page(page =>
        {
            page.Margin(24);
            page.Size(PageSizes.A4);
            page.DefaultTextStyle(x => x.FontSize(9));

            page.Header().Column(column =>
            {
                column.Item().Text("Attendance Detail").FontSize(16).Bold();
                column.Item().Text($"Employee: {employee.Name}");
                column.Item().Text($"Period: {periodStart:yyyy-MM-dd} to {periodEnd:yyyy-MM-dd}");
            });

            page.Content().PaddingTop(8).Table(table =>
            {
                table.ColumnsDefinition(columns =>
                {
                    columns.ConstantColumn(70);
                    columns.ConstantColumn(55);
                    columns.ConstantColumn(60);
                    columns.ConstantColumn(60);
                    columns.ConstantColumn(60);
                    columns.ConstantColumn(60);
                    columns.ConstantColumn(60);
                    columns.ConstantColumn(60);
                });

                table.Header(header =>
                {
                    foreach (var title in new[] { "Date", "Status", "First Punch", "Last Punch", "Punches", "Worked Min", "Punctual", "Allowances" })
                    {
                        header.Cell().Text(title).Bold();
                    }
                });

                foreach (var day in days)
                {
                    var status = day.IsHoliday ? "Holiday" : day.IsPresent ? "Present" : "Absent";
                    table.Cell().Text(day.Date.ToString("yyyy-MM-dd"));
                    table.Cell().Text(status);
                    table.Cell().Text(day.FirstPunch?.ToString("HH:mm") ?? "-");
                    table.Cell().Text(day.LastPunch?.ToString("HH:mm") ?? "-");
                    table.Cell().Text(day.PunchCount.ToString());
                    table.Cell().Text(day.WorkedMinutes.ToString());
                    table.Cell().Text(day.EarnedPunctualityBonus ? "Yes" : "No");
                    table.Cell().Text($"Rs {day.AllowancesEarned:N2}");
                }
            });

            page.Footer().AlignCenter().Text(x =>
            {
                x.Span("Generated ").FontSize(8);
                x.Span(DateTime.Now.ToString("yyyy-MM-dd HH:mm")).FontSize(8);
            });
        });
    }
}
