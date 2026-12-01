using QuestPDF.Fluent;
using QuestPDF.Infrastructure;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Reports;

public static class AttendanceDetailGenerator
{
    static AttendanceDetailGenerator()
    {
        QuestPDF.Settings.License = LicenseType.Community;
    }

    public static void Generate(string filePath, Employee employee, DateOnly periodStart, DateOnly periodEnd, IReadOnlyList<AttendanceDayDetail> days)
    {
        var document = new AttendanceDetailDocument(employee, periodStart, periodEnd, days);
        document.GeneratePdf(filePath);
    }
}
