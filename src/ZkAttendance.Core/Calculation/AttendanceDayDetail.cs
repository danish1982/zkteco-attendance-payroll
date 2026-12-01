namespace ZkAttendance.Core.Calculation;

/// <summary>One day's attendance facts within a payroll period - for
/// showing an employee exactly how their salary was worked out (see
/// AttendanceDetailBuilder). Built from the same rules PayrollCalculator
/// and AllowanceCalculator already use, so the totals here always agree
/// with PayrollResult.</summary>
public sealed record AttendanceDayDetail(
    DateOnly Date,
    bool IsHoliday,
    bool IsPresent,
    DateTimeOffset? FirstPunch,
    DateTimeOffset? LastPunch,
    int PunchCount,
    int WorkedMinutes,
    bool EarnedPunctualityBonus,
    decimal AllowancesEarned);
