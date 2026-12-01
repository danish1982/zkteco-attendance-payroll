using ZkAttendance.Core.Calculation;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Tests.Calculation;

/// <summary>Hand-constructed tests for the cash-allowance/punctuality-bonus
/// layer - unlike PayrollCalculatorTests, there's no real spreadsheet ground
/// truth for this layer, so these are built directly from Danish's own
/// stated rules rather than reproduced from a document he already trusts.</summary>
public class AllowanceCalculatorTests
{
    private static AttendancePunch Punch(int employeeId, int year, int month, int day, int hour, int minute) =>
        new(employeeId, new DateTimeOffset(year, month, day, hour, minute, 0, TimeSpan.Zero), AttendanceSource.ZkDevice);

    private static readonly Employee Regular = new()
    {
        Id = 1, Name = "Regular", BaseMonthlySalary = 30000m, Shift = StandardShift.ElevenHours,
        Category = EmployeeCategory.Regular,
        LunchAllowancePerDay = 150m, TransportAllowancePerDay = 300m,
    };

    private static readonly Employee Residential = new()
    {
        Id = 2, Name = "Residential", BaseMonthlySalary = 30000m, Shift = StandardShift.ElevenHours,
        Category = EmployeeCategory.Residential,
        LunchAllowancePerDay = 150m, BreakfastAllowancePerDay = 125m, DinnerAllowancePerDay = 125m,
    };

    [Fact]
    public void HolidayDates_OnlyCountedWhenInsidePeriod()
    {
        var holidays = new HashSet<DateOnly> { new(2026, 1, 5), new(2026, 2, 1) }; // one outside January

        var result = PayrollCalculator.CalculatePeriod(
            Regular, Array.Empty<AttendancePunch>(),
            new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 31), holidays);

