namespace ZkAttendance.Core.Domain;

/// <summary>A cash advance given to an employee on a specific date. Mirrors
/// Danish's own spreadsheet: an advance dated inside a payroll period is
/// deducted from that period's pay; one dated before the period is kept as
/// a reference-only outstanding balance, not force-deducted (confirmed
/// against his real sheet - e.g. an employee's older "Previous" balance sat
/// untouched while only the current period's new advance reduced pay).</summary>
public sealed record Advance(int Id, int EmployeeId, DateOnly Date, decimal Amount, string? Note);
