using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Calculation;

/// <summary>
/// Reverse-engineered directly from Danish's own real, already-in-use
/// payroll spreadsheets (5 real examples checked - two months of real
/// attendance + 3 blank shift-length templates), not guessed/assumed - see
/// each formula step's own comment for exactly which cell(s) it reproduces.
/// Confirmed to reproduce every one of those 5 examples' "Total Salary This
/// Month" figure to the cent (see PayrollCalculatorTests' golden tests).
///
/// The core idea: pay is proportional to minutes actually credited (worked
/// + holiday) out of a fixed "30-day month" entitlement, regardless of how
/// many days the calendar month actually has. Holidays are credited as if
/// fully worked and are also paid for separately (added into the salary
/// base) - there is no separate hourly rate, daily rate, or overtime
/// multiplier anywhere in the real formula; "overtime" and "lateness" both
/// just fall out naturally from how many minutes were actually credited
/// relative to the entitlement.
/// </summary>
public static class PayrollCalculator
{
    /// <summary>Pakistani/South-Asian flat-rate payroll convention: every
    /// month is treated as 30 days for salary purposes, regardless of
    /// whether the real calendar month has 28, 30, or 31 days - confirmed
    /// directly from the spreadsheets (January, with 31 real days, still
    /// uses 30 here).</summary>
    public const int DefaultSalaryDaysInPeriod = 30;

    public static PayrollResult Calculate(
        Employee employee,
        IReadOnlyList<AttendancePunch> punchesInPeriod,
        int holidayDaysInPeriod,
        int salaryDaysInPeriod = DefaultSalaryDaysInPeriod)
    {
        var actualWorkedMinutes = SumPairedPunchMinutes(punchesInPeriod);
        return Calculate(employee, actualWorkedMinutes, holidayDaysInPeriod, salaryDaysInPeriod);
    }

    /// <summary>Same base formula, decorated afterward with the cash
    /// allowance/punctuality-bonus layer (see AllowanceCalculator) - holidays
    /// are specific per-employee dates here rather than a flat count, since
    /// real employees take leave on random, non-shared days. The base
    /// formula itself runs exactly as the two-argument overloads above;
    /// this method only derives holidayDaysInPeriod from the dates and
    /// merges in the allowance breakdown afterward.</summary>
    public static PayrollResult CalculatePeriod(
        Employee employee,
        IReadOnlyList<AttendancePunch> punchesInPeriod,
        DateOnly periodStart,
        DateOnly periodEnd,
        IReadOnlySet<DateOnly> holidayDatesForEmployee,
        int salaryDaysInPeriod = DefaultSalaryDaysInPeriod)
    {
        var holidayDaysInPeriod = holidayDatesForEmployee.Count(d => d >= periodStart && d <= periodEnd);

        var baseResult = Calculate(employee, punchesInPeriod, holidayDaysInPeriod, salaryDaysInPeriod);
        var allowances = AllowanceCalculator.Calculate(employee, punchesInPeriod, holidayDatesForEmployee, periodStart, periodEnd);

        return baseResult with
        {
            DaysPresent = allowances.DaysPresent,
            LunchAllowanceTotal = allowances.LunchAllowanceTotal,
            TransportAllowanceTotal = allowances.TransportAllowanceTotal,
            BreakfastAllowanceTotal = allowances.BreakfastAllowanceTotal,
            DinnerAllowanceTotal = allowances.DinnerAllowanceTotal,
            PunctualityBonusDays = allowances.PunctualityBonusDays,
            PunctualityBonusTotal = allowances.PunctualityBonusTotal,
        };
    }

    /// <summary>Same formula, for when the total worked minutes for the
    /// period are already known (e.g. cross-checking against a legacy
    /// spreadsheet's own total, or a manual correction) rather than derived
    /// from raw punches.</summary>
    public static PayrollResult Calculate(
        Employee employee,
        int actualWorkedMinutes,
        int holidayDaysInPeriod,
        int salaryDaysInPeriod = DefaultSalaryDaysInPeriod)
    {
        var standardDayMinutes = employee.StandardDayMinutes;

        var holidayMinutes = holidayDaysInPeriod * standardDayMinutes;
        var creditedMinutes = actualWorkedMinutes + holidayMinutes;

        // "4 holidays Amount" - holiday days are paid at the same per-day
        // rate as a normal day, added on top of the base salary.
        var holidayPay = employee.BaseMonthlySalary / salaryDaysInPeriod * holidayDaysInPeriod;
        // "Total Salary"
        var totalSalary = employee.BaseMonthlySalary + holidayPay;

        // "Total Number of MINUTES" - the full month's entitlement,
        // including the holiday days, at this employee's own shift length.
        var totalEntitledMinutes = (salaryDaysInPeriod + holidayDaysInPeriod) * standardDayMinutes;

        // "Extra time / Short Time"
        var extraOrShortMinutes = creditedMinutes - totalEntitledMinutes;

        // "Salary Amount in MINUTES" - a per-minute rate, then
        // "(Salary amount) X (time worked)" / "Total Salary This Month".
        var perMinuteRate = totalEntitledMinutes > 0 ? totalSalary / totalEntitledMinutes : 0m;
        var finalPay = perMinuteRate * creditedMinutes;

        return new PayrollResult(
            EmployeeId: employee.Id,
            EmployeeName: employee.Name,
            BaseMonthlySalary: employee.BaseMonthlySalary,
            SalaryDaysInPeriod: salaryDaysInPeriod,
            HolidayDaysInPeriod: holidayDaysInPeriod,
            StandardDayMinutes: standardDayMinutes,
            HolidayPay: Math.Round(holidayPay, 2, MidpointRounding.AwayFromZero),
            TotalSalary: Math.Round(totalSalary, 2, MidpointRounding.AwayFromZero),
            TotalEntitledMinutes: totalEntitledMinutes,
            ActualWorkedMinutes: actualWorkedMinutes,
            HolidayMinutes: holidayMinutes,
            CreditedMinutes: creditedMinutes,
            ExtraOrShortMinutes: extraOrShortMinutes,
            PerMinuteRate: perMinuteRate,
            FinalPay: Math.Round(finalPay, 2, MidpointRounding.AwayFromZero));
    }

    /// <summary>Groups punches by calendar day (in the punch's own offset -
    /// callers should pass punches already in the business's local time),
    /// pairs them chronologically within each day (1st+2nd, 3rd+4th, ...) -
    /// not by any in/out flag the device might report, since that's not
    /// reliable across firmware/config combinations. A gap between pairs
    /// (e.g. a mid-day personal break the employee clocked out/in for) is
    /// naturally excluded since only time within a pair is summed. An odd
    /// trailing punch (forgot to clock out) contributes nothing for that
    /// day rather than being guessed at.</summary>
    private static int SumPairedPunchMinutes(IReadOnlyList<AttendancePunch> punches)
    {
        var byDay = punches
            .GroupBy(p => p.PunchTime.Date)
            .Select(g => g.OrderBy(p => p.PunchTime).ToList());

        var total = 0;
        foreach (var dayPunches in byDay)
        {
            var dayMinutes = 0m;
            for (var i = 0; i + 1 < dayPunches.Count; i += 2)
            {
                dayMinutes += (decimal)(dayPunches[i + 1].PunchTime - dayPunches[i].PunchTime).TotalMinutes;
            }

            total += (int)Math.Round(Math.Max(dayMinutes, 0m), MidpointRounding.AwayFromZero);
        }

        return total;
    }
}
