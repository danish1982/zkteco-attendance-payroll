using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Reports;

namespace ZkAttendance.Core.Tests.Reports;

public class AttendanceDetailGeneratorTests
{
    [Fact]
    public void Generate_WritesAValidNonEmptyPdfFile()
    {
        var employee = new Employee { Id = 1, Name = "Faizan", BaseMonthlySalary = 30000m };
        var days = new List<AttendanceDayDetail>
        {
            new(new DateOnly(2026, 1, 1), false, true, new DateTimeOffset(2026, 1, 1, 10, 0, 0, TimeSpan.Zero), new DateTimeOffset(2026, 1, 1, 20, 0, 0, TimeSpan.Zero), 2, 600, true, 100m),
            new(new DateOnly(2026, 1, 2), false, false, null, null, 0, 0, false, 0m),
            new(new DateOnly(2026, 1, 3), true, false, null, null, 0, 0, false, 0m),
        };

        var filePath = Path.Combine(Path.GetTempPath(), $"attendance-detail-test-{Guid.NewGuid():N}.pdf");
        try
        {
            AttendanceDetailGenerator.Generate(filePath, employee, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 3), days);

            Assert.True(File.Exists(filePath));
            var bytes = File.ReadAllBytes(filePath);
            Assert.NotEmpty(bytes);
            Assert.Equal("%PDF", System.Text.Encoding.ASCII.GetString(bytes, 0, 4));
        }
        finally
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
    }
}
