using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Calculation;

/// <summary>Reverse-engineered from Danish's own plain-English description of
/// his shop's real allowance/bonus rules (no spreadsheet ground truth exists
/// for this layer, unlike PayrollCalculator's base formula) - see
/// AllowanceCalculatorTests for the hand-constructed cases this implements.
/// Deliberately kept independent of PayrollCalculator: it does its own small
/// day-grouping pass rather than sharing a helper, so this new, less-certain
/// layer can never risk the already golden-tested base formula.</summary>
public static class AllowanceCalculator
{
    /// <summary>Flat across both Regular and Residential employees per
    /// Danish's own numbers - unlike the other allowances, not configurable
    /// per employee (yet).</summary>
    public const decimal PunctualityBonusPerDay = 100m;

    private static readonly TimeSpan NormalCutoff = new(10, 15, 0);
    private static readonly TimeSpan RelaxedCutoff = new(10, 45, 0);
    private static readonly TimeSpan LateCheckoutThreshold = new(22, 30, 0);

    public static AllowanceBreakdown Calculate(
        Employee employee,
        IReadOnlyList<AttendancePunch> punchesInPeriod,
        IReadOnlySet<DateOnly> holidayDatesForEmployee,
        DateOnly periodStart,
        DateOnly periodEnd)
    {
        var byDay = punchesInPeriod
            .GroupBy(p => DateOnly.FromDateTime(p.PunchTime.Date))
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.PunchTime).ToList());

        var daysPresent = 0;
        var lunchTotal = 0m;
        var transportTotal = 0m;
        var breakfastTotal = 0m;
        var dinnerTotal = 0m;
        var punctualityDays = 0;
        var punctualityTotal = 0m;

        for (var date = periodStart; date <= periodEnd; date = date.AddDays(1))
        {
            // Holiday days are credited entirely by the base formula
            // (PayrollCalculator.Calculate's holidayDaysInPeriod) - no
            // allowances or punctuality bonus on top of that.
            if (holidayDatesForEmployee.Contains(date))
            {
                continue;
            }

            // Absent (no punches at all that day) - nothing is paid.
            if (!byDay.TryGetValue(date, out var dayPunches) || dayPunches.Count == 0)
            {
                continue;
            }

            // Present - counts even on a day with only an odd/unpaired
            // punch (the employee showed up), even though that day
            // contributes 0 worked minutes to the base formula.
            daysPresent++;
            lunchTotal += employee.LunchAllowancePerDay;
            transportTotal += employee.TransportAllowancePerDay;
            breakfastTotal += employee.BreakfastAllowancePerDay;
            dinnerTotal += employee.DinnerAllowancePerDay;

            // Normally 10:15am; relaxed to 10:45am if yesterday's last punch
            // (clock-out) was at/after 10:30pm exactly. No previous-day data
            // at all (period's first day, or a fully absent previous day)
            // keeps the normal cutoff.
            var cutoff = NormalCutoff;
            if (byDay.TryGetValue(date.AddDays(-1), out var prevDayPunches) && prevDayPunches.Count > 0)
            {
                var prevClockOut = prevDayPunches[^1].PunchTime.TimeOfDay;
                if (prevClockOut >= LateCheckoutThreshold)
                {
                    cutoff = RelaxedCutoff;
                }
            }

            var clockIn = dayPunches[0].PunchTime.TimeOfDay;
            if (clockIn < cutoff)
            {
                punctualityDays++;
                punctualityTotal += PunctualityBonusPerDay;
            }
        }

        return new AllowanceBreakdown(
            DaysPresent: daysPresent,
            LunchAllowanceTotal: lunchTotal,
            TransportAllowanceTotal: transportTotal,
            BreakfastAllowanceTotal: breakfastTotal,
            DinnerAllowanceTotal: dinnerTotal,
            PunctualityBonusDays: punctualityDays,
            PunctualityBonusTotal: punctualityTotal);
    }
}
