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
    decimal FinalPay);