        Assert.Equal(1, result.HolidayDaysInPeriod);
    }

    [Fact]
    public void RegularEmployee_PresentDay_GetsLunchAndTransport()
    {
        var punches = new List<AttendancePunch> { Punch(1, 2026, 1, 1, 10, 0), Punch(1, 2026, 1, 1, 21, 0) };

        var breakdown = AllowanceCalculator.Calculate(
            Regular, punches, new HashSet<DateOnly>(), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(1, breakdown.DaysPresent);
        Assert.Equal(150m, breakdown.LunchAllowanceTotal);
        Assert.Equal(300m, breakdown.TransportAllowanceTotal);
        Assert.Equal(0m, breakdown.BreakfastAllowanceTotal);
        Assert.Equal(0m, breakdown.DinnerAllowanceTotal);
    }

    [Fact]
    public void RegularEmployee_AbsentDay_NoPunches_GetsNoAllowances()
    {
        var breakdown = AllowanceCalculator.Calculate(
            Regular, Array.Empty<AttendancePunch>(), new HashSet<DateOnly>(),
            new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(0, breakdown.DaysPresent);
        Assert.Equal(0m, breakdown.LunchAllowanceTotal);
        Assert.Equal(0m, breakdown.TransportAllowanceTotal);
    }

    [Fact]
    public void HolidayDate_NoPunches_GetsNoAllowancesOrBonus()
    {
        var holidays = new HashSet<DateOnly> { new(2026, 1, 1) };

        var breakdown = AllowanceCalculator.Calculate(
            Regular, Array.Empty<AttendancePunch>(), holidays,
            new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(0, breakdown.DaysPresent);
        Assert.Equal(0m, breakdown.LunchAllowanceTotal);
        Assert.Equal(0, breakdown.PunctualityBonusDays);
    }

    [Fact]
    public void ResidentialEmployee_PresentDay_GetsLunchBreakfastDinner_NoTransport()
    {
        var punches = new List<AttendancePunch> { Punch(2, 2026, 1, 1, 10, 0), Punch(2, 2026, 1, 1, 21, 0) };

        var breakdown = AllowanceCalculator.Calculate(
            Residential, punches, new HashSet<DateOnly>(), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(150m, breakdown.LunchAllowanceTotal);
        Assert.Equal(125m, breakdown.BreakfastAllowanceTotal);
        Assert.Equal(125m, breakdown.DinnerAllowanceTotal);
        Assert.Equal(0m, breakdown.TransportAllowanceTotal); // lives on-site, no commute
    }

    [Fact]
    public void Punctuality_ClockInBefore1015_EarnsBonus()
    {
        var punches = new List<AttendancePunch> { Punch(1, 2026, 1, 1, 9, 50), Punch(1, 2026, 1, 1, 21, 0) };

        var breakdown = AllowanceCalculator.Calculate(
            Regular, punches, new HashSet<DateOnly>(), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(1, breakdown.PunctualityBonusDays);
        Assert.Equal(100m, breakdown.PunctualityBonusTotal);
    }

    [Fact]
    public void Punctuality_ClockInAt1020_NoPriorLateNight_MissesBonus()
    {
        var punches = new List<AttendancePunch> { Punch(1, 2026, 1, 1, 10, 20), Punch(1, 2026, 1, 1, 21, 0) };

        var breakdown = AllowanceCalculator.Calculate(
            Regular, punches, new HashSet<DateOnly>(), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(0, breakdown.PunctualityBonusDays);
    }

    [Fact]
    public void Punctuality_PreviousDayClockOutAt2230Exactly_RelaxesTomorrowsCutoffTo1045()
    {
        var punches = new List<AttendancePunch>
        {
            Punch(1, 2026, 1, 1, 10, 0), Punch(1, 2026, 1, 1, 22, 30), // day 1: clocks out exactly 10:30pm
            Punch(1, 2026, 1, 2, 10, 30), Punch(1, 2026, 1, 2, 21, 0), // day 2: clocks in 10:30am - late by normal rule
        };

        var breakdown = AllowanceCalculator.Calculate(
            Regular, punches, new HashSet<DateOnly>(), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2));

        Assert.Equal(2, breakdown.DaysPresent);
        Assert.Equal(2, breakdown.PunctualityBonusDays); // day 1 (9:something would've been checked too, but 10:00 < 10:15 so day 1 also earns it)
    }

    [Fact]
    public void Punctuality_PreviousDayClockOutBefore2230_NormalCutoffStillApplies()
    {
        var punches = new List<AttendancePunch>
        {
            Punch(1, 2026, 1, 1, 10, 0), Punch(1, 2026, 1, 1, 22, 29), // day 1: clocks out one minute before 10:30pm
            Punch(1, 2026, 1, 2, 10, 30), Punch(1, 2026, 1, 2, 21, 0), // day 2: clocks in 10:30am
        };

        var breakdown = AllowanceCalculator.Calculate(
            Regular, punches, new HashSet<DateOnly>(), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 2));

        Assert.Equal(1, breakdown.PunctualityBonusDays); // only day 1 (10:00 < 10:15); day 2's 10:30 misses the normal 10:15 cutoff
    }

    [Fact]
    public void Punctuality_FirstDayOfPeriod_NoPreviousDayData_NormalCutoffApplies()
    {
        // No punches exist for the day before periodStart (it's outside the
        // period entirely) - the relaxed cutoff must NOT kick in just because
        // there's no data to check.
        var punches = new List<AttendancePunch> { Punch(1, 2026, 1, 1, 10, 30), Punch(1, 2026, 1, 1, 21, 0) };

        var breakdown = AllowanceCalculator.Calculate(
            Regular, punches, new HashSet<DateOnly>(), new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1));

        Assert.Equal(0, breakdown.PunctualityBonusDays);
    }

    [Fact]
    public void OddTrailingPunch_StillCountsAsPresentForAllowances_ButZeroWorkedMinutes()
    {
        var punches = new List<AttendancePunch> { Punch(1, 2026, 1, 1, 9, 0) }; // clock-in only, forgot to clock out

        var result = PayrollCalculator.CalculatePeriod(
            Regular, punches, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1), new HashSet<DateOnly>());

        Assert.Equal(0, result.ActualWorkedMinutes);
        Assert.Equal(1, result.DaysPresent);
        Assert.Equal(150m, result.LunchAllowanceTotal);
        Assert.Equal(1, result.PunctualityBonusDays); // 9:00 clock-in still beats the 10:15 cutoff
    }

    [Fact]
    public void CalculatePeriod_GrossPay_IsBaseFinalPayPlusTotalAllowances()
    {
        var punches = new List<AttendancePunch> { Punch(1, 2026, 1, 1, 9, 0), Punch(1, 2026, 1, 1, 21, 0) };
        var holidays = new HashSet<DateOnly>();

        var periodResult = PayrollCalculator.CalculatePeriod(
            Regular, punches, new DateOnly(2026, 1, 1), new DateOnly(2026, 1, 1), holidays);
        var baseOnly = PayrollCalculator.Calculate(Regular, punches, holidayDaysInPeriod: 0);

        Assert.Equal(baseOnly.FinalPay, periodResult.FinalPay);
        Assert.Equal(baseOnly.ActualWorkedMinutes, periodResult.ActualWorkedMinutes);
        Assert.Equal(periodResult.FinalPay + periodResult.TotalAllowances, periodResult.GrossPay);
        Assert.Equal(150m + 300m + 100m, periodResult.TotalAllowances); // lunch + transport + punctuality
    }
}
