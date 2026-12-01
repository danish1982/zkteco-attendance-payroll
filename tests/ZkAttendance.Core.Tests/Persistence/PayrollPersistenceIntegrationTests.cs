using Microsoft.Data.Sqlite;
using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.Core.Tests.Persistence;

/// <summary>Confirms the repositories feed PayrollCalculator.CalculatePeriod
/// correctly end-to-end, using the same residential-employee scenario
/// (Faizan: Rs 37,000 base, 150/125/125 lunch/breakfast/dinner, 10am-10pm
/// every day) that was hand-verified with Danish directly.</summary>
public class PayrollPersistenceIntegrationTests : IDisposable
{
    private readonly SqliteConnection _connection = ZkAttendanceDatabase.OpenAndEnsureCreated(":memory:");

    public void Dispose() => _connection.Dispose();

    [Fact]
    public void CalculatePeriod_FromPersistedData_MatchesTheHandVerifiedFaizanExample()
    {
        var employeeRepo = new EmployeeRepository(_connection);
        var punchRepo = new AttendancePunchRepository(_connection);
        var holidayRepo = new HolidayDateRepository(_connection);

        var faizan = employeeRepo.Insert(new Employee
        {
            Id = 0, Name = "Faizan", BaseMonthlySalary = 37000m,
            Shift = StandardShift.FullShift, Category = EmployeeCategory.Residential,
            LunchAllowancePerDay = 150m, BreakfastAllowancePerDay = 125m, DinnerAllowancePerDay = 125m,
        });

        var punches = Enumerable.Range(1, 30)
            .SelectMany(day => new[]
            {
                new AttendancePunch(faizan.Id, new DateTimeOffset(2026, 1, day, 10, 0, 0, TimeSpan.Zero), AttendanceSource.ZkDevice),
                new AttendancePunch(faizan.Id, new DateTimeOffset(2026, 1, day, 22, 0, 0, TimeSpan.Zero), AttendanceSource.ZkDevice),
            })
            .ToArray();
        punchRepo.InsertMany(punches);
        // No holidays taken this month - 0 rows in HolidayDates for Faizan.

        var periodStart = new DateOnly(2026, 1, 1);
        var periodEnd = new DateOnly(2026, 1, 30);
        var storedPunches = punchRepo.GetByEmployeeAndRange(faizan.Id, periodStart, periodEnd);
        var storedHolidays = holidayRepo.GetByEmployeeAndRange(faizan.Id, periodStart, periodEnd);

        var result = PayrollCalculator.CalculatePeriod(faizan, storedPunches, periodStart, periodEnd, storedHolidays, salaryDaysInPeriod: 30);

        Assert.Equal(37000m, result.FinalPay);
        Assert.Equal(30, result.DaysPresent);
        Assert.Equal(4500m, result.LunchAllowanceTotal);
        Assert.Equal(3750m, result.BreakfastAllowanceTotal);
        Assert.Equal(3750m, result.DinnerAllowanceTotal);
        Assert.Equal(0m, result.TransportAllowanceTotal);
        Assert.Equal(3000m, result.PunctualityBonusTotal);
        Assert.Equal(52000m, result.GrossPay);
    }
}
