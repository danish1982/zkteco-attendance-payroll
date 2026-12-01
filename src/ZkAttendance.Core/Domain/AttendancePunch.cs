namespace ZkAttendance.Core.Domain;

/// <summary>One raw clock-in/out event - whether it's an "in" or "out" is
/// never stored on the device reliably across firmware/config combos, so
/// it's determined purely by chronological order within a day (1st, 3rd,
/// 5th, ... = in; 2nd, 4th, 6th, ... = out) wherever punches are paired -
/// see PayrollCalculator.</summary>
public sealed record AttendancePunch(int EmployeeId, DateTimeOffset PunchTime, AttendanceSource Source);
