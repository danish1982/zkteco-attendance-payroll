using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Reports;

namespace ZkAttendance.Core.Tests.Reports;

public class PaySlipGeneratorTests
{
    [Fact]
    public void Generate_WritesAValidNonEmptyPdfFile()
    {
        var employee = new Employee
        {
            Id = 1,
            Name = "Faizan",
            BaseMonthlySalary = 30000m,
            LunchAllowancePerDay = 100m,
        };

        var result = new PayrollResult(
            EmployeeId: employee.Id,
            EmployeeName: employee.Name,
            BaseMonthlySalary: employee.BaseMonthlySalary,
            SalaryDaysInPeriod: 30,
            HolidayDaysInPeriod: 1,
            StandardDayMinutes: 660,
            HolidayPay: 1000m,
            TotalSalary: 31000m,
            TotalEntitledMinutes: 19800,
            ActualWorkedMinutes: 19500,
            HolidayMinutes: 660,
            CreditedMinutes: 20160,
            ExtraOrShortMinutes: -300,
            PerMinuteRate: 1.5m,
            FinalPay: 29550m,
            DaysPresent: 28,
            LunchAllowanceTotal: 2800m,
            PunctualityBonusDays: 20,
            PunctualityBonusTotal: 2000m);

        var filePath = Path.Combine(Path.GetTempPath(), $"payslip-test-{Guid.NewGuid():N}.pdf");
        try
        {
            PaySlipGenerator.Generate(filePath, employee, result, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 30));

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
