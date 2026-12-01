using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Tests.Calculation;

/// <summary>Consistency tests, not re-derivations: the whole point of
/// AttendanceDetailBuilder reusing PayrollCalculator.MinutesWorkedOnDay and
/// AllowanceCalculator.IsPunctual is that the per-day breakdown can never
/// disagree with PayrollResult's own totals for the same input - that's
/// what's actually asserted here.</summary>
public class AttendanceDetailBuilderTests
{
    private static AttendancePunch Punch(int employeeId, int month, int day, int hour, int minute) =>
        new(employeeId, new DateTimeOffset(2026, month, day, hour, minute, 0, TimeSpan.Zero), AttendanceSource.ZkDevice);

    [Fact]
    public void BuildDailyBreakdown_WorkedMinutesAndPunctualityBonusDays_MatchPayrollResultExactly()
    {
        var employee = new Employee { Id = 1, Name = "Test", BaseMonthlySalary = 30000m, LunchAllowancePerDay = 100m };
        var periodStart = new DateOnly(2026, 1, 1);
        var periodEnd = new DateOnly(2026, 1, 10);

        var holidays = new HashSet<DateOnly> { new(2026, 1, 3) };

        var punches = new List<AttendancePunch>();
        for (var day = 1; day <= 10; day++)
        {
            // Day 3 is the holiday (approved leave - no punch, same as any
            // real holiday) and day 8 is a plain absence.
            if (day == 8 || day == 3)
            {
                continue;
            }
            punches.Add(Punch(employee.Id, 1, day, day <= 5 ? 10 : 11, 0)); // punctual the first 5 days
            punches.Add(Punch(employee.Id, 1, day, 20, 0));
        }

        var result = PayrollCalculator.CalculatePeriod(employee, punches, periodStart, periodEnd, holidays);
        var days = AttendanceDetailBuilder.BuildDailyBreakdown(employee, punches, periodStart, periodEnd, holidays);

        Assert.Equal(10, days.Count);
        Assert.Equal(result.ActualWorkedMinutes, days.Sum(d => d.WorkedMinutes));
        Assert.Equal(result.PunctualityBonusDays, days.Count(d => d.EarnedPunctualityBonus));
        Assert.Equal(result.DaysPresent, days.Count(d => d.IsPresent));
        Assert.Equal(result.HolidayDaysInPeriod, days.Count(d => d.IsHoliday));
        Assert.Single(days, d => d.Date == new DateOnly(2026, 1, 8) && !d.IsPresent && !d.IsHoliday);
    }

    [Fact]
    public void BuildDailyBreakdown_HolidayDay_HasNoPunchesNoAllowanceNoBonus()
    {
        var employee = new Employee { Id = 1, Name = "Test", BaseMonthlySalary = 30000m, LunchAllowancePerDay = 100m };
        var holidays = new HashSet<DateOnly> { new(2026, 1, 1) };

        var days = AttendanceDetailBuilder.BuildDailyBreakdown(employee, [], new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1), holidays);

        var holidayDay = Assert.Single(days);
        Assert.True(holidayDay.IsHoliday);
        Assert.False(holidayDay.IsPresent);
        Assert.Equal(0, holidayDay.WorkedMinutes);
        Assert.Equal(0m, holidayDay.AllowancesEarned);
    }
}
