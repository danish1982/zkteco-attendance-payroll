using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Calculation;

/// <summary>Builds the per-day breakdown behind a PayrollResult, so Danish
/// can show an employee exactly how their salary was worked out. Reuses
/// PayrollCalculator.MinutesWorkedOnDay and AllowanceCalculator.IsPunctual
/// - the exact same primitives those calculators already use - rather than
/// a second, divergence-prone implementation of the same rules.</summary>
public static class AttendanceDetailBuilder
{
    public static IReadOnlyList<AttendanceDayDetail> BuildDailyBreakdown(
        Employee employee,
        IReadOnlyList<AttendancePunch> punchesInPeriod,
        DateOnly periodStart,
        DateOnly periodEnd,
        IReadOnlySet<DateOnly> holidayDatesForEmployee)
    {
        var byDay = punchesInPeriod
            .GroupBy(p => DateOnly.FromDateTime(p.PunchTime.Date))
            .ToDictionary(g => g.Key, g => g.OrderBy(p => p.PunchTime).ToList());

        var days = new List<AttendanceDayDetail>();
        for (var date = periodStart; date <= periodEnd; date = date.AddDays(1))
        {
            var isHoliday = holidayDatesForEmployee.Contains(date);

            // Holiday days are credited entirely by the base formula - no
            // allowances/punctuality/worked-minutes on top of that, same
            // short-circuit AllowanceCalculator already uses.
            if (isHoliday)
            {
                days.Add(new AttendanceDayDetail(date, IsHoliday: true, IsPresent: false, null, null, 0, 0, false, 0m));
                continue;
            }

            if (!byDay.TryGetValue(date, out var dayPunches) || dayPunches.Count == 0)
            {
                days.Add(new AttendanceDayDetail(date, IsHoliday: false, IsPresent: false, null, null, 0, 0, false, 0m));
                continue;
            }

            var workedMinutes = PayrollCalculator.MinutesWorkedOnDay(dayPunches.Select(p => p.PunchTime).ToList());
            var earnedBonus = AllowanceCalculator.IsPunctual(date, byDay);
            var allowancesEarned = employee.LunchAllowancePerDay + employee.TransportAllowancePerDay
                + employee.BreakfastAllowancePerDay + employee.DinnerAllowancePerDay
                + (earnedBonus ? AllowanceCalculator.PunctualityBonusPerDay : 0m);

            days.Add(new AttendanceDayDetail(
                date,
                IsHoliday: false,
                IsPresent: true,
                FirstPunch: dayPunches[0].PunchTime,
                LastPunch: dayPunches[^1].PunchTime,
                PunchCount: dayPunches.Count,
                WorkedMinutes: workedMinutes,
                EarnedPunctualityBonus: earnedBonus,
                AllowancesEarned: allowancesEarned));
        }

        return days;
    }
}
