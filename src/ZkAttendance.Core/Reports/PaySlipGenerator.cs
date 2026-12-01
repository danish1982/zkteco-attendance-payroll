using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Reports;

public static class PaySlipGenerator
{
    static PaySlipGenerator()
    {
        // Community license: free for a business under $1M/year revenue -
        // comfortably covers a single stationery shop.
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static void Generate(string filePath, Employee employee, PayrollResult result, DateOnly periodStart, DateOnly periodEnd)
    {
        var document = new PaySlipDocument(employee, result, periodStart, periodEnd);
        document.GeneratePdf(filePath);
    }
}
