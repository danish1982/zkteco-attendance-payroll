namespace ZkAttendance.Core.Calculation;

/// <summary>Mirrors every row of Danish's own "salary for 30 days" sheet, so
/// the app's output can be checked line-by-line against the spreadsheet he
/// already trusts, not just the final number.</summary>
public sealed record PayrollResult(
    int EmployeeId,
    string EmployeeName,
    decimal BaseMonthlySalary,
    int SalaryDaysInPeriod,
    int HolidayDaysInPeriod,
    int StandardDayMinutes,
    decimal HolidayPay,
    decimal TotalSalary,
    int TotalEntitledMinutes,
    int ActualWorkedMinutes,
    int HolidayMinutes,
    int CreditedMinutes,
    int ExtraOrShortMinutes,
    decimal PerMinuteRate,
    decimal FinalPay,
    int DaysPresent = 0,
    decimal LunchAllowanceTotal = 0m,
    decimal TransportAllowanceTotal = 0m,
    decimal BreakfastAllowanceTotal = 0m,
    decimal DinnerAllowanceTotal = 0m,
    int PunctualityBonusDays = 0,
    decimal PunctualityBonusTotal = 0m,
    decimal AdvancesTakenThisPeriod = 0m,
    decimal AdvanceBalanceBeforePeriod = 0m)
{
    /// <summary>Sum of every allowance/bonus total above - the cash layer on
    /// top of the time-proportional base formula in FinalPay.</summary>
    public decimal TotalAllowances =>
        LunchAllowanceTotal + TransportAllowanceTotal + BreakfastAllowanceTotal + DinnerAllowanceTotal + PunctualityBonusTotal;

    /// <summary>What the employee is actually paid this period.</summary>
    public decimal GrossPay => FinalPay + TotalAllowances;

    /// <summary>The real hand-over figure once this period's own advance is
    /// subtracted - matches Danish's own spreadsheet rule (Pay = Salary
    /// Payable - Advance taken this period). AdvanceBalanceBeforePeriod is
    /// reference only and is deliberately NOT subtracted here - his sheet
    /// doesn't force-deduct an older balance either.</summary>
    public decimal NetSalaryAfterAdvance => FinalPay - AdvancesTakenThisPeriod;
}
